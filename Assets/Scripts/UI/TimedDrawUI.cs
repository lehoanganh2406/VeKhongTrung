using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Giao diện dùng chung cho các lượt vẽ tính giờ: "AI đoán hình" (chơi đơn) và "Thách đấu" (2 người):
    /// - Dải trên (trong suốt): nút Về · đề bài lớn trên viên trắng ("Vẽ: con mèo") · ĐỒNG HỒ VÒNG TRÒN (vòng đầy dần
    ///   rút ngắn; xanh lá → vàng khi còn ≤ 10 s → đỏ ở 5 giây cuối, số giây ở giữa) · Xóa (giữ 1 giây).
    /// - Cột phải: thẻ "AI đoán" (top-3) + (Thách đấu) khung nhỏ nét đối thủ realtime → màn hình chia đôi: mình lớn ·
    ///   đối thủ nhỏ.
    /// - Chữ lớn giữa màn hình (đếm ngược / "Bắt đầu!") nhiều màu viền mực.
    /// - Kết quả: hai bức vẽ đứng trên hai BỤC, người thắng bục cao + VƯƠNG MIỆN, Bi ăn mừng / buồn nhẹ, lời động viên.
    /// </summary>
    public class TimedDrawUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _top, _side, _result, _opponentBox, _resultCard, _crown;
        [SerializeField] Text _prompt, _timer, _center, _status, _resultTitle, _resultDetail, _myCaption, _oppCaption, _oppName;
        [SerializeField] UIStrokeGraphic _oppLive, _resMine, _resOpp;
        [SerializeField] Image _timerFill;
        [SerializeField] Image[] _podiums = new Image[2];
        [SerializeField] DwellButton _primary, _secondary;
        [SerializeField] MascotView _mascot;
        float _centerHideAt, _timerTotal;

        public AiGuessBar Guess { get; private set; }
        public UIStrokeGraphic OpponentLive => _oppLive;
        public RectTransform TopBar => _top;
        public RectTransform SidePanel => _side;

        public event Action BackClicked, ClearClicked, PrimaryClicked, SecondaryClicked;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "TimedDraw");
            UIFactory.Stretch(_root);
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);

            // --- Dải trên (trong suốt — vẫn là vùng che để tờ giấy vẽ nằm dưới) ---
            var top = UIFactory.CreatePanel(_root, "TopBar", new Color(1f, 1f, 1f, 0f));
            var ttg = top.GetComponent<ThemedGraphic>(); if (ttg != null) ttg.color = ThemeColor.None;
            _top = top.rectTransform;
            UIFactory.Layout(_top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, btn + 40f));
            UIHitTest.Register(_top);
            var back = KidUI.RoundButton(_top, "BackButton", "back", KidPalette.Blue, btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 0.5f), new Vector2(20, 0), Vector2.one * btn);
            var pill = UIFactory.CreateImage(_top, "PromptPill", Color.white, KidArt.Get("PillOutlined"));
            if (UIFactory.IsNew(pill)) { pill.type = Image.Type.Sliced; var tg = pill.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None; }
            UIFactory.Stretch(pill.rectTransform, new Vector2(btn + 50, 14), new Vector2(-(btn * 2 + 110), -14));
            _prompt = KidUI.Title(pill.transform, "PromptText", "", 56);
            UIFactory.Stretch(_prompt.rectTransform, new Vector2(30, 4), new Vector2(-30, -4));
            var clear = KidUI.RoundButton(_top, "ClearButton", "trash", KidPalette.TryAgain, btn, () => ClearClicked?.Invoke());
            UIFactory.Place(clear.Rect, new Vector2(1f, 0.5f), new Vector2(-20, 0), Vector2.one * btn);
            clear.HoldSeconds = 1f;   // xóa bức đang vẽ → giữ 1 giây

            // Đồng hồ vòng tròn
            var ring = UIFactory.CreateImage(_top, "TimerRing", Color.white, KidArt.Get("RingTrack"));
            if (UIFactory.IsNew(ring)) { ring.preserveAspect = true; var tg = ring.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None; }
            UIFactory.Place(ring.rectTransform, new Vector2(1f, 0.5f), new Vector2(-btn - 44, 0), Vector2.one * (btn + 16));
            var disc = UIFactory.CreateImage(ring.transform, "TimerDisc", Color.white, RenderUtil.Circle);
            UIFactory.Stretch(disc.rectTransform, new Vector2(24, 24), new Vector2(-24, -24));
            _timerFill = UIFactory.CreateImage(ring.transform, "TimerFill", KidPalette.Green, KidArt.Get("RingFill"));
            UIFactory.Stretch(_timerFill.rectTransform);
            _timerFill.type = Image.Type.Filled;
            _timerFill.fillMethod = Image.FillMethod.Radial360;
            _timerFill.fillOrigin = (int)Image.Origin360.Top;
            _timerFill.preserveAspect = true;
            var ftg = _timerFill.GetComponent<ThemedGraphic>(); if (ftg != null) ftg.color = ThemeColor.None;   // màu đổi theo thời gian
            _timer = UIFactory.CreateText(ring.transform, "TimerText", "", 52, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_timer.rectTransform, new Vector2(10, 6), new Vector2(-10, -4));
            UIFactory.MarkSection(ring, "Timer");

            // --- Cột phải: AI đoán + nét đối thủ ---
            var side = UIFactory.CreateRect(_root, "SidePanel");
            _side = side;
            UIFactory.Layout(_side, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -(btn + 50f)), new Vector2(420f, -(btn + 60f)));
            Guess = AiGuessBar.Create(_side, new Vector2(420, 250));
            UIFactory.Place(Guess.Root, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(420, 250));
            UIHitTest.Register(Guess.Root);
            var box = UIFactory.CreateCard(_side, "OpponentFrame", KidPalette.Pink);
            _opponentBox = box.rectTransform;
            UIFactory.MarkSection(box, "OpponentFrame");
            UIFactory.Place(_opponentBox, new Vector2(0.5f, 1f), new Vector2(0, -262), new Vector2(420, 420));
            UIHitTest.Register(_opponentBox);
            _oppName = UIFactory.CreateText(_opponentBox, "OpponentNameText", "", 32, UITheme.TextColor, TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Stretch(_oppName.rectTransform, new Vector2(20, 0), new Vector2(-20, -22));
            _oppLive = UIStrokeGraphic.Create(_opponentBox, "OpponentLiveDrawing", KidPalette.Pink, 5f);
            UIFactory.Stretch(_oppLive.rectTransform, new Vector2(24, 30), new Vector2(-24, -70));
            _oppLive.FixedSpace = new Rect(0, 0, 1000, 1000);

            // --- Chữ giữa màn hình ---
            _center = UIFactory.CreateText(_root, "CenterText", "", GameConfig.FontSizeHuge, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ctg = _center.GetComponent<ThemedGraphic>(); if (ctg != null) ctg.color = ThemeColor.None;
            UIFactory.Anchors(_center.rectTransform, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), new Vector2(40f, 0f), new Vector2(-470f, 0f));
            if (UIFactory.IsNew(_center))
            {
                var o = _center.gameObject.AddComponent<Outline>();
                o.effectColor = KidPalette.Ink;
                o.effectDistance = new Vector2(5, -5);
            }
            _status = KidUI.Title(_root, "StatusText", "", 40);
            UIFactory.Layout(_status.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-215f, 40f), new Vector2(-510f, 110f));

            BuildResult(btn);
            Hide();
        }

        void BuildResult(float btn)
        {
            var host = UIFactory.CreatePanel(_root, "ResultPanel", new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f));
            _result = host.rectTransform;
            var htg = host.GetComponent<ThemedGraphic>(); if (htg != null) htg.color = ThemeColor.None;
            host.raycastTarget = true;
            UIFactory.Stretch(_result);
            UIFactory.MarkSection(host, "DuelResult");
            UIHitTest.Register(_result);
            var card = UIFactory.CreateRoundedPanel(_result, "Card", UITheme.PanelColor);
            _resultCard = card.rectTransform;
            UIFactory.Fraction(_resultCard, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.96f));

            _resultTitle = UIFactory.CreateText(_resultCard, "ResultTitleText", "", 80, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            var rtg = _resultTitle.GetComponent<ThemedGraphic>(); if (rtg != null) rtg.color = ThemeColor.None;
            UIFactory.TopStretch(_resultTitle.rectTransform, -24, 110, 60f);
            if (UIFactory.IsNew(_resultTitle))
            {
                var o = _resultTitle.gameObject.AddComponent<Outline>();
                o.effectColor = KidPalette.Ink;
                o.effectDistance = new Vector2(4, -4);
            }
            _resultDetail = UIFactory.CreateText(_resultCard, "ResultDetailText", "", 30, UITheme.TextDim, TextAnchor.UpperCenter);
            UIFactory.TopStretch(_resultDetail.rectTransform, -135, 120, 80f);

            // Hai bức vẽ trên hai bục (HorizontalLayoutGroup; một bức thì tự vào giữa)
            var frames = UIFactory.CreateRect(_resultCard, "Frames");
            UIFactory.Fraction(frames, new Vector2(0.16f, 0.2f), new Vector2(0.98f, 0.74f));
            var row = UIFactory.Row(frames, 70f, TextAnchor.LowerCenter);
            for (int i = 0; i < 2; i++)
            {
                var col = UIFactory.CreateRect(frames, "Frame" + i);
                UIFactory.Element(col, 480f, -1, -1, 1);
                var podium = UIFactory.CreateImage(col, "Podium", i == 0 ? KidPalette.Blue : KidPalette.Pink, KidArt.Get("Podium"));
                if (UIFactory.IsNew(podium)) podium.type = Image.Type.Sliced;
                UIFactory.Anchors(podium.rectTransform, new Vector2(0.08f, 0f), new Vector2(0.92f, 0.16f), Vector2.zero, Vector2.zero);
                _podiums[i] = podium;
                var frame = UIFactory.CreateCard(col, "Paper", i == 0 ? KidPalette.Blue : KidPalette.Pink);
                UIFactory.Anchors(frame.rectTransform, new Vector2(0f, 0.17f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                var g = UIStrokeGraphic.Create(frame.transform, "DrawingGraphic", i == 0 ? KidPalette.Blue : KidPalette.Pink, 6f);
                UIFactory.Stretch(g.rectTransform, new Vector2(30, 34), new Vector2(-30, -74));
                var cap = UIFactory.CreateText(frame.transform, "CaptionText", "", 32, UITheme.TextColor, TextAnchor.UpperCenter, FontStyle.Bold);
                UIFactory.Stretch(cap.rectTransform, new Vector2(20, 0), new Vector2(-20, -26));
                if (i == 0) { _resMine = g; _myCaption = cap; } else { _resOpp = g; _oppCaption = cap; }
            }
            var crown = UIFactory.CreateImage(_resultCard, "Crown", Color.white, KidArt.Get("Crown"));
            _crown = crown.rectTransform;
            if (UIFactory.IsNew(crown)) { crown.preserveAspect = true; var tg = crown.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None; }
            _crown.sizeDelta = new Vector2(150, 125);

            _mascot = MascotView.Create(_resultCard, "Mascot", 300f, null);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(200f, 300f));

            var buttons = UIFactory.CreateRect(_resultCard, "Buttons");
            UIFactory.BottomStretch(buttons, 34f, btn * 1.1f, 260f);
            UIFactory.Row(buttons, 34f);
            var big = new Vector2(Mathf.Max(380f, btn * 3f), btn * 1.1f);
            _primary = KidUI.PillButton(buttons, "PrimaryButton", "next", "Chơi tiếp", UITheme.Primary, big, () => PrimaryClicked?.Invoke(), 44);
            UIFactory.Element(_primary, big.x, big.y);
            var small = new Vector2(Mathf.Max(280f, btn * 2.2f), btn);
            _secondary = KidUI.PillButton(buttons, "SecondaryButton", "home", "Menu", KidPalette.Blue, small, () => SecondaryClicked?.Invoke(), 36);
            UIFactory.Element(_secondary, small.x, small.y);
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
            _timerTotal = 0f;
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

        /// <summary>Đồng hồ vòng tròn: vòng = phần thời gian còn lại; xanh lá → vàng (≤ 10 s) → đỏ (≤ 5 s, nhịp đập).</summary>
        public void SetTimer(float seconds)
        {
            var ring = _timerFill != null ? _timerFill.transform.parent : null;
            if (seconds < 0)
            {
                _timer.text = "";
                if (ring != null) ring.gameObject.SetActive(false);
                return;
            }
            if (ring != null && !ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
            if (seconds > _timerTotal) _timerTotal = seconds;
            _timer.text = Mathf.CeilToInt(Mathf.Max(0f, seconds)).ToString();
            _timerFill.fillAmount = _timerTotal > 0f ? Mathf.Clamp01(seconds / _timerTotal) : 0f;
            Color c = seconds <= 5f ? KidPalette.TryAgain : seconds <= 10f ? KidPalette.Yellow : KidPalette.Green;
            _timerFill.color = c;
            if (ring != null)
            {
                float pulse = seconds <= 5f && !UITween.ReduceMotion ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(seconds * Mathf.PI)) : 1f;
                ring.localScale = Vector3.one * pulse;
            }
        }

        /// <summary>Chữ lớn giữa màn hình (nhiều màu); tự ẩn sau `seconds` (0 = giữ nguyên).</summary>
        public void SetCenter(string text, float seconds)
        {
            bool changed = _center.text != KidUI.Rainbow(text ?? "");
            _center.text = KidUI.Rainbow(text ?? "");
            _centerHideAt = seconds > 0 ? Time.unscaledTime + seconds : 0f;
            if (changed && !string.IsNullOrEmpty(text)) UITween.PopIn(_center.transform, 0f, UITween.Fast);
        }

        public void SetStatus(string text) => _status.text = text;

        /// <summary>
        /// Bảng kết quả: hai bức vẽ trên hai bục; winner = 0 (bé) / 1 (đối thủ) → bục cao hơn + vương miện; −1 = hòa / chơi đơn.
        /// </summary>
        public void ShowResult(string title, Color titleColor, string detail,
            IEnumerable<List<Vector2>> mine, string myCaption,
            IEnumerable<List<Vector2>> opponent, string oppCaption,
            string primaryLabel, string secondaryLabel, int winner = -1)
        {
            _result.gameObject.SetActive(true);
            _result.SetAsLastSibling();
            _resultTitle.text = title;
            _resultTitle.color = titleColor;
            _resultDetail.text = detail;
            _resMine.SetStrokes(mine ?? new List<List<Vector2>>());
            _myCaption.text = myCaption;
            bool hasOpp = opponent != null;
            var oppCol = _resOpp.transform.parent.parent;
            oppCol.gameObject.SetActive(hasOpp);
            if (hasOpp)
            {
                _resOpp.SetStrokes(opponent);
                _oppCaption.text = oppCaption;
            }
            // Bục: người thắng cao hơn
            for (int i = 0; i < 2; i++)
            {
                if (_podiums[i] == null) continue;
                float h = winner == i ? 0.2f : winner < 0 ? 0.14f : 0.1f;
                _podiums[i].rectTransform.anchorMax = new Vector2(0.92f, h);
                var paper = _podiums[i].transform.parent.Find("Paper") as RectTransform;
                if (paper != null) paper.anchorMin = new Vector2(0f, h + 0.01f);
                _podiums[i].color = winner == i ? KidPalette.Gold : i == 0 ? KidPalette.Blue : KidPalette.Pink;
            }
            _primary.SetLabel(primaryLabel);
            _secondary.SetLabel(secondaryLabel);
            bool happy = winner == 0 || (winner < 0 && !(title ?? "").StartsWith("Gần"));
            if (_mascot != null) _mascot.SetMood(happy ? MascotMood.Cheer : MascotMood.Sad);
            PlaceCrown(winner);
            SetCenter("", 0f);
            UITween.PopIn(_resultCard);
        }

        void PlaceCrown(int winner)
        {
            if (_crown == null) return;
            bool show = winner >= 0 && (winner == 0 || _resOpp.transform.parent.parent.gameObject.activeSelf);
            _crown.gameObject.SetActive(show);
            if (!show) return;
            Canvas.ForceUpdateCanvases();
            var paper = (winner == 0 ? _resMine : _resOpp).transform.parent as RectTransform;
            var corners = new Vector3[4];
            paper.GetWorldCorners(corners);
            var topCenter = (corners[1] + corners[2]) * 0.5f;
            _crown.position = topCenter;
            _crown.anchoredPosition += new Vector2(0f, 92f);
            _crown.localEulerAngles = new Vector3(0, 0, -8f);
            UITween.PopIn(_crown, 0.35f);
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
