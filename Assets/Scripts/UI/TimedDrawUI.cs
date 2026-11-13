using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Giao diện dùng chung cho các lượt vẽ tính giờ: "AI đoán hình" (chơi đơn) và "Thách đấu" (2 người):
    /// - Thanh trên: Quay lại · đề bài lớn ("Vẽ: con mèo") · đồng hồ · Xóa · Âm thanh.
    /// - Cột phải: bảng "AI đoán" (top-3) + (Thách đấu) khung nhỏ hiện nét đối thủ realtime.
    /// - Chữ lớn giữa màn hình (đếm ngược / trạng thái), bảng kết quả với hai bức vẽ cạnh nhau.
    /// </summary>
    public class TimedDrawUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _top, _side, _result, _opponentBox;
        [SerializeField] Text _prompt, _timer, _center, _status, _resultTitle, _resultDetail, _myCaption, _oppCaption, _oppName;
        [SerializeField] UIStrokeGraphic _oppLive, _resMine, _resOpp;
        [SerializeField] DwellButton _primary, _secondary;
        float _centerHideAt;

        public AiGuessBar Guess { get; private set; }
        public UIStrokeGraphic OpponentLive => _oppLive;
        public RectTransform TopBar => _top;
        public RectTransform SidePanel => _side;

        public event Action BackClicked, ClearClicked, PrimaryClicked, SecondaryClicked;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "TimedDraw");
            UIFactory.Stretch(_root);
            float btn = Mathf.Max(100f, UIMetrics.MinTouch);

            // --- Thanh trên ---
            var top = UIFactory.CreatePanel(_root, "TopBar", new Color(0.12f, 0.16f, 0.28f, 0.9f));
            _top = top.rectTransform;
            UIFactory.Layout(_top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, btn + 20f));
            UIHitTest.Register(_top);
            var back = UIFactory.CreateIconButton(_top, "BackButton", "back", "", Vector2.one * btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 0.5f), new Vector2(10, 0), back.Rect.sizeDelta);
            _prompt = UIFactory.CreateText(_top, "PromptText", "", 52, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_prompt.rectTransform, new Vector2(btn + 30, 0), new Vector2(-(btn * 2 + 260), 0));
            UIFactory.AddShadow(_prompt);
            var clear = UIFactory.CreateIconButton(_top, "ClearButton", "trash", "", Vector2.one * btn, () => ClearClicked?.Invoke());
            UIFactory.Place(clear.Rect, new Vector2(1f, 0.5f), new Vector2(-10, 0), clear.Rect.sizeDelta);
            _timer = UIFactory.CreateText(_top, "TimerText", "", 64, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(_timer.rectTransform, new Vector2(1f, 0.5f), new Vector2(-btn - 30, 0), new Vector2(220, btn));
            UIFactory.MarkSection(_timer, "Timer");
            var timerTheme = _timer.GetComponent<ThemedGraphic>();
            if (timerTheme != null && UIFactory.IsNew(_timer)) timerTheme.color = ThemeColor.None;   // màu đổi theo thời gian

            // --- Cột phải: AI đoán + nét đối thủ ---
            var side = UIFactory.CreateRect(_root, "SidePanel");
            _side = side;
            UIFactory.Layout(_side, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-10f, -(btn + 30f)), new Vector2(400f, -(btn + 40f)));
            Guess = AiGuessBar.Create(_side, new Vector2(400, 230));
            UIFactory.Place(Guess.Root, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(400, 230));
            UIHitTest.Register(Guess.Root);

            var box = UIFactory.CreateRoundedPanel(_side, "OpponentFrame", new Color(1f, 1f, 1f, 0.92f));
            _opponentBox = box.rectTransform;
            UIFactory.MarkSection(box, "OpponentFrame");
            UIFactory.Place(_opponentBox, new Vector2(0.5f, 1f), new Vector2(0, -245), new Vector2(400, 400));
            UIHitTest.Register(_opponentBox);
            _oppName = UIFactory.CreateText(_opponentBox, "OpponentNameText", "", 28, new Color(0.15f, 0.2f, 0.35f), TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Stretch(_oppName.rectTransform, Vector2.zero, new Vector2(0, -8));
            _oppLive = UIStrokeGraphic.Create(_opponentBox, "OpponentLiveDrawing", new Color(0.2f, 0.25f, 0.45f), 5f);
            UIFactory.Stretch(_oppLive.rectTransform, Vector2.zero, new Vector2(0, -44));
            _oppLive.FixedSpace = new Rect(0, 0, 1000, 1000);

            // --- Chữ giữa màn hình ---
            _center = UIFactory.CreateText(_root, "CenterText", "", GameConfig.FontSizeHuge, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            // Vùng giữa (trừ cột phải 400 + lề) — co giãn theo màn hình
            UIFactory.Anchors(_center.rectTransform, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), new Vector2(40f, 0f), new Vector2(-450f, 0f));
            UIFactory.AddShadow(_center);
            _status = UIFactory.CreateText(_root, "StatusText", "", 40, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Layout(_status.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-205f, 40f), new Vector2(-490f, 120f));
            UIFactory.AddShadow(_status);

            BuildResult(btn);
            Hide();
        }

        void BuildResult(float btn)
        {
            var bg = UIFactory.CreateRoundedPanel(_root, "ResultPanel", new Color(0.13f, 0.17f, 0.3f, 0.97f));
            _result = bg.rectTransform;
            UIFactory.MarkSection(bg, "DuelResult");
            UIFactory.Fraction(_result, new Vector2(0.08f, 0.05f), new Vector2(0.92f, 0.95f));
            UIHitTest.Register(_result);
            _resultTitle = UIFactory.CreateText(_result, "ResultTitleText", "", 80, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStretch(_resultTitle.rectTransform, -20, 110, 40f);
            UIFactory.AddShadow(_resultTitle);
            _resultDetail = UIFactory.CreateText(_result, "ResultDetailText", "", 32, Color.white, TextAnchor.UpperCenter);
            UIFactory.TopStretch(_resultDetail.rectTransform, -135, 130, 60f);

            // Hai bức vẽ cạnh nhau (HorizontalLayoutGroup, căn giữa; chỉ một bức thì tự vào giữa)
            var frames = UIFactory.CreateRect(_result, "Frames");
            UIFactory.Fraction(frames, new Vector2(0.03f, 0.2f), new Vector2(0.97f, 0.73f));
            UIFactory.Row(frames, 60f);
            for (int i = 0; i < 2; i++)
            {
                var frame = UIFactory.CreateRoundedPanel(frames, "Frame" + i, new Color(1f, 1f, 1f, 0.95f));
                UIFactory.Element(frame, 560f, 330f);
                var g = UIStrokeGraphic.Create(frame.transform, "DrawingGraphic", i == 0 ? new Color(0.15f, 0.35f, 0.85f) : new Color(0.85f, 0.25f, 0.3f), 6f);
                UIFactory.Stretch(g.rectTransform, Vector2.zero, new Vector2(0, -46));
                var cap = UIFactory.CreateText(frame.transform, "CaptionText", "", 28, new Color(0.15f, 0.2f, 0.35f), TextAnchor.UpperCenter, FontStyle.Bold);
                UIFactory.Stretch(cap.rectTransform, Vector2.zero, new Vector2(0, -8));
                if (i == 0) { _resMine = g; _myCaption = cap; } else { _resOpp = g; _oppCaption = cap; }
            }

            var size = new Vector2(Mathf.Max(380f, btn * 3f), btn);
            var buttons = UIFactory.CreateRect(_result, "Buttons");
            UIFactory.BottomStretch(buttons, 30f, btn, 40f);
            UIFactory.Row(buttons, 40f);
            _primary = UIFactory.CreateButton(buttons, "PrimaryButton", "Chơi tiếp", size, () => PrimaryClicked?.Invoke(), 40);
            if (UIFactory.IsNew(_primary)) _primary.NormalColor = UITheme.Bright[3];
            UIFactory.Element(_primary, size.x, size.y);
            _secondary = UIFactory.CreateButton(buttons, "SecondaryButton", "Menu", size, () => SecondaryClicked?.Invoke(), 40);
            UIFactory.Element(_secondary, size.x, size.y);
        }

        // ------------------------------------------------------------------ API

        public void Show(string prompt, bool withOpponent, string opponentName = "")
        {
            _root.gameObject.SetActive(true);
            _result.gameObject.SetActive(false);
            _prompt.text = prompt;
            _opponentBox.gameObject.SetActive(withOpponent);
            _oppName.text = opponentName;
            _oppLive.Clear();
            Guess.Clear();
            Guess.gameObject.SetActive(true);
            SetCenter("", 0f);
            SetStatus("");
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public void SetPrompt(string text) => _prompt.text = text;
        public void SetOpponentName(string n) => _oppName.text = n;

        public void SetTimer(float seconds)
        {
            _timer.text = seconds < 0 ? "" : Mathf.CeilToInt(Mathf.Max(0f, seconds)).ToString();
            _timer.color = seconds <= 5f && seconds >= 0 ? new Color(1f, 0.4f, 0.35f) : Color.white;
        }

        /// <summary>Chữ lớn giữa màn hình; tự ẩn sau `seconds` (0 = giữ nguyên).</summary>
        public void SetCenter(string text, float seconds)
        {
            _center.text = text;
            _centerHideAt = seconds > 0 ? Time.unscaledTime + seconds : 0f;
        }

        public void SetStatus(string text) => _status.text = text;

        public void ShowResult(string title, Color titleColor, string detail,
            IEnumerable<List<Vector2>> mine, string myCaption,
            IEnumerable<List<Vector2>> opponent, string oppCaption,
            string primaryLabel, string secondaryLabel)
        {
            _result.gameObject.SetActive(true);
            _result.SetAsLastSibling();
            _resultTitle.text = title;
            _resultTitle.color = titleColor;
            _resultDetail.text = detail;
            _resMine.SetStrokes(mine ?? new List<List<Vector2>>());
            _myCaption.text = myCaption;
            bool hasOpp = opponent != null;
            _resOpp.transform.parent.gameObject.SetActive(hasOpp);

            if (hasOpp)
            {
                _resOpp.SetStrokes(opponent);
                _oppCaption.text = oppCaption;
            }
            _primary.SetLabel(primaryLabel);
            _secondary.SetLabel(secondaryLabel);
            SetCenter("", 0f);
        }

        public void HideResult() => _result.gameObject.SetActive(false);

        void Update()
        {
            if (_centerHideAt > 0f && Time.unscaledTime >= _centerHideAt)
            {
                _center.text = "";
                _centerHideAt = 0f;
            }
        }
    }
}
