using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.UI;

namespace VeCuChiTay.Challenge
{
    /// <summary>
    /// Điều khiển chế độ Vẽ theo mẫu bằng máy trạng thái:
    ///   Select (chọn màn) → Countdown (3-2-1) → Playing (đồng hồ 30s) → Result (chấm điểm, heatmap).
    /// </summary>
    public class ChallengeManager : MonoBehaviour
    {
        public enum State { Inactive, Select, Countdown, Playing, Result }

        public State Current { get; private set; } = State.Inactive;
        /// <summary>Màn đang chơi, đã đặt vào vùng chơi (world).</summary>
        public TemplateShape Level { get; private set; }
        TemplateShape _design;   // màn gốc (tọa độ thiết kế)
        Placement _placement = Placement.Identity;

        /// <summary>Phát ra khi chấm điểm xong (màn, kết quả, thời gian đã dùng).</summary>
        public event Action<TemplateShape, ScoreResult, float> LevelFinished;
        public event Action<int> CountdownTick;   // 3, 2, 1, 0 (= bắt đầu)

        DrawingManager _drawing;
        TemplateRenderer _template;
        HeatmapRenderer _heatmap;
        ChallengeUI _ui;
        Action _onMenu;

        float _timer;
        int _lastCountdown;
        float _hideCountdownAt;
        static readonly Color PlayerColor = new Color(0.35f, 0.85f, 1f);

        public void Init(DrawingManager drawing, TemplateRenderer template, HeatmapRenderer heatmap, ChallengeUI ui, Action onMenu)
        {
            _drawing = drawing;
            _template = template;
            _heatmap = heatmap;
            _ui = ui;
            _onMenu = onMenu;

            _ui.LevelPicked += StartLevel;
            _ui.MenuClicked += () => _onMenu?.Invoke();
            _ui.FinishClicked += () => { if (Current == State.Playing) Finish(); };
            _ui.RetryClicked += () => { if (Level != null) StartLevel(Level.Index); };
            if (PlayArea.Instance != null) { PlayArea.Instance.Changed -= Relayout; PlayArea.Instance.Changed += Relayout; }
            _ui.SelectClicked += EnterSelect;
            _ui.NextClicked += () =>
            {
                if (Level != null && Level.Index + 1 < TemplateLibrary.Count && ProgressStore.IsUnlocked(Level.Index + 1))
                    StartLevel(Level.Index + 1);
            };
        }

        /// <summary>Vào màn chọn level.</summary>
        public void EnterSelect()
        {
            ResetBoard();
            Current = State.Select;
            _ui.ShowSelect();
        }

        public void Exit()
        {
            ResetBoard();
            _ui.HideAll();
            Current = State.Inactive;
        }

        void ResetBoard()
        {
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            _template.Clear();
            _template.SetVisible(false);
            _heatmap.Clear();
        }

        public void StartLevel(int index)
        {
            if (index < 0 || index >= TemplateLibrary.Count || !ProgressStore.IsUnlocked(index)) return;
            ResetBoard();
            _design = TemplateLibrary.All[index];
            _placement = PlayArea.Instance != null ? PlayArea.Instance.Fit(_design.Bounds, 1.6f) : Placement.Identity;
            Level = _design.Placed(_placement);
            _template.Show(Level);
            _drawing.CurrentColor = PlayerColor;
            _drawing.CurrentWidth = GameConfig.BrushWidths[1];
            _ui.ShowHud($"Màn {index + 1}: {Level.Name}");
            _ui.SetTimer(GameConfig.ChallengeTime);
            _timer = GameConfig.CountdownSeconds;
            _lastCountdown = -1;
            _hideCountdownAt = 0f;
            Current = State.Countdown;
        }

        void OnEnable()
        {
            if (PlayArea.Instance != null) PlayArea.Instance.Changed += Relayout;
        }

        void OnDisable()
        {
            if (PlayArea.Instance != null) PlayArea.Instance.Changed -= Relayout;
        }

        /// <summary>
        /// Màn hình đổi kích thước (hoặc HUD vừa hiện): đặt lại hình mẫu vào vùng chơi mới và biến đổi
        /// các nét người chơi đã vẽ theo cùng phép biến đổi để vẫn khớp với mẫu.
        /// </summary>
        void Relayout()
        {
            if (_design == null || Current == State.Inactive || Current == State.Select || PlayArea.Instance == null) return;
            var old = _placement;
            _placement = PlayArea.Instance.Fit(_design.Bounds, 1.6f);
            Level = _design.Placed(_placement);
            if (Current != State.Result) _template.Show(Level);
            foreach (var s in _drawing.Strokes)
            {
                var pts = new List<Vector2>(s.Points.Count);
                foreach (var p in s.Points) pts.Add(_placement.Apply(old.Inverse(p)));
                s.SetPoints(pts);
            }
        }

        void Update()
        {
            switch (Current)
            {
                case State.Countdown: UpdateCountdown(); break;
                case State.Playing: UpdatePlaying(); break;
            }
        }

        void UpdateCountdown()
        {
            _timer -= Time.deltaTime;
            int n = Mathf.CeilToInt(_timer);
            if (n == _lastCountdown) return;
            _lastCountdown = n;
            CountdownTick?.Invoke(Mathf.Max(0, n));
            if (n > 0)
            {
                _ui.SetCountdown(n.ToString());
                return;
            }
            // Hết đếm ngược: hiện "Bắt đầu!" một lúc và cho vẽ ngay
            _ui.SetCountdown("Bắt đầu!");
            _hideCountdownAt = Time.time + 0.7f;
            _timer = GameConfig.ChallengeTime;
            _drawing.EnableInputImmediately();
            Current = State.Playing;
        }

        void UpdatePlaying()
        {
            if (_hideCountdownAt > 0f && Time.time >= _hideCountdownAt)
            {
                _hideCountdownAt = 0f;
                _ui.SetCountdown("");
            }
            _timer -= Time.deltaTime;
            _ui.SetTimer(_timer);
            if (_timer <= 0f) Finish();
        }

        /// <summary>Kết thúc lượt: chấm điểm, lưu sao, hiện heatmap + bảng kết quả.</summary>
        public void Finish()
        {
            _drawing.InputEnabled = false;
            var strokes = new List<IList<Vector2>>();
            foreach (var s in _drawing.Strokes) strokes.Add(s.Points);
            var result = ScoreCalculator.Compute(Level, strokes);

            _drawing.SetAllVisible(false);
            _heatmap.Show(result, GameConfig.BrushWidths[1]);

            bool newRecord = ProgressStore.SaveIfBetter(Level.Index, result.Stars);
            bool hasNext = Level.Index + 1 < TemplateLibrary.Count && ProgressStore.IsUnlocked(Level.Index + 1);
            _ui.ShowResult(Level, result, newRecord, hasNext);
            Current = State.Result;
            float used = GameConfig.ChallengeTime - Mathf.Max(0f, _timer);
            LevelFinished?.Invoke(Level, result, used);
        }
    }
}
