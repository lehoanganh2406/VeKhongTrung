using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Giao diện khi chơi (ít chữ, nhiều biểu tượng):
    /// - Thanh trên: Quay lại · tên màn + gợi ý nét · (đồng hồ) · Xem mẫu · Xong (màn tự viết) · Làm lại · Âm thanh.
    /// - Chữ đề bài lớn cho màn tự viết ("Bé hãy viết chữ A").
    /// - Bảng kết quả ở dưới: 3 sao nảy lần lượt, câu khen, các nút Làm lại / Danh sách màn / Màn tiếp.
    /// </summary>
    public class PlayUI : MonoBehaviour
    {
        static readonly Color StarOn = new Color(1f, 0.82f, 0.2f);
        static readonly Color StarOff = new Color(1f, 1f, 1f, 0.18f);

        [SerializeField] RectTransform _hud, _result, _labelLayer;
        [SerializeField] Text _title, _hint, _timer, _prompt, _praise, _detail;
        [SerializeField] DwellButton _checkBtn, _soundBtn, _nextBtn, _demoBtn;
        readonly Image[] _stars = new Image[3];
        float _resultTime = -1f;
        int _starCount;

        public event Action BackClicked, DemoClicked, CheckClicked, UndoClicked, RetryClicked, NextClicked, LevelsClicked;

        public RectTransform Hud => _hud;

        public void Build(Transform parent)
        {
            _labelLayer = UIFactory.CreateRect(parent, "GuideLabels");
            UIFactory.Stretch(_labelLayer);
            BuildHud(parent);
            BuildPrompt(parent);
            BuildResult(parent);
            HideAll();
            GameSettings.Changed -= RefreshSound;
            GameSettings.Changed += RefreshSound;
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        void BuildHud(Transform parent)
        {
            float btn = Mathf.Max(100f, UIMetrics.MinTouch);
            float h = btn + 20f;
            var bg = UIFactory.CreatePanel(parent, "PlayHUD", new Color(0.12f, 0.16f, 0.28f, 0.9f));
            _hud = bg.rectTransform;
            UIFactory.Layout(_hud, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, h));
            UIHitTest.Register(_hud);

            var back = UIFactory.CreateIconButton(_hud, "BackButton", "back", "", Vector2.one * btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 0.5f), new Vector2(10, 0), back.Rect.sizeDelta);

            _title = UIFactory.CreateText(_hud, "LevelTitleText", "", 40, Color.white, TextAnchor.LowerLeft, FontStyle.Bold);
            UIFactory.Anchors(_title.rectTransform, new Vector2(0f, 0.45f), new Vector2(0.55f, 1f), new Vector2(btn + 30, 0), new Vector2(0, -6));
            _hint = UIFactory.CreateText(_hud, "HintText", "", 30, UITheme.Accent, TextAnchor.UpperLeft);
            UIFactory.Anchors(_hint.rectTransform, Vector2.zero, new Vector2(0.55f, 0.45f), new Vector2(btn + 30, 4), Vector2.zero);
            if (UIFactory.IsNew(_hint)) _hint.horizontalOverflow = HorizontalWrapMode.Overflow;

            _timer = UIFactory.CreateText(_hud, "TimerText", "", 48, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_timer.rectTransform, new Vector2(0.62f, 0.5f), Vector2.zero, new Vector2(200, h));
            UIFactory.MarkSection(_timer, "PlayTimer");

            float x = -10f;
            _soundBtn = AddRight("SoundButton", "sound_on", ref x, btn, ToggleSound);
            AddRight("RetryButton", "retry", ref x, btn, () => RetryClicked?.Invoke());
            AddRight("UndoButton", "undo", ref x, btn, () => UndoClicked?.Invoke());
            _checkBtn = AddRight("CheckButton", "check", ref x, btn, () => CheckClicked?.Invoke());
            if (UIFactory.IsNew(_checkBtn)) _checkBtn.NormalColor = UITheme.Bright[3];
            _demoBtn = AddRight("DemoButton", "eye", ref x, btn, () => DemoClicked?.Invoke());
            if (UIFactory.IsNew(_demoBtn)) _demoBtn.NormalColor = UITheme.Bright[5];
            RefreshSound();
        }

        DwellButton AddRight(string name, string icon, ref float x, float size, Action onClick)
        {
            var b = UIFactory.CreateIconButton(_hud, name, icon, "", Vector2.one * size, onClick);
            // Hàng nút bên phải luôn xếp lại lúc chạy (thêm/bớt nút không bị chồng lên vị trí cũ trong prefab)
            UIFactory.PlaceNow(b.Rect, new Vector2(1f, 0.5f), new Vector2(x, 0), Vector2.one * size);
            x -= size + 12f;
            return b;
        }

        void BuildPrompt(Transform parent)
        {
            _prompt = UIFactory.CreateText(parent, "PromptText", "", 64, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Layout(_prompt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -_hud.sizeDelta.y - 10f), new Vector2(0f, 90f));
            UIFactory.AddShadow(_prompt);
        }

        void BuildResult(Transform parent)
        {
            var bg = UIFactory.CreateRoundedPanel(parent, "ResultPanel", new Color(0.15f, 0.19f, 0.32f, 0.96f));
            _result = bg.rectTransform;
            UIFactory.MarkSection(bg, "PlayResult");
            float btn = Mathf.Max(120f, UIMetrics.MinTouch);
            // Bám mép DƯỚI, rộng 84% màn hình
            UIFactory.Layout(_result, new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(0f, btn + 230f));
            UIHitTest.Register(_result);

            for (int i = 0; i < 3; i++)
            {
                _stars[i] = UIFactory.CreateImage(_result, "Star" + i, StarOff, RenderUtil.Star);
                UIFactory.Layout(_stars[i].rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(105 + i * 140f, -85f), new Vector2(130, 130));
            }
            _praise = UIFactory.CreateText(_result, "PraiseText", "", 64, UITheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Layout(_praise.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(240f, -10f), new Vector2(-520f, 90f));
            UIFactory.AddShadow(_praise);
            _detail = UIFactory.CreateText(_result, "DetailText", "", 30, Color.white, TextAnchor.UpperLeft);
            UIFactory.Layout(_detail.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(240f, -100f), new Vector2(-520f, 100f));

            var size = new Vector2(Mathf.Max(260f, btn * 2f), btn);
            var buttons = UIFactory.CreateRect(_result, "Buttons");
            UIFactory.BottomStretch(buttons, 20f, btn, 20f);
            UIFactory.Row(buttons, 30f);
            var retry = UIFactory.CreateIconButton(buttons, "RetryButton", "retry", "Làm lại", size, () => RetryClicked?.Invoke());
            UIFactory.Element(retry, size.x, size.y);
            var levels = UIFactory.CreateIconButton(buttons, "LevelsButton", "back", "Chọn màn", size, () => LevelsClicked?.Invoke());
            UIFactory.Element(levels, size.x, size.y);
            _nextBtn = UIFactory.CreateIconButton(buttons, "NextButton", "next", "Màn tiếp", size, () => NextClicked?.Invoke());
            if (UIFactory.IsNew(_nextBtn)) _nextBtn.NormalColor = UITheme.Bright[3];
            UIFactory.Element(_nextBtn, size.x, size.y);
        }

        void ToggleSound()
        {
            GameSettings.Current.soundOn = !GameSettings.Current.soundOn;
            GameSettings.Current.Save();
        }

        void RefreshSound()
        {
            if (_soundBtn != null) UIFactory.SetIcon(_soundBtn, GameSettings.Current.soundOn ? "sound_on" : "sound_off");
        }

        // ------------------------------------------------------------------ API

        /// <summary>HUD màn chơi: Quay lại · tên màn + gợi ý · Xem mẫu · ✓ Xong · Hoàn tác · Làm lại · Âm thanh.</summary>
        public void ShowHud(string title)
        {
            HideAll();
            _title.text = title;
            _checkBtn.gameObject.SetActive(true);
            _hud.gameObject.SetActive(true);
            _labelLayer.gameObject.SetActive(true);
        }

        public void SetHint(string hint) => _hint.text = hint ?? "";
        public void SetPrompt(string text) => _prompt.text = text ?? "";
        public void SetDemoEnabled(bool v) => _demoBtn.Interactable = v;

        public void SetTimer(float seconds)
        {
            _timer.gameObject.SetActive(seconds >= 0f);
            if (seconds >= 0f) _timer.text = Mathf.CeilToInt(seconds) + "s";
        }

        public void ShowResult(int stars, string praise, string detail, bool hasNext)
        {
            _result.gameObject.SetActive(true);
            _prompt.text = "";
            _praise.text = praise;
            _detail.text = detail;
            _nextBtn.Interactable = hasNext;
            _starCount = stars;
            _resultTime = 0f;
            for (int i = 0; i < 3; i++)
            {
                _stars[i].color = StarOff;
                _stars[i].rectTransform.localScale = Vector3.one;
            }
        }

        public void HideResult()
        {
            _result.gameObject.SetActive(false);
            _resultTime = -1f;
        }

        public void HideAll()
        {
            _hud.gameObject.SetActive(false);
            _labelLayer.gameObject.SetActive(false);
            _prompt.text = "";
            HideResult();
        }

        /// <summary>Hiệu ứng sao: lần lượt mỗi 0.35s một sao "nảy" (scale 0 → 1.3 → 1) và sáng lên.</summary>
        void Update()
        {
            if (_resultTime < 0f) return;
            _resultTime += Time.deltaTime;
            for (int i = 0; i < 3; i++)
            {
                if (i >= _starCount) continue;
                float t = (_resultTime - 0.2f - i * 0.35f) / 0.35f;
                if (t < 0f) continue;
                _stars[i].color = StarOn;
                float s = t >= 1f ? 1f : Mathf.Sin(t * Mathf.PI * 0.5f) * 1.3f - (t > 0.6f ? (t - 0.6f) * 0.75f : 0f);
                _stars[i].rectTransform.localScale = Vector3.one * Mathf.Max(0.01f, s);
            }
        }
    }
}
