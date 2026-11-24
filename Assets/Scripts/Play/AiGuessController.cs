using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.UI;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Chế độ chơi đơn "AI đoán hình": đề ngẫu nhiên, GameConfig.AiRoundSeconds (40 giây); CNN trên máy đoán liên tục (≤ 5 lần/giây)
    /// trong lúc bé vẽ. AI đoán trúng (đề đứng top-1, xác suất ≥ AiRecognizeProb) là THẮNG.
    /// Sao: đoán ra trước 7 giây → 3 sao, trước 13 giây → 2 sao, còn lại 1 sao.
    /// </summary>
    public class AiGuessController : MonoBehaviour
    {
        public enum State { Inactive, Playing, Result }
        public State Current { get; private set; } = State.Inactive;

        /// <summary>(đề, thắng?, thời gian ms, nét world) — dùng cho Bộ sưu tập và log.</summary>
        public event Action<string, bool, float, List<List<Vector2>>> RoundFinished;

        DrawingManager _drawing;
        TimedDrawUI _ui;
        ToastUI _toast;
        Confetti _confetti;
        Action _onExit;

        AiCategory _target;
        float _startTime, _timeLeft;
        int _seenVersion = -1;
        string _lastTarget;

        public void Init(DrawingManager drawing, TimedDrawUI ui, ToastUI toast, Confetti confetti, Action onExit)
        {
            _drawing = drawing;
            _ui = ui;
            _toast = toast;
            _confetti = confetti;
            _onExit = onExit;
        }

        void Wire(bool on)
        {
            _ui.BackClicked -= OnBack; _ui.ClearClicked -= OnClear; _ui.PrimaryClicked -= OnNext; _ui.SecondaryClicked -= OnBack;
            if (!on) return;
            _ui.BackClicked += OnBack; _ui.ClearClicked += OnClear; _ui.PrimaryClicked += OnNext; _ui.SecondaryClicked += OnBack;
        }

        void OnBack() { Exit(); _onExit?.Invoke(); }
        void OnClear() { if (Current == State.Playing) _drawing.ClearAll(); }
        void OnNext() => StartRound();

        public bool Enter()
        {
            var clf = DrawingClassifier.Instance;
            if (clf == null || !clf.IsReady)
            {
                _toast.Show("Chưa có model AI. " + (clf != null ? clf.Status : ""), 3f, new Color(1f, 0.6f, 0.5f));
                return false;
            }
            Wire(true);
            StartRound();
            return true;
        }

        void StartRound()
        {
            do { _target = AiCategories.Random(); } while (AiCategories.All.Count > 1 && _target.id == _lastTarget);
            _lastTarget = _target.id;
            _drawing.ClearAll();
            _drawing.CurrentColor = UITheme.Bright[4];
            _drawing.CurrentWidth = 0.14f;
            _ui.Show($"Vẽ: {_target.vi}", false);
            _ui.Guess.SetTitle("AI đoán:");
            _ui.SetCenter("Bắt đầu!", 0.8f);
            _timeLeft = GameConfig.AiRoundSeconds;
            _startTime = Time.time;
            _seenVersion = -1;
            _drawing.EnableInputImmediately();
            Current = State.Playing;
            SoundFX.Instance?.Go();
        }

        public void Exit()
        {
            Wire(false);
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            _ui.Hide();
            Current = State.Inactive;
        }

        void Update()
        {
            if (Current != State.Playing) return;
            _timeLeft -= Time.deltaTime;
            _ui.SetTimer(_timeLeft);
            if (_timeLeft <= 0f)
            {
                Finish(false, null);
                return;
            }
            if (_drawing.Version == _seenVersion || _drawing.Strokes.Count == 0) return;
            _seenVersion = _drawing.Version;
            var strokes = DrawingRasterizer.FromWorld(FreeDrawMode.CollectPoints(_drawing.Strokes));
            DrawingClassifier.Instance.Request(strokes, OnPrediction);
        }

        AiPrediction[] _last;

        void OnPrediction(AiPrediction[] preds)
        {
            if (Current != State.Playing) return;
            _last = preds;
            _ui.Guess.Set(preds, _target.id);
            if (preds.Length > 0 && preds[0].Id == _target.id && preds[0].Prob >= GameConfig.AiRecognizeProb)
                Finish(true, preds);
        }

        void Finish(bool won, AiPrediction[] preds)
        {
            Current = State.Result;
            _drawing.InputEnabled = false;
            float ms = (Time.time - _startTime) * 1000f;
            var mine = StrokeSpace.ToNet(FreeDrawMode.CollectPoints(_drawing.Strokes), PlayArea.Instance != null ? PlayArea.Instance.ContentRect : new Rect(-8, -5, 16, 10));
            if (won)
            {
                int stars = ms < GameConfig.AiStar3Seconds * 1000f ? 3 : ms < GameConfig.AiStar2Seconds * 1000f ? 2 : 1;
                SoundFX.Instance?.Stars(stars);
                _confetti.Play();
                _ui.ShowResult(GameConfig.Praises[UnityEngine.Random.Range(0, GameConfig.Praises.Length)], UITheme.Accent,
                    $"AI đoán ra \"{_target.vi}\" sau {ms / 1000f:0.0} giây!   {new string('★', stars)}{new string('☆', 3 - stars)}",
                    mine, "Bức vẽ của bé", null, null, "Đề mới", "Menu");
            }
            else
            {
                SoundFX.Instance?.Fail();
                string guess = _last != null && _last.Length > 0 ? $"AI đoán là: {_last[0].Vi} ({_last[0].Prob * 100f:0}%)" : "AI chưa đoán được";
                _ui.ShowResult("Hết giờ!", new Color(1f, 0.6f, 0.5f), $"Đề là \"{_target.vi}\". {guess}",
                    mine, "Bức vẽ của bé", null, null, "Thử đề khác", "Menu");
            }
            RoundFinished?.Invoke(_target.id, won, ms, FreeDrawMode.CollectPoints(_drawing.Strokes));
        }
    }
}
