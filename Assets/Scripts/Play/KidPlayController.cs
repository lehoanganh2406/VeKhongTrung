using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Audio;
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
    /// Màn "Trace" (vẽ theo hình mẫu): hình mẫu mờ nằm bên dưới, bé TỰ VẼ theo — bao nhiêu nét, thứ tự, hướng nào cũng
    /// được, không chấm từng nét. Gợi ý trên HUD cho biết đã tô được bao nhiêu %. Bé bấm ✓ (Xong) → StrokeJudge chấm CẢ
    /// BỨC: mọi nét mẫu phải được tô đủ (độ phủ) và mực phải nằm sát mẫu (độ chính xác).
    /// CHƯA ĐẠT: không xóa bức vẽ — các đoạn còn thiếu nhấp nháy màu cam, nét vẽ lạc ra ngoài rung rồi biến mất,
    /// bé vẽ tiếp rồi bấm ✓ lại (mỗi lần trừ nhẹ điểm). ĐẠT → kết quả 1–3 sao. Nút ↶ xóa nét vừa vẽ.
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

        /// <summary>Bấm ✓ ở màn vẽ theo mẫu: đạt / chưa đạt.</summary>
        public event Action DrawingPassed, DrawingFailed;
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
        int _retries;
        float _size, _startTime, _timer;
        State _stateBeforeDemo;
        readonly HoldDetector _hold = new HoldDetector(GameConfig.HoldRadius, 1.5f);
        Color _brushColor;

        // BÀI KIỂM TRA (StartQuiz): chuỗi GameConfig.QuizQuestions màn ĐÃ QUA (trộn chủ đề). Không có nét mờ trên giấy, không có
        // "Xem mẫu" — chỉ thẻ "Hình mẫu" nhỏ ở góc; bé tự vẽ lại ở đâu cũng được rồi bấm ✓ → StrokeJudge.JudgeQuiz (co bức vẽ vào
        // khung mẫu, ngưỡng dễ hơn) hoặc nhận dạng đúng ký tự/hình → đúng. Chấm xong: hiện hình mẫu thật trên giấy ~1.5 s rồi sang
        // câu CHƯA LÀM kế tiếp. Bé đi tới / lui giữa các câu (◀ ▶ hoặc bấm chấm số câu): bài vẽ của từng câu được GIỮ LẠI
        // (QuizAnswer, tọa độ thiết kế của màn → đổi cỡ màn hình vẫn đúng chỗ), sửa rồi bấm ✓ để chấm lại. Có Bút / Tẩy (4 cỡ) /
        // 8 màu. Làm hết → "Nộp bài" → sao theo số câu đúng (không ghi tiến độ).
        bool _quiz, _quizFinished, _eraserOn;
        readonly List<LevelDefinition> _quizLevels = new List<LevelDefinition>();
        int _quizIndex, _quizColor = -1;

        /// <summary>Bài làm một câu: các nét (tọa độ thiết kế của màn) + màu/độ dày; Result −1 chưa chấm, 0 chưa đúng, 1 đúng.</summary>
        class QuizAnswer
        {
            public readonly List<List<Vector2>> Strokes = new List<List<Vector2>>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<float> Widths = new List<float>();
            public int Result = -1;
            public float Score;
        }
        readonly List<QuizAnswer> _answers = new List<QuizAnswer>();
        EraserCursor _eraserCursor;

        /// <summary>Đang làm bài kiểm tra.</summary>
        public bool InQuiz => _quiz;
        /// <summary>Câu đang làm (0..).</summary>
        public int QuizIndex => _quizIndex;
        /// <summary>Số câu đúng của bài kiểm tra đang làm.</summary>
        public int QuizCorrect { get { int n = 0; foreach (var a in _answers) if (a.Result == 1) n++; return n; } }
        /// <summary>Trạng thái câu i: −1 chưa chấm, 0 chưa đúng, 1 đúng.</summary>
        public int QuizResult(int i) => i >= 0 && i < _answers.Count ? _answers[i].Result : -1;
        /// <summary>Số nét đã lưu của câu i (test).</summary>
        public int QuizSavedStrokes(int i) => i >= 0 && i < _answers.Count ? _answers[i].Strokes.Count : 0;
        /// <summary>Thoát bài kiểm tra (nút Về / Bản đồ) — GameFlow đặt = về menu chính.</summary>
        public Action QuizExit;
        /// <summary>Làm bài mới (nút Chơi lại ở kết quả bài kiểm tra).</summary>
        public Action QuizRestart;
        /// <summary>(số câu đúng, tổng số câu, số sao)</summary>
        public event Action<int, int, int> QuizCompleted;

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

            _ui.BackClicked += Leave;
            _ui.LevelsClicked += Leave;
            _ui.RetryClicked += () =>
            {
                if (_quiz && _quizFinished) { if (QuizRestart != null) QuizRestart(); return; }
                if (_quiz) { ClearQuizQuestion(); return; }
                if (Level != null) StartLevel(Level);
            };
            _ui.QuizPrevClicked += () => GoToQuestion(_quizIndex - 1);
            _ui.QuizNextClicked += () => GoToQuestion(_quizIndex + 1);
            _ui.QuizGotoClicked += GoToQuestion;
            _ui.QuizSubmitClicked += () => { if (CanNavigate) FinishQuiz(); };
            _ui.QuizPenClicked += () => SetQuizEraser(false);
            _ui.QuizEraserClicked += () =>
            {
                if (!ToolsActive) return;
                bool already = _eraserOn;
                SetQuizEraser(true);
                _ui.SetQuizEraserSizesOpen(!already || !_ui.QuizEraserSizesOpen);
            };
            _ui.QuizEraserSizeClicked += SetQuizEraserSize;
            _ui.QuizColorClicked += SetQuizColor;
            _ui.NextClicked += () =>
            {
                var next = Level?.Next;
                if (next != null && ProgressData.IsUnlocked(next)) StartLevel(next);
            };
            _ui.DemoClicked += PlayDemo;
            _ui.CheckClicked += () =>
            {
                if (_quiz && (Current == State.Writing || Current == State.Tracing)) SubmitQuiz();
                else if (Current == State.Writing) SubmitWriting();
                else if (Current == State.Tracing) SubmitTrace();
            };
            _ui.UndoClicked += () =>
            {
                if (Current != State.Tracing && Current != State.Writing) return;
                if (_drawing.IsDrawing) _drawing.EndStroke(requireRelease: true);
                _drawing.Undo();
                UpdateProgress();
            };
            _drawing.StrokeEnded += OnStrokeEnded;
            // Tẩy bớt nét ở màn vẽ theo mẫu → cập nhật % đã tô
            _drawing.StrokeRemoved += _ => { if (Current == State.Tracing && !_quiz) UpdateProgress(); };
            if (PlayArea.Instance != null) PlayArea.Instance.Changed += Relayout;
        }

        // ------------------------------------------------------------------ vào / ra màn

        void Leave()
        {
            bool quiz = _quiz;
            Exit();
            if (quiz) QuizExit?.Invoke();
            else _onBack?.Invoke();
        }

        /// <summary>Bắt đầu bài kiểm tra với danh sách màn (đã qua) cho trước.</summary>
        public void StartQuiz(IList<LevelDefinition> levels)
        {
            if (levels == null || levels.Count == 0) return;
            _quizLevels.Clear();
            _quizLevels.AddRange(levels);
            _answers.Clear();
            foreach (var _ in levels) _answers.Add(new QuizAnswer());
            _quiz = true;
            _quizFinished = false;
            _eraserOn = false;
            _quizColor = -1;
            _quizIndex = 0;
            _drawing.SetEraserSize(GameSettings.Current.eraserSize, save: false);
            BeginLevel(_quizLevels[0]);
        }

        /// <summary>
        /// Chọn ngẫu nhiên tối đa `count` màn đã có ≥ 1 sao (trộn mọi chủ đề, không trùng). Hàm thuần theo `stars` để test.
        /// </summary>
        public static List<LevelDefinition> PickQuizLevels(IEnumerable<ThemeDefinition> themes, Func<string, int> stars, int count, System.Random rng)
        {
            var passed = new List<LevelDefinition>();
            foreach (var t in themes)
                foreach (var l in t.Levels)
                    if (l.Strokes.Count > 0 && stars(l.Id) >= 1) passed.Add(l);
            for (int i = passed.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (passed[i], passed[j]) = (passed[j], passed[i]);
            }
            if (passed.Count > count) passed.RemoveRange(count, passed.Count - count);
            return passed;
        }

        public void StartLevel(LevelDefinition level)
        {
            _quiz = false;
            _eraserOn = false;   // mỗi màn bắt đầu bằng Bút
            BeginLevel(level);
        }

        void BeginLevel(LevelDefinition level)
        {
            if (level == null) return;
            StopAllCoroutines();
            _demo.Stop();
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            Level = level;
            _retries = 0;
            _startTime = Time.time;
            _timer = GameConfig.ChallengeTime;

            bool free = level.Type == LevelType.FreeCheck;
            _ui.ShowHud(_quiz ? $"Kiểm tra: câu {_quizIndex + 1}/{_quizLevels.Count}" : $"{level.Index + 1}. {level.Name}");
            _ui.SetDemoEnabled(true);
            _ui.SetDemoVisible(!_quiz);
            _ui.SetTimer(GameConfig.ChallengeTimerEnabled ? _timer : -1f);
            // Bút sáp màu chủ đề, đậm hơn một chút để nổi trên giấy trắng
            _brushColor = level.Theme != null ? KidPalette.Darker(level.Theme.Color, 0.85f) : KidPalette.Blue;
            _drawing.CurrentColor = _brushColor;
            Layout();

            if (_quiz)
            {
                // Không có nét mờ: chỉ thẻ hình mẫu nhỏ ở góc + công cụ + thanh chuyển câu; bài vẽ đã lưu của câu này hiện lại
                _guide.Clear();
                _guide.SetVisible(false);
                var color = level.Theme != null ? level.Theme.Color : KidPalette.Blue;
                _ui.ShowSample(IconFactory.FromStrokes("level_" + level.Id, level.Strokes, 0.1f), color);
                _ui.SetPrompt("");
                _ui.SetQuizMode(true, _quizLevels.Count);
                if (_quizColor >= 0) _drawing.CurrentColor = GameConfig.Palette[_quizColor];
                _ui.SetQuizColor(_quizColor);
                _ui.SetQuizTool(_eraserOn);
                _ui.SetQuizEraserSize(_drawing.SetEraserSize(GameSettings.Current.eraserSize, save: false));
                _drawing.Eraser = _eraserOn;
                var ans = _answers[_quizIndex];
                for (int i = 0; i < ans.Strokes.Count; i++)
                {
                    var pts = new List<Vector2>(ans.Strokes[i].Count);
                    foreach (var p in ans.Strokes[i]) pts.Add(_placement.Apply(p));
                    _drawing.AddStroke(pts, ans.Colors[i], ans.Widths[i]);
                }
                Current = free ? State.Writing : State.Tracing;
                UpdateQuizUi();
            }
            else if (free)
            {
                _guide.Clear();
                _guide.SetVisible(false);
                _ui.SetPrompt($"Bé hãy viết {RecognitionPipeline.DisplayOf(level.TargetId).ToLower()}");
                _ui.SetHint("Viết xong thì giữ yên ngón tay hoặc bấm nút xanh");
                Current = State.Writing;
            }
            else
            {
                _guide.Show(_targets, GameSettings.Current.difficulty);
                _ui.SetPrompt("");
                Current = State.Tracing;
                UpdateProgress();
            }
            if (!_quiz)
            {
                // Màn thường: cột Bút / Tẩy (không ô màu — vẽ màu chủ đề)
                _ui.SetTools(true, colors: false);
                _ui.SetQuizTool(_eraserOn);
                _ui.SetQuizEraserSize(_drawing.SetEraserSize(GameSettings.Current.eraserSize, save: false));
                _drawing.Eraser = _eraserOn;
            }
            _drawing.EnableInputImmediately();
        }

        public void Exit()
        {
            _quiz = false;
            _quizFinished = false;
            _drawing.Eraser = false;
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
            foreach (var s in Level.Strokes) _targets.Add(StrokeMath.Densify(_placement.Apply(s)));
            Rect placed = RecognitionPipeline.BoundsOf(_targets);
            _size = Mathf.Max(1f, placed.size.magnitude);
            int d = (int)GameSettings.Current.difficulty;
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
            if (!_quiz && (Current == State.Tracing || Current == State.Result && Level.Type == LevelType.Trace))
                _guide.Show(_targets, GameSettings.Current.difficulty);
        }

        // ------------------------------------------------------------------ cập nhật

        void Update()
        {
            if (Current != State.Inactive)
            {
                if (_drawing.IsErasing && _ui.QuizEraserSizesOpen) _ui.SetQuizEraserSizesOpen(false);
                _eraserCursor ??= new EraserCursor(transform, "PlayEraserRing");
                _eraserCursor.Update(_drawing, ToolsActive);
            }
            if (Current == State.Writing && !_eraserOn) UpdateWritingHold();
            if (GameConfig.ChallengeTimerEnabled && (Current == State.Tracing || Current == State.Writing))
            {
                _timer -= Time.deltaTime;
                _ui.SetTimer(_timer);
                if (_timer <= 0f)
                {
                    if (Current == State.Tracing) { var (score, stars) = StrokeJudge.LevelScore(Judge(), _retries); Complete(stars, score); }
                    else Complete(1, 0f);
                }
            }
        }

        // ------------------------------------------------------------------ vẽ theo hình mẫu

        /// <summary>Chấm các nét hiện có; `judged` = các nét theo đúng thứ tự chỉ số trong verdict.StrayStrokes.</summary>
        DrawingVerdict Judge(List<Stroke> judged = null)
        {
            judged ??= new List<Stroke>();
            judged.Clear();
            var pts = new List<List<Vector2>>();
            foreach (var s in _drawing.Strokes)
                if (s != null && s.IsAlive && s.Count > 0) { judged.Add(s); pts.Add(s.Points); }
            return StrokeJudge.JudgeDrawing(pts, _targets, _size, (int)GameSettings.Current.difficulty);
        }

        void OnStrokeEnded(Stroke stroke)
        {
            if (Current != State.Tracing) return;
            _guide.ClearMissing();
            UpdateProgress();
        }

        /// <summary>Gợi ý trên HUD: đã tô được bao nhiêu % hình mẫu (KHÔNG tự kết thúc màn).</summary>
        void UpdateProgress()
        {
            if (Current != State.Tracing || _quiz) return;
            if (_drawing.Strokes.Count == 0) { _ui.SetHint("Bé vẽ theo hình mờ, vẽ xong bấm nút xanh"); return; }
            var v = Judge();
            _ui.SetHint($"Đã tô được {Mathf.RoundToInt(v.Coverage * 100f)}% hình — vẽ xong bấm nút xanh");
        }

        void SubmitTrace()
        {
            if (_drawing.IsDrawing) _drawing.EndStroke(requireRelease: true);
            if (_drawing.Strokes.Count == 0)
            {
                _toast.Show("Bé hãy vẽ theo hình mẫu trước nhé!", 1.5f);
                return;
            }
            var judged = new List<Stroke>();
            var v = Judge(judged);
            if (v.Passed)
            {
                SoundFX.Instance?.Ding();
                DrawingPassed?.Invoke();
                var (score, stars) = StrokeJudge.LevelScore(v, _retries);
                Complete(stars, score, v);
                return;
            }

            _retries++;
            DrawingFailed?.Invoke();
            SoundFX.Instance?.Fail();
            int d = (int)GameSettings.Current.difficulty;
            string msg;
            if (v.Precision < GameConfig.TracePrecision[d] && v.StrayStrokes.Count > 0)
            {
                // Nét lạc ra ngoài hình mẫu: rung rồi xóa, phần còn lại giữ nguyên
                var stray = new List<Stroke>();
                foreach (int i in v.StrayStrokes) stray.Add(judged[i]);
                StartCoroutine(ShakeAndRemove(stray));
                msg = "Có nét vẽ ra ngoài hình mẫu rồi — bé vẽ lại sát theo hình nhé!";
            }
            else if (v.Precision < GameConfig.TracePrecision[d])
                msg = "Bé vẽ lệch khỏi hình mẫu nhiều quá — bấm ↶ xóa nét lệch rồi vẽ lại nhé!";
            else
                msg = $"Bé mới tô được {Mathf.RoundToInt(v.Coverage * 100f)}% — tô tiếp phần màu cam nhé!";
            if (v.MinStrokeCoverage < GameConfig.TraceCoverage[d]) _guide.HighlightMissing(v.Missing);
            _toast.Show(msg, 2.5f, new Color(1f, 0.85f, 0.5f));
            UpdateProgress();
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
            UpdateProgress();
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
                if (_quiz) SubmitQuiz();
                else SubmitWriting();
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

        // ------------------------------------------------------------------ bài kiểm tra

        void SubmitQuiz()
        {
            if (_drawing.IsDrawing) _drawing.EndStroke(requireRelease: true);
            var strokes = FreeDrawMode.CollectPoints(_drawing.Strokes);
            if (strokes.Count == 0)
            {
                _toast.Show("Bé hãy vẽ lại hình mẫu ở góc trước nhé!", 1.5f);
                return;
            }
            var v = StrokeJudge.JudgeQuiz(strokes, _targets);
            bool ok = v.Passed;
            float score = StrokeJudge.LevelScore(v, 0).score;
            // Chữ / số / hình có trong thư viện: nhận dạng đúng cũng tính là đúng (bé viết kiểu khác vẫn được)
            if (!string.IsNullOrEmpty(Level.TargetId))
            {
                var r = RecognitionPipeline.Shared.Recognize(strokes, RecognizeKind.Both);
                if (r.IsRecognized && (r.Id == Level.TargetId || StrokeFont.AreConfusable(r.Id, Level.TargetId)))
                {
                    ok = true;
                    score = Mathf.Max(score, r.Score * 100f);
                }
            }
            var ans = _answers[_quizIndex];
            ans.Result = ok ? 1 : 0;
            ans.Score = score;
            SaveQuizAnswer();
            StartCoroutine(QuizFeedback(ok));
        }

        /// <summary>Đang ở câu (không phải lúc đang hiện đáp án / đã nộp) → được chuyển câu, đổi công cụ.</summary>
        bool CanNavigate => _quiz && !_quizFinished && (Current == State.Tracing || Current == State.Writing);

        /// <summary>Hiện hình mẫu thật trên giấy một lúc rồi sang câu CHƯA LÀM kế tiếp (hết câu → ở lại, chờ "Nộp bài").</summary>
        IEnumerator QuizFeedback(bool ok)
        {
            Current = State.Result;
            _drawing.InputEnabled = false;
            UpdateQuizUi();
            _ui.SetHint(ok ? "Đúng rồi! Giỏi quá!" : "Chưa giống lắm — đây là hình mẫu nè!");
            if (ok) { SoundFX.Instance?.Ding(); Haptics.Success(); }
            else SoundFX.Instance?.Fail();
            _toast.Show(ok ? "Đúng rồi!" : "Chưa giống lắm — xem hình mẫu nhé!", 1.4f, ok ? new Color(0.6f, 1f, 0.7f) : new Color(1f, 0.85f, 0.5f));
            _guide.Show(_targets, Difficulty.Easy);
            yield return new WaitForSeconds(ok ? 1.3f : 2f);
            _guide.Clear();
            int next = NextUnanswered(_quizIndex);
            if (next >= 0) { GoToQuestion(next, save: false); yield break; }
            // Làm hết rồi: ở lại câu này (sửa được), hiện nút "Nộp bài"
            Current = Level.Type == LevelType.FreeCheck ? State.Writing : State.Tracing;
            _drawing.EnableInputImmediately();
            UpdateQuizUi();
            _ui.SetHint("Bé đã làm hết! Bấm \"Nộp bài\" — hoặc quay lại sửa câu khác");
        }

        /// <summary>Câu chưa chấm đầu tiên sau `from` (vòng lại từ đầu); −1 nếu đã chấm hết.</summary>
        int NextUnanswered(int from)
        {
            for (int k = 1; k <= _answers.Count; k++)
            {
                int i = (from + k) % _answers.Count;
                if (_answers[i].Result < 0) return i;
            }
            return -1;
        }

        /// <summary>Chuyển sang câu i (lưu bài vẽ câu hiện tại trước).</summary>
        public void GoToQuestion(int i) => GoToQuestion(i, true);

        void GoToQuestion(int i, bool save)
        {
            if (!_quiz || _quizFinished || i < 0 || i >= _quizLevels.Count) return;
            if (save)
            {
                if (!CanNavigate || i == _quizIndex) return;
                SaveQuizAnswer();
            }
            _quizIndex = i;
            BeginLevel(_quizLevels[i]);
        }

        /// <summary>Lưu các nét của câu hiện tại (đổi về tọa độ thiết kế của màn).</summary>
        void SaveQuizAnswer()
        {
            if (!_quiz || _quizIndex >= _answers.Count) return;
            if (_drawing.IsDrawing) _drawing.EndStroke(requireRelease: true);
            var ans = _answers[_quizIndex];
            ans.Strokes.Clear(); ans.Colors.Clear(); ans.Widths.Clear();
            foreach (var st in _drawing.Strokes)
            {
                if (st == null || !st.IsAlive || st.Count == 0) continue;
                var pts = new List<Vector2>(st.Points.Count);
                foreach (var p in st.Points) pts.Add(_placement.Inverse(p));
                ans.Strokes.Add(pts);
                ans.Colors.Add(st.Color);
                ans.Widths.Add(st.Width);
            }
        }

        /// <summary>Nút Làm lại (giữ) trong bài kiểm tra: xóa bài vẽ câu này, câu trở về "chưa làm".</summary>
        void ClearQuizQuestion()
        {
            if (!CanNavigate) return;
            _drawing.ClearAll();
            _answers[_quizIndex].Result = -1;
            SaveQuizAnswer();
            UpdateQuizUi();
        }

        /// <summary>Đang vẽ (màn thường hoặc kiểm tra) → dùng được Bút / Tẩy.</summary>
        bool ToolsActive => Current == State.Tracing || Current == State.Writing;

        /// <summary>Bút (off) / Tẩy (on) — dùng chung màn "Bé tập vẽ" và Kiểm tra.</summary>
        void SetQuizEraser(bool on)
        {
            _eraserOn = on;
            _drawing.Eraser = on;
            _ui.SetQuizTool(on);
        }

        void SetQuizEraserSize(int idx)
        {
            _ui.SetQuizEraserSize(_drawing.SetEraserSize(idx));
            _ui.SetQuizEraserSizesOpen(false);
        }

        /// <summary>Chọn màu bút (giữ cho các câu sau) → tự quay về Bút.</summary>
        void SetQuizColor(int idx)
        {
            if (!_quiz || idx < 0 || idx >= GameConfig.Palette.Length) return;
            _quizColor = idx;
            _drawing.CurrentColor = GameConfig.Palette[idx];
            _ui.SetQuizColor(idx);
            SetQuizEraser(false);
        }

        /// <summary>Tiêu đề, gợi ý theo trạng thái câu, thanh chuyển câu.</summary>
        void UpdateQuizUi()
        {
            if (!_quiz) return;
            var status = new int[_answers.Count];
            for (int i = 0; i < status.Length; i++) status[i] = _answers[i].Result;
            _ui.SetQuizNav(_quizIndex, status, CanNavigate);
            if (Current == State.Result) return;
            int r = _answers[_quizIndex].Result;
            _ui.SetHint(r == 1 ? "Câu này bé làm ĐÚNG rồi! Sửa rồi bấm nút xanh để chấm lại nhé"
                : r == 0 ? "Câu này chưa đúng — vẽ lại theo hình mẫu rồi bấm nút xanh nhé"
                : "Nhìn hình mẫu ở góc, bé tự vẽ lại rồi bấm nút xanh");
        }

        void FinishQuiz()
        {
            SaveQuizAnswer();
            _quizFinished = true;
            _drawing.InputEnabled = false;
            _drawing.Eraser = false;
            int total = _quizLevels.Count, correct = QuizCorrect;
            float scoreSum = 0f;
            foreach (var a in _answers) if (a.Result == 1) scoreSum += a.Score;
            int stars = StrokeJudge.QuizStars(correct, total);
            Current = State.Result;
            _ui.ShowSample(null, Color.white);
            _ui.SetQuizMode(false);
            _ui.SetHint("");
            string praise = correct == total ? "Xuất sắc! Đúng hết luôn!" : GameConfig.Praises[UnityEngine.Random.Range(0, GameConfig.Praises.Length)];
            string detail = $"Bé vẽ đúng {correct}/{total} câu";
            if (correct > 0) detail += $"   ·   Điểm TB: {scoreSum / correct:0}";
            if (correct < total) detail += "\nÔn lại các màn chưa đúng ở \"Bé tập vẽ\" nhé!";
            _ui.ShowResult(stars, praise, detail, false);
            SoundFX.Instance?.Stars(stars);
            if (stars > 0) _confetti.Play();
            QuizCompleted?.Invoke(correct, total, stars);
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

        void Complete(int stars, float score, DrawingVerdict verdict = null)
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
                ? (verdict != null
                    ? $"Điểm: {score:0}   ·   Tô đủ {verdict.Coverage * 100f:0}%   ·   Sát mẫu {verdict.Precision * 100f:0}%   ·   Vẽ lại: {_retries} lần"
                    : $"Điểm: {score:0}")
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
