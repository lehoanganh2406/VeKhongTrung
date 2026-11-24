using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Giao diện khi chơi "Bé tập vẽ" (ít chữ, nhiều biểu tượng, tờ giấy vẽ là PaperSheet phía sau):
    /// - Dải trên (trong suốt): nút Về · Bi Bút Chì + BONG BÓNG THOẠI đề bài (tên màn, gợi ý) · hàng nút tròn lớn:
    ///   Xem mẫu · ✓ Xong (xanh lá, to nhất) · Hoàn tác · Làm lại (giữ 1 giây) · Âm thanh.
    /// - Bảng kết quả giữa màn hình: 3 ngôi sao BAY VÀO lần lượt (nốt nhạc cao dần), Bi ăn mừng (hoặc buồn nhẹ khi chưa có
    ///   sao — "Gần được rồi! Thử lại nhé!", không bao giờ "Thua"), lời khen nhiều màu; nút "Chơi tiếp" to nổi bật,
    ///   "Chơi lại" và "Bản đồ" nhỏ hơn.
    /// </summary>
    public class PlayUI : MonoBehaviour
    {
        [SerializeField] RectTransform _hud, _result, _labelLayer, _bubble, _resultCard;
        [SerializeField] Text _title, _hint, _timer, _prompt, _praise, _detail;
        [SerializeField] DwellButton _checkBtn, _soundBtn, _nextBtn, _demoBtn;
        [SerializeField] MascotView _mascot, _resultMascot;
        [SerializeField] Image[] _stars = new Image[3];
        float _resultTime = -1f;
        int _starCount, _notesPlayed;
        float _resultStart;

        public event Action BackClicked, DemoClicked, CheckClicked, UndoClicked, RetryClicked, NextClicked, LevelsClicked;

        public RectTransform Hud => _hud;

        public void Build(Transform parent)
        {
            _labelLayer = UIFactory.CreateRect(parent, "GuideLabels");
            UIFactory.Stretch(_labelLayer);
            BuildHud(parent);
            BuildResult(parent);
            HideAll();
            GameSettings.Changed -= RefreshSound;
            GameSettings.Changed += RefreshSound;
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        void BuildHud(Transform parent)
        {
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);
            float h = btn + 70f;
            // Dải trên trong suốt (vẫn là vùng che → tờ giấy vẽ nằm dưới dải này)
            var bg = UIFactory.CreatePanel(parent, "PlayHUD", new Color(1f, 1f, 1f, 0f));
            _hud = bg.rectTransform;
            var btg = bg.GetComponent<ThemedGraphic>(); if (btg != null) btg.color = ThemeColor.None;
            UIFactory.Layout(_hud, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, h));
            UIHitTest.Register(_hud);

            var back = KidUI.RoundButton(_hud, "BackButton", "back", KidPalette.Blue, btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -16), Vector2.one * btn);

            // Bi + bong bóng đề bài
            _mascot = MascotView.Create(_hud, "Mascot", h - 10f, null);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 1f), new Vector2(btn + 34f, -6f), new Vector2((h - 10f) * 2f / 3f, h - 10f));
            var bubble = UIFactory.CreateImage(_hud, "PromptBubble", Color.white, KidArt.Get("Bubble"));
            _bubble = bubble.rectTransform;
            if (UIFactory.IsNew(bubble))
            {
                bubble.type = Image.Type.Sliced;
                var tg = bubble.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
            }
            float left = btn + 34f + (h - 10f) * 2f / 3f + 6f;
            UIFactory.Layout(_bubble, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(left, -10f), new Vector2(-left, h - 22f));
            var tail = UIFactory.CreateImage(_bubble, "Tail", Color.white, KidArt.Get("BubbleTail"));
            if (UIFactory.IsNew(tail))
            {
                var tg = tail.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                tail.rectTransform.localEulerAngles = new Vector3(0, 0, -70f);
            }
            UIFactory.Place(tail.rectTransform, new Vector2(0f, 0.5f), new Vector2(-12f, -10f), new Vector2(48, 48));
            _title = UIFactory.CreateText(_bubble, "LevelTitleText", "", 46, UITheme.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            UIFactory.Anchors(_title.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(30, 0), new Vector2(-24, -10));
            _hint = UIFactory.CreateText(_bubble, "HintText", "", 30, UITheme.TextDim, TextAnchor.UpperLeft);
            UIFactory.Anchors(_hint.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(30, 12), new Vector2(-24, -2));
            // Đề bài lớn cho màn tự viết ("Bé hãy viết chữ A") — cùng bong bóng
            _prompt = UIFactory.CreateText(_bubble, "PromptText", "", 44, KidPalette.Orange, TextAnchor.MiddleRight, FontStyle.Bold);
            UIFactory.Anchors(_prompt.rectTransform, new Vector2(0.45f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-24, 0));
            _timer = UIFactory.CreateText(_hud, "TimerText", "", 52, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_timer.rectTransform, new Vector2(0.66f, 1f), new Vector2(0f, -16f), new Vector2(160, btn));
            UIFactory.MarkSection(_timer, "PlayTimer");

            float x = -20f;
            _soundBtn = AddRight("SoundButton", "sound_on", KidPalette.Purple, ref x, btn, ToggleSound);
            var retry = AddRight("RetryButton", "retry", KidPalette.Orange, ref x, btn, () => RetryClicked?.Invoke());
            retry.HoldSeconds = 1f;   // xóa bức đang vẽ → phải giữ 1 giây
            AddRight("UndoButton", "undo", KidPalette.Blue, ref x, btn, () => UndoClicked?.Invoke());
            _checkBtn = AddRight("CheckButton", "check", KidPalette.Green, ref x, btn * 1.18f, () => CheckClicked?.Invoke());
            _demoBtn = AddRight("DemoButton", "eye", KidPalette.Pink, ref x, btn, () => DemoClicked?.Invoke());
            RefreshSound();
        }

        DwellButton AddRight(string name, string icon, Color color, ref float x, float size, Action onClick)
        {
            var b = KidUI.RoundButton(_hud, name, icon, color, size, onClick);
            // Hàng nút bên phải luôn xếp lại lúc chạy (thêm/bớt nút không bị chồng lên vị trí cũ trong prefab)
            UIFactory.PlaceNow(b.Rect, new Vector2(1f, 1f), new Vector2(x, -16f), Vector2.one * size);
            x -= size + 14f;
            return b;
        }

        void BuildResult(Transform parent)
        {
            // Lớp phủ mờ + thẻ trắng giữa màn hình
            var host = UIFactory.CreatePanel(parent, "ResultPanel", new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f));
            _result = host.rectTransform;
            var htg = host.GetComponent<ThemedGraphic>(); if (htg != null) htg.color = ThemeColor.None;
            UIFactory.Stretch(_result);
            UIFactory.MarkSection(host, "PlayResult");
            UIHitTest.Register(_result);
            host.raycastTarget = true;

            var card = UIFactory.CreateRoundedPanel(_result, "Card", UITheme.PanelColor);
            _resultCard = card.rectTransform;
            // Kích thước cố định giữa màn hình (màn cao như iPad không bị thẻ rỗng ở giữa)
            UIFactory.Place(_resultCard, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 800f));
            _stars = KidUI.StarRow(_resultCard, "Star", 170f, 20f);
            for (int i = 0; i < 3; i++)
                UIFactory.Layout(_stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * 190f, i == 1 ? -125f : -145f), new Vector2(170, 170));
            _praise = UIFactory.CreateText(_resultCard, "PraiseText", "", 84, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Layout(_praise.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(110f, -245f), new Vector2(-300f, 120f));
            var ptg = _praise.GetComponent<ThemedGraphic>(); if (ptg != null) ptg.color = ThemeColor.None;
            if (UIFactory.IsNew(_praise))
            {
                var o = _praise.gameObject.AddComponent<Outline>();
                o.effectColor = KidPalette.Ink;
                o.effectDistance = new Vector2(4, -4);
            }
            _detail = UIFactory.CreateText(_resultCard, "DetailText", "", 34, UITheme.TextDim, TextAnchor.UpperCenter);
            UIFactory.Layout(_detail.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(110f, -370f), new Vector2(-300f, 90f));

            _resultMascot = MascotView.Create(_resultCard, "Mascot", 300f, null);
            UIFactory.Place(_resultMascot.Rect, new Vector2(0f, 0f), new Vector2(36f, 40f), new Vector2(200f, 300f));

            float btn = Mathf.Max(124f, UIMetrics.MinTouch);
            var buttons = UIFactory.CreateRect(_resultCard, "Buttons");
            UIFactory.Layout(buttons, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(110f, 40f), new Vector2(-300f, btn * 1.15f));
            UIFactory.Row(buttons, 24f);
            var small = new Vector2(Mathf.Max(250f, btn * 1.9f), btn);
            var retry = KidUI.PillButton(buttons, "RetryButton", "retry", "Chơi lại", KidPalette.Blue, small, () => RetryClicked?.Invoke(), 36);
            UIFactory.Element(retry, small.x, small.y);
            var levels = KidUI.PillButton(buttons, "LevelsButton", "map", "Bản đồ", KidPalette.Purple, small, () => LevelsClicked?.Invoke(), 36);
            UIFactory.Element(levels, small.x, small.y);
            var big = new Vector2(Mathf.Max(340f, btn * 2.6f), btn * 1.15f);
            _nextBtn = KidUI.PillButton(buttons, "NextButton", "next", "Chơi tiếp", UITheme.Primary, big, () => NextClicked?.Invoke(), 46);
            UIFactory.Element(_nextBtn, big.x, big.y);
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

        /// <summary>HUD màn chơi: Về · Bi + đề bài · Xem mẫu · ✓ Xong · Hoàn tác · Làm lại · Âm thanh.</summary>
        public void ShowHud(string title)
        {
            HideAll();
            _title.text = title;
            _checkBtn.gameObject.SetActive(true);
            _hud.gameObject.SetActive(true);
            _labelLayer.gameObject.SetActive(true);
            if (_mascot != null) _mascot.SetMood(MascotMood.Happy);
            UITween.PopIn(_bubble);
        }

        public void SetHint(string hint) => _hint.text = hint ?? "";
        public void SetPrompt(string text) => _prompt.text = text ?? "";
        public void SetDemoEnabled(bool v) => _demoBtn.Interactable = v;

        public void SetTimer(float seconds)
        {
            _timer.gameObject.SetActive(seconds >= 0f);
            if (seconds >= 0f) _timer.text = Mathf.CeilToInt(seconds) + "s";
        }

        /// <summary>Bảng kết quả. stars = 0 → Bi buồn nhẹ + "Gần được rồi! Thử lại nhé!" (không bao giờ nói "Thua").</summary>
        public void ShowResult(int stars, string praise, string detail, bool hasNext)
        {
            _result.gameObject.SetActive(true);
            _result.SetAsLastSibling();
            _prompt.text = "";
            if (stars <= 0) praise = "Gần được rồi! Thử lại nhé!";
            _praise.text = KidUI.Rainbow(praise ?? "");
            _detail.text = detail;
            _nextBtn.Interactable = hasNext;
            _starCount = stars;
            _resultTime = 0f;
            _resultStart = Time.realtimeSinceStartup;
            _notesPlayed = 0;
            KidUI.SetStars(_stars, 0);
            foreach (var s in _stars) s.rectTransform.localScale = Vector3.zero;
            if (_mascot != null) _mascot.SetMood(stars > 0 ? MascotMood.Cheer : MascotMood.Sad);
            if (_resultMascot != null) _resultMascot.SetMood(stars > 0 ? MascotMood.Cheer : MascotMood.Sad);
            UITween.PopIn(_resultCard, 0f, UITween.Appear);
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

        /// <summary>
        /// Sao bay vào: sao i bắt đầu sau 0.35 + 0.4·i s, từ phía trên (lệch 260, to ×2.2) rơi về chỗ trong 0.45 s với
        /// easeOutBounce và hiện màu vàng; mỗi sao một nốt cao dần. Sao chưa đạt hiện xám (nảy nhẹ). Giảm chuyển động → hiện ngay.
        /// </summary>
        void Update()
        {
            if (_resultTime < 0f) return;
            _resultTime = Time.realtimeSinceStartup - _resultStart;
            bool reduce = UITween.ReduceMotion;
            for (int i = 0; i < 3; i++)
            {
                float t = reduce ? 1f : (_resultTime - 0.35f - i * 0.4f) / 0.45f;
                var rt = _stars[i].rectTransform;
                if (t < 0f) { rt.localScale = Vector3.zero; continue; }
                t = Mathf.Clamp01(t);
                bool earned = i < _starCount;
                if (earned && _stars[i].sprite != KidArt.Get("StarGold"))
                {
                    _stars[i].sprite = KidArt.Get("StarGold");
                    if (_notesPlayed <= i) { SoundFX.Instance?.StarNote(i); _notesPlayed = i + 1; }
                }
                float e = earned ? Ease.OutBounce(t) : Ease.OutBack(t);
                float scale = earned ? Mathf.Lerp(2.2f, 1f, e) : Mathf.Lerp(0f, 0.9f, e);
                rt.localScale = Vector3.one * scale;
                rt.localEulerAngles = new Vector3(0, 0, earned ? (1f - e) * 40f : 0f);
                var home = new Vector2((i - 1) * 190f, i == 1 ? -125f : -145f);
                rt.anchoredPosition = home + new Vector2(0f, earned ? (1f - e) * 260f : 0f);
            }
            if (_resultTime > 2.5f) _resultTime = -1f;
        }
    }
}
