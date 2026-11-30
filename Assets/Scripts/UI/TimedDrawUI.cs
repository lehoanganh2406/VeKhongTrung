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
    /// - (Thách đấu) hai nút công cụ cạnh đồng hồ: BÚT (bấm để vẽ) và TẨY (bấm để xóa, mở bảng 4 cỡ tẩy ngay bên dưới) —
    ///   nút đang dùng sáng xanh lá + nhô lên; thẻ "Hình mẫu" nhỏ ở góc dưới trái (bức vẽ mẫu của đề để bé vẽ lại).
    /// - Chữ lớn giữa màn hình (đếm ngược / "Bắt đầu!") nhiều màu viền mực.
    /// - Kết quả: hai bức vẽ đứng trên hai BỤC, người thắng bục cao + VƯƠNG MIỆN, Bi ăn mừng / buồn nhẹ, lời động viên.
    /// </summary>
    public class TimedDrawUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _top, _side, _result, _opponentBox, _resultCard, _crown, _sample;
        [SerializeField] UIStrokeGraphic _sampleDrawing;
        [SerializeField] RawImage _samplePhoto;
        [SerializeField] DwellButton _eraserBtn, _penBtn;
        [SerializeField] RectTransform _eraserSizePanel;
        [SerializeField] List<DwellButton> _eraserSizes = new List<DwellButton>();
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
        /// <summary>Thẻ "Hình mẫu" góc dưới trái (vùng che PlayArea).</summary>
        public RectTransform SampleCard => _sample;
        public DwellButton EraserButton => _eraserBtn;
        public DwellButton PenButton => _penBtn;
        public RectTransform EraserSizePanel => _eraserSizePanel;

        public event Action BackClicked, ClearClicked, PrimaryClicked, SecondaryClicked, EraserClicked, PenClicked;
        /// <summary>Chọn cỡ tẩy (chỉ số GameConfig.EraserRadii).</summary>
        public event Action<int> EraserSizeSelected;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "TimedDraw");
            UIFactory.Stretch(_root);
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);

            // --- Dải trên (trong suốt — vẫn là vùng che để tờ giấy vẽ nằm dưới) ---
            var top = UIFactory.CreatePanel(_root, "TopBar", new Color(1f, 1f, 1f, 0f));
            UIFactory.Untheme(top);
            _top = top.rectTransform;
            UIFactory.Layout(_top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, btn + 40f));
            UIHitTest.Register(_top);
            var back = KidUI.RoundButton(_top, "BackButton", "back", KidPalette.Blue, btn, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 0.5f), new Vector2(20, 0), Vector2.one * btn);
            var pill = UIFactory.CreateImage(_top, "PromptPill", Color.white, KidArt.Get("PillOutlined"));
            if (UIFactory.IsNew(pill)) { pill.type = Image.Type.Sliced; UIFactory.Untheme(pill); }
            UIFactory.Stretch(pill.rectTransform, new Vector2(btn + 50, 14), new Vector2(-(btn * 4 + 150), -14));
            _prompt = KidUI.Title(pill.transform, "PromptText", "", 56);
            UIFactory.Stretch(_prompt.rectTransform, new Vector2(30, 4), new Vector2(-30, -4));
            var clear = KidUI.RoundButton(_top, "ClearButton", "trash", KidPalette.TryAgain, btn, () => ClearClicked?.Invoke());
            UIFactory.Place(clear.Rect, new Vector2(1f, 0.5f), new Vector2(-20, 0), Vector2.one * btn);
            clear.HoldSeconds = 1f;   // xóa bức đang vẽ → giữ 1 giây
            // Công cụ (Thách đấu): [Bút][Tẩy] bên trái đồng hồ; nút đang dùng = xanh lá nhô lên
            _penBtn = KidUI.RoundButton(_top, "PenButton", "pencil", KidPalette.Blue, btn, () => PenClicked?.Invoke());
            UIFactory.Place(_penBtn.Rect, new Vector2(1f, 0.5f), new Vector2(-(btn * 3 + 100), 0), Vector2.one * btn);
            _eraserBtn = KidUI.RoundButton(_top, "EraserButton", "eraser", KidPalette.Orange, btn, () => EraserClicked?.Invoke());
            UIFactory.Place(_eraserBtn.Rect, new Vector2(1f, 0.5f), new Vector2(-(btn * 2 + 84), 0), Vector2.one * btn);

            // Đồng hồ vòng tròn
            var ring = UIFactory.CreateImage(_top, "TimerRing", Color.white, KidArt.Get("RingTrack"));
            if (UIFactory.IsNew(ring)) { ring.preserveAspect = true; UIFactory.Untheme(ring); }
            UIFactory.Place(ring.rectTransform, new Vector2(1f, 0.5f), new Vector2(-btn - 44, 0), Vector2.one * (btn + 16));
            var disc = UIFactory.CreateImage(ring.transform, "TimerDisc", Color.white, RenderUtil.Circle);
            UIFactory.Stretch(disc.rectTransform, new Vector2(24, 24), new Vector2(-24, -24));
            _timerFill = UIFactory.CreateImage(ring.transform, "TimerFill", KidPalette.Green, KidArt.Get("RingFill"));
            UIFactory.Stretch(_timerFill.rectTransform);
            _timerFill.type = Image.Type.Filled;
            _timerFill.fillMethod = Image.FillMethod.Radial360;
            _timerFill.fillOrigin = (int)Image.Origin360.Top;
            _timerFill.preserveAspect = true;
            UIFactory.Untheme(_timerFill);   // màu đổi theo thời gian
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
            UIFactory.Untheme(_center);
            UIFactory.Anchors(_center.rectTransform, new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), new Vector2(40f, 0f), new Vector2(-470f, 0f));
            if (UIFactory.IsNew(_center))
            {
                var o = _center.gameObject.AddComponent<Outline>();
                o.effectColor = KidPalette.Ink;
                o.effectDistance = new Vector2(5, -5);
            }
            _status = KidUI.Title(_root, "StatusText", "", 40);
            UIFactory.Layout(_status.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-215f, 40f), new Vector2(-510f, 110f));

            BuildSample();
            BuildEraserSizes(btn);
            BuildResult(btn);
            Hide();
        }

        /// <summary>Thẻ "Hình mẫu": thẻ trắng viền xanh lá, nhãn trên, bức vẽ mẫu (nét mực) ở giữa.</summary>
        void BuildSample()
        {
            var card = UIFactory.CreateCard(_root, "SampleCard", KidPalette.Green);
            _sample = card.rectTransform;
            UIFactory.Place(_sample, new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(330f, 370f));
            UIHitTest.Register(_sample);
            var label = UIFactory.CreateText(_sample, "SampleLabel", "Hình mẫu", 34, UITheme.TextColor, TextAnchor.UpperCenter, FontStyle.Bold);
            UIFactory.Stretch(label.rectTransform, new Vector2(16, 0), new Vector2(-16, -22));
            _sampleDrawing = UIStrokeGraphic.Create(_sample, "SampleDrawing", KidPalette.Ink, 6f);
            UIFactory.Stretch(_sampleDrawing.rectTransform, new Vector2(34, 40), new Vector2(-34, -84));
            // Ảnh minh họa màu của đề (Resources/AI/Samples/<id>.png) — có ảnh thì dùng ảnh thay cho nét vẽ
            var photoRt = UIFactory.CreateRect(_sample, "SamplePhoto");
            _samplePhoto = UIFactory.GetOrAdd<RawImage>(photoRt.gameObject);
            _samplePhoto.raycastTarget = false;
            // Ô vuông dưới nhãn (ảnh Noto Emoji vuông) — không đè lên chữ "Hình mẫu"
            UIFactory.Place(photoRt, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(250f, 250f));
            _samplePhoto.gameObject.SetActive(false);
            _sample.gameObject.SetActive(false);
        }

        /// <summary>Hiện ảnh minh họa màu của đề (ưu tiên); null → ẩn thẻ.</summary>
        public void ShowSample(Texture photo)
        {
            if (photo == null) { ShowSample((List<List<Vector2>>)null); return; }
            _samplePhoto.texture = photo;
            _samplePhoto.gameObject.SetActive(true);
            _sampleDrawing.gameObject.SetActive(false);
            if (!_sample.gameObject.activeSelf) UITween.PopIn(_sample, 0f, UITween.Fast);
            _sample.gameObject.SetActive(true);
        }

        public bool SampleIsPhoto => _samplePhoto != null && _samplePhoto.gameObject.activeSelf;

        /// <summary>Hiện bức vẽ mẫu (tọa độ StrokeSpace 0..1000, y xuống) khi không có ảnh; null/rỗng → ẩn thẻ.</summary>
        public void ShowSample(List<List<Vector2>> strokes)
        {
            if (_sample == null) return;
            bool show = strokes != null && strokes.Count > 0;
            if (_samplePhoto != null) _samplePhoto.gameObject.SetActive(false);
            _sampleDrawing.gameObject.SetActive(true);
            if (show) _sampleDrawing.SetStrokes(strokes);
            if (show && !_sample.gameObject.activeSelf) UITween.PopIn(_sample, 0f, UITween.Fast);
            _sample.gameObject.SetActive(show);
        }

        /// <summary>Bảng cỡ tẩy: hàng ô tròn trắng (chấm mực to dần) ngay dưới nút Tẩy.</summary>
        void BuildEraserSizes(float btn)
        {
            float cell = Mathf.Max(96f, UIMetrics.MinTouch);
            _eraserSizePanel = KidUI.EraserSizePanel(_root, "EraserSizes", "DuelEraserSizes", cell, _eraserSizes,
                i => EraserSizeSelected?.Invoke(i), out var size);
            // Mép phải bảng thẳng mép phải nút Tẩy, ngay dưới dải trên
            UIFactory.Place(_eraserSizePanel, new Vector2(1f, 1f), new Vector2(-(btn * 2 + 84) + 40f, -(btn + 36f)), size);
        }

        public bool EraserSizePanelOpen => _eraserSizePanel != null && _eraserSizePanel.gameObject.activeSelf;

        public void SetEraserSizePanelOpen(bool open)
        {
            if (_eraserSizePanel == null || _eraserSizePanel.gameObject.activeSelf == open) return;
            _eraserSizePanel.gameObject.SetActive(open);
            if (open)
            {
                _eraserSizePanel.SetAsLastSibling();
                UITween.PopIn(_eraserSizePanel, 0f, UITween.Fast);
            }
        }

        public void SetSelectedEraserSize(int idx)
        {
            for (int i = 0; i < _eraserSizes.Count; i++)
                if (_eraserSizes[i] != null) _eraserSizes[i].Selected = i == idx;
        }

        /// <summary>Hiện/ẩn hai nút Bút + Tẩy (chỉ Thách đấu).</summary>
        public void SetEraserVisible(bool v)
        {
            if (_eraserBtn != null) _eraserBtn.gameObject.SetActive(v);
            if (_penBtn != null) _penBtn.gameObject.SetActive(v);
            if (!v) { SetEraserSelected(false); SetEraserSizePanelOpen(false); }
        }

        /// <summary>Công cụ đang dùng: Tẩy (on) hoặc Bút (off) — nút đang dùng xanh lá + nảy lên.</summary>
        public void SetEraserSelected(bool on)
        {
            if (_eraserBtn == null) return;
            bool was = _eraserBtn.Selected;
            _eraserBtn.Selected = on;
            if (_penBtn != null) _penBtn.Selected = !on && _penBtn.gameObject.activeSelf;
            if (on != was && Application.isPlaying)
                UITween.Bounce((on ? _eraserBtn : _penBtn != null ? _penBtn : _eraserBtn).transform, 0.14f);
            if (!on) SetEraserSizePanelOpen(false);
        }

        void BuildResult(float btn)
        {
            var host = UIFactory.CreatePanel(_root, "ResultPanel", new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f));
            _result = host.rectTransform;
            UIFactory.Untheme(host);
            host.raycastTarget = true;
            UIFactory.Stretch(_result);
            UIFactory.MarkSection(host, "DuelResult");
            UIHitTest.Register(_result);
            var card = UIFactory.CreateRoundedPanel(_result, "Card", UITheme.PanelColor);
            _resultCard = card.rectTransform;
            UIFactory.Fraction(_resultCard, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.96f));

            _resultTitle = UIFactory.CreateText(_resultCard, "ResultTitleText", "", 80, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Untheme(_resultTitle);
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
            if (UIFactory.IsNew(crown)) { crown.preserveAspect = true; UIFactory.Untheme(crown); }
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
            ShowSample((List<List<Vector2>>)null);
            SetEraserVisible(false);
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
