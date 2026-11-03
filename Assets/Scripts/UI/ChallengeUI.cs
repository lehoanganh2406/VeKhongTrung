using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Challenge;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Giao diện chế độ Vẽ theo mẫu: màn chọn level (3x3), thanh HUD (tên màn, đồng hồ, nút),
    /// chữ đếm ngược 3-2-1 và bảng kết quả (sao, điểm, nút).
    /// </summary>
    public class ChallengeUI : MonoBehaviour
    {
        static readonly Color StarOn = new Color(1f, 0.82f, 0.2f);
        static readonly Color StarOff = new Color(1f, 1f, 1f, 0.15f);

        // Chọn màn
        RectTransform _select;
        readonly List<DwellButton> _levelButtons = new List<DwellButton>();
        readonly List<Image[]> _levelStars = new List<Image[]>();
        public event Action<int> LevelPicked;
        public event Action MenuClicked;

        // HUD
        RectTransform _hud;
        Text _hudTitle, _hudTimer;
        public event Action FinishClicked, RetryClicked, SelectClicked, NextClicked;

        // Đếm ngược
        Text _countdown;

        // Kết quả
        RectTransform _result;
        Text _resultTitle, _resultScore, _resultDetail;
        Image[] _resultStars;
        DwellButton _nextButton;

        public RectTransform Hud => _hud;

        public void Build(Transform parent)
        {
            BuildSelect(parent);
            BuildHud(parent);
            BuildCountdown(parent);
            BuildResult(parent);
            HideAll();
        }

        // ------------------------------------------------------------------ chọn màn

        void BuildSelect(Transform parent)
        {
            _select = UIFactory.CreateRect(parent, "LevelSelect");
            UIFactory.Stretch(_select);
            var bg = _select.gameObject.AddComponent<Image>();
            bg.sprite = RenderUtil.White;
            bg.color = new Color(0.05f, 0.06f, 0.1f, 0.88f);
            bg.raycastTarget = false;

            var title = UIFactory.CreateText(_select, "Title", "VẼ THEO MẪU — CHỌN MÀN", 64, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1400, 90));
            var hint = UIFactory.CreateText(_select, "Hint",
                "Đạt ít nhất 1 sao để mở màn tiếp theo · Giữ con trỏ 1 giây trên màn muốn chơi", 26, UITheme.TextDim);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -145), new Vector2(1400, 40));

            Vector2 size = new Vector2(440, 190);
            for (int i = 0; i < TemplateLibrary.Count; i++)
            {
                int idx = i, row = i / 3, col = i % 3;
                var b = UIFactory.CreateButton(_select, "Level" + i, "", size, () => LevelPicked?.Invoke(idx), 34);
                UIFactory.Place(b.Rect, new Vector2(0.5f, 0.5f), new Vector2((col - 1) * 480f, 150f - row * 220f), size);
                b.Label.rectTransform.offsetMin = new Vector2(10, 60);
                var stars = new Image[3];
                for (int s = 0; s < 3; s++)
                {
                    stars[s] = UIFactory.CreateImage(b.Rect, "Star" + s, StarOff, RenderUtil.Star);
                    UIFactory.Place(stars[s].rectTransform, new Vector2(0.5f, 0f), new Vector2((s - 1) * 60f, 18f), new Vector2(52, 52));
                }
                _levelButtons.Add(b);
                _levelStars.Add(stars);
            }

            var menu = UIFactory.CreateButton(_select, "Menu", "Menu", new Vector2(300, 80), () => MenuClicked?.Invoke());
            UIFactory.Place(menu.Rect, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(300, 80));
        }

        public void ShowSelect()
        {
            HideAll();
            for (int i = 0; i < _levelButtons.Count; i++)
            {
                var t = TemplateLibrary.All[i];
                bool unlocked = ProgressStore.IsUnlocked(i);
                int stars = ProgressStore.GetStars(i);
                var b = _levelButtons[i];
                b.Interactable = unlocked;
                b.SetLabel(unlocked ? $"{i + 1}. {t.Name}" : $"{i + 1}. {t.Name}\n<size=24>(Khóa)</size>");
                for (int s = 0; s < 3; s++) _levelStars[i][s].color = s < stars ? StarOn : StarOff;
            }
            _select.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ HUD

        void BuildHud(Transform parent)
        {
            var bg = UIFactory.CreatePanel(parent, "ChallengeHUD", new Color(0.1f, 0.12f, 0.18f, 0.85f));
            _hud = bg.rectTransform;
            _hud.anchorMin = new Vector2(0f, 1f);
            _hud.anchorMax = new Vector2(1f, 1f);
            _hud.pivot = new Vector2(0.5f, 1f);
            _hud.anchoredPosition = Vector2.zero;
            _hud.sizeDelta = new Vector2(0f, 96f);
            UIHitTest.Register(_hud);

            _hudTitle = UIFactory.CreateText(_hud, "Title", "", 34, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Place(_hudTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(30, 0), new Vector2(600, 80));
            _hudTimer = UIFactory.CreateText(_hud, "Timer", "", 56, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_hudTimer.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-120, 0), new Vector2(300, 90));

            AddHudButton("Hoàn thành", 0, () => FinishClicked?.Invoke());
            AddHudButton("Làm lại", 1, () => RetryClicked?.Invoke());
            AddHudButton("Chọn màn", 2, () => SelectClicked?.Invoke());
        }

        void AddHudButton(string label, int slotFromRight, Action onClick)
        {
            var size = new Vector2(220, 74);
            var b = UIFactory.CreateButton(_hud, "Btn" + label, label, size, onClick, 28);
            UIFactory.Place(b.Rect, new Vector2(1f, 0.5f), new Vector2(-20 - (2 - slotFromRight) * 236f, 0), size);
        }

        public void ShowHud(string title)
        {
            HideAll();
            _hudTitle.text = title;
            _hud.gameObject.SetActive(true);
        }

        public void SetTimer(float seconds)
        {
            _hudTimer.text = Mathf.CeilToInt(Mathf.Max(0f, seconds)) + "s";
            _hudTimer.color = seconds <= 5f ? new Color(1f, 0.4f, 0.35f) : UITheme.Accent;
        }

        // ------------------------------------------------------------------ đếm ngược

        void BuildCountdown(Transform parent)
        {
            _countdown = UIFactory.CreateText(parent, "Countdown", "", GameConfig.FontSizeHuge, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_countdown.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 260));
            UIFactory.AddShadow(_countdown);
        }

        public void SetCountdown(string text)
        {
            _countdown.text = text;
            _countdown.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        // ------------------------------------------------------------------ kết quả

        void BuildResult(Transform parent)
        {
            var bg = UIFactory.CreatePanel(parent, "Result", UITheme.PanelColor);
            _result = bg.rectTransform;
            UIFactory.Place(_result, new Vector2(1f, 0.5f), new Vector2(-20, -40), new Vector2(520, 760));
            UIHitTest.Register(_result);

            _resultTitle = UIFactory.CreateText(_result, "Title", "", 46, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(480, 70));

            _resultStars = new Image[3];
            for (int s = 0; s < 3; s++)
            {
                _resultStars[s] = UIFactory.CreateImage(_result, "Star" + s, StarOff, RenderUtil.Star);
                UIFactory.Place(_resultStars[s].rectTransform, new Vector2(0.5f, 1f), new Vector2((s - 1) * 130f, -110), new Vector2(120, 120));
            }

            _resultScore = UIFactory.CreateText(_result, "Score", "", 64, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_resultScore.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -245), new Vector2(480, 80));
            _resultDetail = UIFactory.CreateText(_result, "Detail", "", 28, UITheme.TextDim, TextAnchor.UpperCenter);
            UIFactory.Place(_resultDetail.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(480, 150));

            var size = new Vector2(440, 72);
            var retry = UIFactory.CreateButton(_result, "Retry", "Làm lại", size, () => RetryClicked?.Invoke());
            UIFactory.Place(retry.Rect, new Vector2(0.5f, 0f), new Vector2(0, 196), size);
            _nextButton = UIFactory.CreateButton(_result, "Next", "Màn tiếp", size, () => NextClicked?.Invoke());
            UIFactory.Place(_nextButton.Rect, new Vector2(0.5f, 0f), new Vector2(0, 110), size);
            var select = UIFactory.CreateButton(_result, "Select", "Chọn màn", size, () => SelectClicked?.Invoke());
            UIFactory.Place(select.Rect, new Vector2(0.5f, 0f), new Vector2(0, 24), size);
        }

        public void ShowResult(TemplateShape t, ScoreResult r, bool newRecord, bool hasNext)
        {
            HideAll();
            string[] titles = { "Chưa đạt", "Đạt!", "Tốt lắm!", "Xuất sắc!" };
            _resultTitle.text = titles[Mathf.Clamp(r.Stars, 0, 3)];
            for (int s = 0; s < 3; s++) _resultStars[s].color = s < r.Stars ? StarOn : StarOff;
            _resultScore.text = $"{r.Score:0} điểm";
            _resultDetail.text =
                $"{t.Name}\n" +
                $"Chính xác: {r.Accuracy:0}%   ·   Độ phủ: {r.Coverage:0}%\n" +
                "<color=#5BE36A>■</color> sát mẫu  <color=#FFD633>■</color> lệch ít  <color=#FF5040>■</color> lệch xa" +
                (newRecord ? "\n<color=#FFD633>Kỷ lục mới!</color>" : "");
            _nextButton.Interactable = hasNext;
            _result.gameObject.SetActive(true);
        }

        public void HideAll()
        {
            _select.gameObject.SetActive(false);
            _hud.gameObject.SetActive(false);
            _result.gameObject.SetActive(false);
            SetCountdown("");
        }
    }
}
