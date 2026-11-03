using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Audio;
using VeCuChiTay.Challenge;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.Inputs;
using VeCuChiTay.Levels;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Điều khiển một màn chơi cho trẻ em.
    ///
    /// Màn "Trace" (tô theo nét): hiện các nét mẫu, nét đang cần vẽ sáng lên. Bé vẽ một nét →
    /// StrokeJudge chấm với dung sai rộng → ĐÚNG: nét được nắn gọn theo mẫu, chuyển xanh, âm "ting", sang nét tiếp;
    /// SAI: nét rung nhẹ rồi biến mất, bé vẽ lại nét đó (chỉ trừ nhẹ điểm). Hết nét → kết quả.
    ///
    /// Màn "FreeCheck" (tự viết): không có nét mẫu, bé tự viết ký tự được yêu cầu rồi giữ yên hoặc bấm ✓;
    /// RecognitionPipeline ($P) kiểm tra có đúng chữ không.
    ///
    /// Kết quả: 1–3 sao, pháo giấy, câu khen ngẫu nhiên, mở sticker theo tổng sao, tô màu tươi cho bức vẽ.
    /// </summary>
    public class KidPlayController : MonoBehaviour
    {
        public enum State { Inactive, Tracing, Writing, Demo, Result }

        public State Current { get; private set; } = State.Inactive;
        public LevelDefinition Level { get; private set; }

        public event Action StrokePassed, StrokeFailed;
        /// <summary>(màn, số sao, điểm 0..100, số lần vẽ lại, thời gian giây)</summary>
        public event Action<LevelDefinition, int, float, int, float> LevelCompleted;

        DrawingManager _drawing;
        GuideRenderer _guide;
        DemoAnimator _demo;
        PlayUI _ui;
        ShapeBeautifier _beautifier;
        Confetti _confetti;
        StarBurst _burst;
        ToastUI _toast;
        Action _onBack;

        Placement _placement = Placement.Identity;
        readonly List<List<Vector2>> _targets = new List<List<Vector2>>();
        readonly List<float> _accuracies = new List<float>();
        int _currentStroke, _retries;
        float _tolerance, _coverage, _startTime, _timer;
        State _stateBeforeDemo;
        readonly HoldDetector _hold = new HoldDetector(GameConfig.HoldRadius, 1.5f);
        Color _brushColor;

        public void Init(DrawingManager drawing, GuideRenderer guide, DemoAnimator demo, PlayUI ui, ShapeBeautifier beautifier,
            Confetti confetti, StarBurst burst, ToastUI toast, Action onBack)
        {
            _drawing = drawing;
            _guide = guide;
            _demo = demo;
            _ui = ui;
            _beautifier = beautifier;
            _confetti = confetti;
            _burst = burst;
            _toast = toast;
            _onBack = onBack;

            _ui.BackClicked += () => { Exit(); _onBack?.Invoke(); };
            _ui.LevelsClicked += () => { Exit(); _onBack?.Invoke(); };
            _ui.RetryClicked += () => { if (Level != null) StartLevel(Level); };
            _ui.NextClicked += () =>
            {
                var next = Level?.Next;
                if (next != null && ProgressData.IsUnlocked(next)) StartLevel(next);
            };
            _ui.DemoClicked += PlayDemo;
            _ui.CheckClicked += () => { if (Current == State.Writing) SubmitWriting(); };
            _drawing.StrokeEnded += OnStrokeEnded;
            if (PlayArea.Instance != null) PlayArea.Instance.Changed += Relayout;
        }

        // ------------------------------------------------------------------ vào / ra màn

        public void StartLevel(LevelDefinition level)
        {
            if (level == null) return;
            StopAllCoroutines();
            _demo.Stop();
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            Level = level;
            _currentStroke = 0;
            _retries = 0;
            _accuracies.Clear();
            _startTime = Time.time;
            _timer = GameConfig.ChallengeTime;

            bool free = level.Type == LevelType.FreeCheck;
            _ui.ShowHud($"{level.Index + 1}. {level.Name}", free);
            _ui.SetDemoEnabled(true);
            _ui.SetTimer(GameConfig.ChallengeTimerEnabled ? _timer : -1f);
            _brushColor = level.Theme != null ? Color.Lerp(level.Theme.Color, Color.white, 0.25f) : UITheme.Bright[4];
            _drawing.CurrentColor = _brushColor;
            Layout();

            if (free)
            {
                _guide.Clear();
                _guide.SetVisible(false);
                _ui.SetPrompt($"Bé hãy viết {RecognitionPipeline.DisplayOf(level.TargetId).ToLower()}");
                _ui.SetHint("Viết xong thì giữ yên ngón tay hoặc bấm ✓");
                Current = State.Writing;
            }
            else
            {
                _guide.Show(_targets, GameSettings.Current.difficulty);
                _ui.SetPrompt("");
                UpdateHint();
                Current = State.Tracing;
            }
            _drawing.EnableInputImmediately();
        }

        public void Exit()
        {
            StopAllCoroutines();
            _demo.Stop();
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            _guide.Clear();
            _ui.HideAll();
            Current = State.Inactive;
        }

        /// <summary>Đặt màn vào vùng chơi: co đều cho vừa ContentRect, giới hạn chiều cao LevelMaxHeight.</summary>
        void Layout()
        {
            Rect b = Level.Bounds;
            float maxScale = Mathf.Min(GameConfig.LevelMaxHeight / Mathf.Max(0.01f, b.height),
                GameConfig.LevelMaxHeight * 1.8f / Mathf.Max(0.01f, b.width));
            _placement = PlayArea.Instance != null ? PlayArea.Instance.Fit(b, maxScale) : new Placement(b.center, maxScale, Vector2.zero);
            _targets.Clear();
            foreach (var s in Level.Strokes) _targets.Add(TemplateLibrary.Densify(_placement.Apply(s)));
            Rect placed = RecognitionPipeline.BoundsOf(_targets);
            float size = Mathf.Max(1f, placed.size.magnitude);
            int d = (int)GameSettings.Current.difficulty;
            _tolerance = GameConfig.TraceTolerance[d] * size;
            _coverage = GameConfig.TraceCoverage[d];
            _drawing.CurrentWidth = Mathf.Max(0.12f, GameConfig.GuideWidth[d] * 0.75f);
        }

        /// <summary>Màn hình đổi kích thước: đặt lại mẫu và biến đổi các nét bé đã vẽ theo cùng phép biến đổi.</summary>
        void Relayout()
        {
            if (Current == State.Inactive || Level == null) return;
            var old = _placement;
            Layout();
            foreach (var s in _drawing.Strokes)
            {
                var pts = new List<Vector2>(s.Points.Count);
                foreach (var p in s.Points) pts.Add(_placement.Apply(old.Inverse(p)));
                s.SetPoints(pts);
            }
            if (Current == State.Tracing || Current == State.Result && Level.Type == LevelType.Trace)
            {
                _guide.Show(_targets, GameSettings.Current.difficulty);
                _guide.SetCurrent(_currentStroke);
            }
        }

        void UpdateHint()
        {
            if (Level == null || _currentStroke >= Level.StrokeHints.Count) return;
            _ui.SetHint($"Nét {_currentStroke + 1}/{_targets.Count}: {Level.StrokeHints[_currentStroke]}");
        }

        // ------------------------------------------------------------------ cập nhật

        void Update()
        {
            if (Current == State.Writing) UpdateWritingHold();
            if (GameConfig.ChallengeTimerEnabled && (Current == State.Tracing || Current == State.Writing))
            {
                _timer -= Time.deltaTime;
                _ui.SetTimer(_timer);
                if (_timer <= 0f) Complete(Mathf.Max(1, _accuracies.Count * 3 / Mathf.Max(1, _targets.Count)), 0f);
            }
        }

        // ------------------------------------------------------------------ tô từng nét

        void OnStrokeEnded(Stroke stroke)
        {
            if (Current != State.Tracing || _currentStroke >= _targets.Count) return;
            var target = _targets[_currentStroke];
            var v = StrokeJudge.Judge(stroke.Points, target, _tolerance, _coverage);
            if (v.TooShort)
            {
                _drawing.RemoveStroke(stroke);
                return;
            }
            if (v.Passed)
            {
                _accuracies.Add(v.Accuracy);
                // Nắn nét bé vẽ cho khớp mẫu và tô xanh
                stroke.SetColor(new Color(0.35f, 0.92f, 0.45f));
                _beautifier.Morph(stroke, new ShapeResult { Type = ShapeType.Line, CleanPoints = new List<Vector2>(target) });
                SoundFX.Instance?.Ding();
                StrokePassed?.Invoke();
                _currentStroke++;
                _guide.SetCurrent(_currentStroke);
                if (_currentStroke >= _targets.Count)
                {
                    var (score, stars) = StrokeJudge.LevelScore(_accuracies, _retries);
                    Complete(stars, score);
                }
                else UpdateHint();
            }
            else
            {
                _retries++;
                StrokeFailed?.Invoke();
                SoundFX.Instance?.Fail();
                _toast.Show(GameConfig.Encourages[UnityEngine.Random.Range(0, GameConfig.Encourages.Length)], 1.5f, new Color(1f, 0.85f, 0.5f));
                StartCoroutine(ShakeAndRemove(new List<Stroke> { stroke }));
            }
        }

        /// <summary>Rung nhẹ: lệch ngang x = sin(40t)·0.15·(1−t) trong 0.45s, rồi mờ dần và xóa.</summary>
        IEnumerator ShakeAndRemove(List<Stroke> strokes)
        {
            var originals = new List<List<Vector2>>();
            foreach (var s in strokes) originals.Add(new List<Vector2>(s.Points));
            var buf = new List<Vector2>();
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.45f;
                float dx = Mathf.Sin(t * 40f) * 0.15f * (1f - t);
                for (int i = 0; i < strokes.Count; i++)
                {
                    if (!strokes[i].IsAlive) continue;
                    buf.Clear();
                    foreach (var p in originals[i]) buf.Add(p + new Vector2(dx, 0f));
                    strokes[i].SetPoints(buf);
                }
                yield return null;
            }
            float a = 1f;
            while (a > 0f)
            {
                a -= Time.deltaTime / 0.25f;
                foreach (var s in strokes)
                {
                    if (!s.IsAlive) continue;
                    var c = s.Color;
                    c.a = Mathf.Clamp01(a);
                    s.SetColor(c);
                }
                yield return null;
            }
            foreach (var s in strokes) _drawing.RemoveStroke(s);
        }

        // ------------------------------------------------------------------ màn tự viết

        void UpdateWritingHold()
        {
            var input = HandInput.Instance;
            var stroke = _drawing.CurrentStroke;
            if (input == null || stroke == null || input.Gesture != GestureType.Draw) { _hold.Reset(); return; }
            _hold.Radius = GameConfig.HoldRadius;
            _hold.Duration = Mathf.Min(GameConfig.HoldDuration, 2f);
            bool fired = _hold.Update(input.WorldPosition, stroke.Count, Time.deltaTime);
            if (stroke.Length < GameConfig.HoldMinStrokeLength) return;
            if (_hold.Elapsed > GameConfig.HoldShowDelay) CursorView.ReportProgress(_hold.Progress, new Color(0.6f, 1f, 0.5f));
            if (fired)
            {
                stroke.TrimTo(_hold.HoldStartIndex + 1);
                _drawing.EndStroke(requireRelease: true);
                _hold.Reset();
                SubmitWriting();
            }
        }

        void SubmitWriting()
        {
            if (_drawing.IsDrawing) _drawing.EndStroke(requireRelease: true);
            var strokes = FreeDrawMode.CollectPoints(_drawing.Strokes);
            if (strokes.Count == 0)
            {
                _toast.Show("Bé hãy viết lên bảng trước nhé!", 1.5f);
                return;
            }
            var r = RecognitionPipeline.Shared.Recognize(strokes, RecognizeKind.Letters);
            bool ok = r.IsRecognized && StrokeFont.AreConfusable(r.Id, Level.TargetId);
            if (ok)
            {
                var members = new List<Stroke>(_drawing.Strokes);
                var canonical = RecognitionPipeline.FitToBounds(StrokeFont.Get(Level.TargetId).Strokes, RecognitionPipeline.BoundsOf(strokes));
                _beautifier.MorphGroup(_drawing, members, canonical);
                SoundFX.Instance?.Ding();
                Complete(StrokeJudge.FreeCheckStars(r.Score), r.Score * 100f);
            }
            else
            {
                _retries++;
                SoundFX.Instance?.Fail();
                string looks = r.IsRecognized ? $" (trông giống {r.Display.ToLower()})" : "";
                _toast.Show("Chưa đúng rồi, bé viết lại nhé!" + looks, 2f, new Color(1f, 0.85f, 0.5f));
                StartCoroutine(ShakeAndRemove(new List<Stroke>(_drawing.Strokes)));
            }
        }

        // ------------------------------------------------------------------ xem mẫu

        void PlayDemo()
        {
            if (Current != State.Tracing && Current != State.Writing) return;
            _stateBeforeDemo = Current;
            Current = State.Demo;
            _drawing.InputEnabled = false;
            _ui.SetDemoEnabled(false);
            int d = (int)GameSettings.Current.difficulty;
            _demo.Play(_targets, new Color(1f, 0.6f, 0.25f), GameConfig.GuideWidth[d] * 0.8f, () =>
            {
                if (Current != State.Demo) return;
                Current = _stateBeforeDemo;
                _ui.SetDemoEnabled(true);
                _drawing.EnableInputImmediately();
            });
        }

        // ------------------------------------------------------------------ kết quả

        void Complete(int stars, float score)
        {
            Current = State.Result;
            _drawing.InputEnabled = false;
            _demo.Stop();
            float used = Time.time - _startTime;
            bool record = ProgressData.SaveIfBetter(Level.Id, stars);
            var newStickers = Stickers.UnlockNew();
            StartCoroutine(Celebrate(stars));

            string praise = GameConfig.Praises[UnityEngine.Random.Range(0, GameConfig.Praises.Length)];
            string detail = Level.Type == LevelType.Trace
                ? $"Điểm: {score:0}   ·   Vẽ lại: {_retries} lần"
                : $"Đúng {RecognitionPipeline.DisplayOf(Level.TargetId).ToLower()}!   ·   Độ giống: {score:0}%";
            if (record) detail += "   ·   <color=#FFD633>Kỷ lục mới!</color>";
            if (newStickers.Count > 0) detail += $"\n<color=#7CF08A>Bé được sticker mới: {newStickers[0].Name}!</color>";
            var next = Level.Next;
            _ui.SetHint("");
            _ui.ShowResult(stars, praise, detail, next != null && ProgressData.IsUnlocked(next));
            SoundFX.Instance?.Stars(stars);
            LevelCompleted?.Invoke(Level, stars, score, _retries, used);
        }

        /// <summary>Ẩn nét mẫu, tô màu tươi + làm dày bức vẽ, bắn pháo giấy (và sao lấp lánh nếu 3 sao).</summary>
        IEnumerator Celebrate(int stars)
        {
            yield return new WaitForSeconds(GameConfig.MorphDuration + 0.05f);
            _guide.SetVisible(false);
            var strokes = _drawing.Strokes;
            for (int i = 0; i < strokes.Count; i++)
            {
                strokes[i].SetColor(UITheme.Bright[i % UITheme.Bright.Length]);
                strokes[i].SetWidth(strokes[i].Width * 1.35f);
            }
            _confetti.Play();
            if (stars >= 3) _burst.Play(RecognitionPipeline.BoundsOf(_targets).center);
        }
    }
}
