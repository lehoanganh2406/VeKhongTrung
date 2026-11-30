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
    /// - Bài KIỂM TRA: thẻ "Hình mẫu" nhỏ ở góc dưới trái (SampleCard) thay cho nét mờ trên giấy; ẩn nút Xem mẫu.
    ///   Cột công cụ bên phải (QuizTools): Bút · Tẩy (bấm Tẩy mở bảng 4 cỡ tẩy) · 8 màu bút sáp. Thanh dưới giữa (QuizNav):
    ///   ◀ câu trước · các chấm số câu (trắng = chưa làm, xanh = đúng, cam = chưa đúng; câu đang làm to hơn, bấm để nhảy tới)
    ///   · câu sau ▶; nút "Nộp bài" hiện khi đã làm hết các câu.
    /// </summary>
    public class PlayUI : MonoBehaviour
    {
        [SerializeField] RectTransform _hud, _result, _labelLayer, _bubble, _resultCard, _sample;
        [SerializeField] Image _sampleImage;
        [SerializeField] Text _title, _hint, _timer, _prompt, _praise, _detail;
        [SerializeField] DwellButton _checkBtn, _soundBtn, _nextBtn, _demoBtn;
        [SerializeField] MascotView _mascot, _resultMascot;
        [SerializeField] Image[] _stars = new Image[3];
        float _resultTime = -1f;
        int _starCount, _notesPlayed;
        float _resultStart;

        public event Action BackClicked, DemoClicked, CheckClicked, UndoClicked, RetryClicked, NextClicked, LevelsClicked;
        /// <summary>Bài kiểm tra: câu trước / câu sau / nộp bài / chọn Bút / chọn Tẩy.</summary>
        public event Action QuizPrevClicked, QuizNextClicked, QuizSubmitClicked, QuizPenClicked, QuizEraserClicked;
        /// <summary>Bài kiểm tra: bấm chấm câu thứ i / chọn cỡ tẩy i / chọn màu i (GameConfig.Palette).</summary>
        public event Action<int> QuizGotoClicked, QuizEraserSizeClicked, QuizColorClicked;

        [SerializeField] RectTransform _quizTools, _quizNav, _quizEraserSizes;
        [SerializeField] DwellButton _quizPen, _quizEraser, _quizPrev, _quizNext, _quizSubmit;
        [SerializeField] System.Collections.Generic.List<DwellButton> _quizDots = new System.Collections.Generic.List<DwellButton>();
        [SerializeField] System.Collections.Generic.List<DwellButton> _quizColors = new System.Collections.Generic.List<DwellButton>();
        [SerializeField] System.Collections.Generic.List<DwellButton> _quizSizes = new System.Collections.Generic.List<DwellButton>();

        /// <summary>Cột công cụ bài kiểm tra (vùng che PlayArea).</summary>
        public RectTransform QuizTools => _quizTools;
        /// <summary>Thanh chuyển câu bài kiểm tra (vùng che PlayArea).</summary>
        public RectTransform QuizNav => _quizNav;
        public DwellButton QuizPenButton => _quizPen;
        public DwellButton QuizEraserButton => _quizEraser;
        public DwellButton QuizPrevButton => _quizPrev;
        public DwellButton QuizNextButton => _quizNext;
        public DwellButton QuizSubmitButton => _quizSubmit;
        public RectTransform QuizEraserSizes => _quizEraserSizes;
        public bool QuizEraserSizesOpen => _quizEraserSizes != null && _quizEraserSizes.gameObject.activeSelf;

        public RectTransform Hud => _hud;
        /// <summary>Thẻ hình mẫu góc dưới trái (bài kiểm tra) — vùng che của PlayArea.</summary>
        public RectTransform SampleCard => _sample;

        public void Build(Transform parent)
        {
            _labelLayer = UIFactory.CreateRect(parent, "GuideLabels");
            UIFactory.Stretch(_labelLayer);
            BuildHud(parent);
            BuildSample(parent);
            BuildQuizTools(parent);
            BuildQuizNav(parent);
            BuildResult(parent);
            HideAll();
        }

        void BuildHud(Transform parent)
        {
            float btn = Mathf.Max(112f, UIMetrics.MinTouch);
            float h = btn + 70f;
            // Dải trên trong suốt (vẫn là vùng che → tờ giấy vẽ nằm dưới dải này)
            var bg = UIFactory.CreatePanel(parent, "PlayHUD", new Color(1f, 1f, 1f, 0f));
            _hud = bg.rectTransform;
            UIFactory.Untheme(bg);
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
                UIFactory.Untheme(bubble);
            }
            float left = btn + 34f + (h - 10f) * 2f / 3f + 6f;
            UIFactory.Layout(_bubble, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(left, -10f), new Vector2(-left, h - 22f));
            var tail = UIFactory.CreateImage(_bubble, "Tail", Color.white, KidArt.Get("BubbleTail"));
            if (UIFactory.IsNew(tail))
            {
                UIFactory.Untheme(tail);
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
            _soundBtn = AddRight("SoundButton", "sound_on", KidPalette.Purple, ref x, btn, null);
            SoundToggle.Attach(_soundBtn);
            var retry = AddRight("RetryButton", "retry", KidPalette.Orange, ref x, btn, () => RetryClicked?.Invoke());
            retry.HoldSeconds = 1f;   // xóa bức đang vẽ → phải giữ 1 giây
            AddRight("UndoButton", "undo", KidPalette.Blue, ref x, btn, () => UndoClicked?.Invoke());
            _checkBtn = AddRight("CheckButton", "check", KidPalette.Green, ref x, btn * 1.18f, () => CheckClicked?.Invoke());
            _demoBtn = AddRight("DemoButton", "eye", KidPalette.Pink, ref x, btn, () => DemoClicked?.Invoke());
        }

        DwellButton AddRight(string name, string icon, Color color, ref float x, float size, Action onClick)
        {
            var b = KidUI.RoundButton(_hud, name, icon, color, size, onClick);
            // Hàng nút bên phải luôn xếp lại lúc chạy (thêm/bớt nút không bị chồng lên vị trí cũ trong prefab)
            UIFactory.PlaceNow(b.Rect, new Vector2(1f, 1f), new Vector2(x, -16f), Vector2.one * size);
            x -= size + 14f;
            return b;
        }

        /// <summary>Thẻ trắng góc dưới trái: chữ "Hình mẫu" + ảnh nét mẫu (màu chủ đề).</summary>
        void BuildSample(Transform parent)
        {
            var card = UIFactory.CreateCard(parent, "SampleCard", KidPalette.Green);
            _sample = card.rectTransform;
            UIFactory.Place(_sample, new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(360f, 400f));
            UIHitTest.Register(_sample);
            var label = UIFactory.CreateText(_sample, "SampleLabel", "Hình mẫu", 34, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Anchors(label.rectTransform, new Vector2(0f, 0.82f), new Vector2(1f, 1f), new Vector2(16, 0), new Vector2(-16, -10));
            _sampleImage = UIFactory.CreateImage(_sample, "SampleImage", KidPalette.Blue, IconFactory.Get("star"));
            if (UIFactory.IsNew(_sampleImage)) _sampleImage.preserveAspect = true;
            UIFactory.Untheme(_sampleImage);
            UIFactory.Anchors(_sampleImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.82f), new Vector2(30, 34), new Vector2(-30, -6));
        }

        // ------------------------------------------------------------------ bài kiểm tra: công cụ + chuyển câu

        static DwellButton RoundSwatch(Transform parent, string name, Color c, float size, Action onClick)
        {
            var b = KidUI.Swatch(parent, name, c, size, onClick, 1.1f);
            // Vòng đánh dấu "đang chọn" (ô màu đang dùng / câu đang làm) — nằm trên nút, rỗng ruột
            var ring = UIFactory.CreateImage(b.Rect, "SelectRing", KidPalette.Ink, KidArt.Get("RingTrack"));
            if (UIFactory.IsNew(ring))
            {
                ring.raycastTarget = false;
                ring.preserveAspect = true;
                UIFactory.Untheme(ring);
                UIFactory.Stretch(ring.rectTransform, new Vector2(-10f, -10f), new Vector2(10f, 10f));
                ring.gameObject.SetActive(false);
            }
            return b;
        }

        static void SetRing(DwellButton b, bool on, Color color)
        {
            var r = b.transform.Find("SelectRing");
            if (r == null) return;
            r.gameObject.SetActive(on);
            var img = r.GetComponent<Image>(); if (img != null) img.color = color;
        }

        /// <summary>
        /// Cột trắng bên phải (dưới dải trên): hàng [Bút][Tẩy] + lưới 2×4 ô màu tròn. Bảng cỡ tẩy (4 ô, chấm mực to dần) bật ra
        /// bên trái cột, ngang nút Tẩy.
        /// </summary>
        void BuildQuizTools(Transform parent)
        {
            _quizColors.Clear();
            float btn = Mathf.Max(96f, UIMetrics.MinTouch), gap = 14f, pad = 18f;
            float colW = 2 * btn + gap + 2 * pad;
            var panel = UIFactory.CreateRoundedPanel(parent, "QuizTools", UITheme.PanelColor);
            _quizTools = panel.rectTransform;
            UIFactory.MarkSection(panel, "QuizTools");
            UIHitTest.Register(_quizTools);
            int rows = Mathf.CeilToInt(GameConfig.Palette.Length / 2f);
            float colH = 2 * pad + btn + 24f + rows * btn + (rows - 1) * gap;
            float top = Mathf.Max(112f, UIMetrics.MinTouch) + 86f;
            UIFactory.Place(_quizTools, new Vector2(1f, 1f), new Vector2(-20f, -top), new Vector2(colW, colH));
            _quizPen = KidUI.RoundButton(_quizTools, "PenButton", "pencil", KidPalette.Blue, btn, () => QuizPenClicked?.Invoke());
            UIFactory.Place(_quizPen.Rect, new Vector2(0f, 1f), new Vector2(pad, -pad), Vector2.one * btn);
            _quizEraser = KidUI.RoundButton(_quizTools, "EraserButton", "eraser", KidPalette.Orange, btn, () => QuizEraserClicked?.Invoke());
            UIFactory.Place(_quizEraser.Rect, new Vector2(0f, 1f), new Vector2(pad + btn + gap, -pad), Vector2.one * btn);
            for (int i = 0; i < GameConfig.Palette.Length; i++)
            {
                int idx = i;
                var b = RoundSwatch(_quizTools, "Color" + i, GameConfig.Palette[i], btn, () => QuizColorClicked?.Invoke(idx));
                b.SelectedColor = GameConfig.Palette[i];
                UIFactory.Place(b.Rect, new Vector2(0f, 1f), new Vector2(pad + (i % 2) * (btn + gap), -(pad + btn + 24f + (i / 2) * (btn + gap))), Vector2.one * btn);
                _quizColors.Add(b);
            }
            _quizTools.gameObject.SetActive(false);

            // Bảng cỡ tẩy: hàng ngang bên trái cột, ngang hàng nút Tẩy
            _quizEraserSizes = KidUI.EraserSizePanel(parent, "QuizEraserSizes", "QuizEraserSizes", btn, _quizSizes,
                i => QuizEraserSizeClicked?.Invoke(i), out var sz);
            UIFactory.Place(_quizEraserSizes, new Vector2(1f, 1f), new Vector2(-20f - colW - 12f, -top), sz);
        }

        /// <summary>Thanh dưới giữa: ◀ · chấm số câu (1..QuizQuestions) · ▶, nút "Nộp bài" bên phải thanh.</summary>
        void BuildQuizNav(Transform parent)
        {
            _quizDots.Clear();
            float btn = Mathf.Max(100f, UIMetrics.MinTouch), dot = Mathf.Max(84f, UIMetrics.MinTouch * 0.8f), gap = 16f, pad = 16f;
            int n = Mathf.Max(1, GameConfig.QuizQuestions);
            var panel = UIFactory.CreateRoundedPanel(parent, "QuizNav", UITheme.PanelColor);
            _quizNav = panel.rectTransform;
            UIFactory.MarkSection(panel, "QuizNav");
            UIHitTest.Register(_quizNav);
            float w = 2 * btn + n * dot + (n + 1) * gap + 2 * pad;
            UIFactory.Place(_quizNav, new Vector2(0.5f, 0f), new Vector2(-60f, 20f), new Vector2(w, btn + 2 * pad));
            _quizPrev = KidUI.RoundButton(_quizNav, "PrevButton", "back", KidPalette.Blue, btn, () => QuizPrevClicked?.Invoke());
            UIFactory.Place(_quizPrev.Rect, new Vector2(0f, 0.5f), new Vector2(pad, 0f), Vector2.one * btn);
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var b = RoundSwatch(_quizNav, "Dot" + i, Color.white, dot, () => QuizGotoClicked?.Invoke(idx));
                UIFactory.Place(b.Rect, new Vector2(0f, 0.5f), new Vector2(pad + btn + gap + i * (dot + gap), 0f), Vector2.one * dot);
                var num = UIFactory.CreateText(b.Rect, "Number", (i + 1).ToString(), 40, KidPalette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Stretch(num.rectTransform, new Vector2(0, KidArt.CandyLip * 0.6f), Vector2.zero);
                num.raycastTarget = false;
                _quizDots.Add(b);
            }
            _quizNext = KidUI.RoundButton(_quizNav, "NextQuestionButton", "next", KidPalette.Blue, btn, () => QuizNextClicked?.Invoke());
            UIFactory.Place(_quizNext.Rect, new Vector2(1f, 0.5f), new Vector2(-pad, 0f), Vector2.one * btn);
            var sub = new Vector2(Mathf.Max(260f, btn * 2.4f), btn);
            _quizSubmit = KidUI.PillButton(_quizNav, "SubmitButton", "check", "Nộp bài", KidPalette.Green, sub, () => QuizSubmitClicked?.Invoke(), 40);
            UIFactory.Place(_quizSubmit.Rect, new Vector2(1f, 0.5f), new Vector2(sub.x + 24f, 0f), sub);
            UIFactory.GetOrAdd<LayoutElement>(_quizSubmit.gameObject).ignoreLayout = true;
            _quizNav.gameObject.SetActive(false);
        }

        /// <summary>Bật/tắt giao diện bài kiểm tra (cột công cụ + thanh chuyển câu); count = số câu.</summary>
        public void SetQuizMode(bool on, int count = 0)
        {
            if (_quizTools == null) return;
            SetTools(on, colors: true);
            _quizNav.gameObject.SetActive(on);
            if (!on) return;
            for (int i = 0; i < _quizDots.Count; i++) _quizDots[i].gameObject.SetActive(i < count);
            // Thanh co theo số câu (bài ít câu hơn QuizQuestions khi bé mới qua ít màn)
            if (_quizDots.Count == 0) return;
            float btn = _quizPrev.Rect.sizeDelta.x, dot = _quizDots[0].Rect.sizeDelta.x, gap = 16f, pad = 16f;
            int n = Mathf.Clamp(count, 1, _quizDots.Count);
            var sz = _quizNav.sizeDelta;
            sz.x = 2 * btn + n * dot + (n + 1) * gap + 2 * pad;
            _quizNav.sizeDelta = sz;
        }

        /// <summary>
        /// Cột công cụ bên phải (QuizTools): Bút + Tẩy (+ 8 ô màu khi `colors`). Màn "Bé tập vẽ" thường: chỉ Bút / Tẩy (vẽ màu
        /// chủ đề) → cột thu ngắn lại; Kiểm tra: đủ cả ô màu.
        /// </summary>
        public void SetTools(bool on, bool colors)
        {
            if (_quizTools == null) return;
            _quizTools.gameObject.SetActive(on);
            if (!on) { SetQuizEraserSizesOpen(false); return; }
            foreach (var c in _quizColors) if (c != null) c.gameObject.SetActive(colors);
            float pad = 18f, gap = 14f, btn = _quizPen.Rect.sizeDelta.x;
            int rows = colors ? Mathf.CeilToInt(_quizColors.Count / 2f) : 0;
            var sz = _quizTools.sizeDelta;
            sz.y = 2 * pad + btn + (rows > 0 ? 24f + rows * btn + (rows - 1) * gap : 0f);
            _quizTools.sizeDelta = sz;
        }

        /// <summary>
        /// Cập nhật thanh chuyển câu: status[i] = −1 chưa làm (trắng), 1 đúng (xanh lá), 0 chưa đúng (cam); câu `current` to hơn.
        /// </summary>
        public void SetQuizNav(int current, int[] status, bool canNavigate)
        {
            if (_quizNav == null || status == null) return;
            bool allDone = true;
            for (int i = 0; i < _quizDots.Count; i++)
            {
                var d = _quizDots[i];
                if (i >= status.Length) { d.gameObject.SetActive(false); continue; }
                int st = status[i];
                if (st < 0) allDone = false;
                d.NormalColor = d.SelectedColor = st > 0 ? KidPalette.Green : st == 0 ? KidPalette.Orange : Color.white;
                d.Selected = i == current;
                SetRing(d, i == current, KidPalette.Purple);
                var num = d.transform.Find("Number")?.GetComponent<Text>();
                if (num != null) num.color = st < 0 ? KidPalette.Ink : Color.white;
                d.Interactable = canNavigate;
            }
            _quizPrev.Interactable = canNavigate && current > 0;
            _quizNext.Interactable = canNavigate && current < status.Length - 1;
            bool show = allDone && canNavigate;
            if (show && !_quizSubmit.gameObject.activeSelf) UITween.PopIn(_quizSubmit.transform);
            _quizSubmit.gameObject.SetActive(show);
        }

        /// <summary>Công cụ đang dùng (Tẩy / Bút): nút đang dùng xanh lá + nảy lên.</summary>
        public void SetQuizTool(bool eraser)
        {
            if (_quizPen == null) return;
            bool was = _quizEraser.Selected;
            _quizEraser.Selected = eraser;
            _quizPen.Selected = !eraser;
            if (was != eraser && Application.isPlaying) UITween.Bounce((eraser ? _quizEraser : _quizPen).transform, 0.14f);
            if (!eraser) SetQuizEraserSizesOpen(false);
        }

        /// <summary>Ô màu đang chọn nhô to hơn (−1 = không ô nào).</summary>
        public void SetQuizColor(int idx)
        {
            for (int i = 0; i < _quizColors.Count; i++)
            {
                _quizColors[i].Selected = i == idx;
                SetRing(_quizColors[i], i == idx, KidPalette.Ink);
            }
        }

        public void SetQuizEraserSize(int idx)
        {
            for (int i = 0; i < _quizSizes.Count; i++) _quizSizes[i].Selected = i == idx;
        }

        public void SetQuizEraserSizesOpen(bool open)
        {
            if (_quizEraserSizes == null || _quizEraserSizes.gameObject.activeSelf == open) return;
            _quizEraserSizes.gameObject.SetActive(open);
            if (open) { _quizEraserSizes.SetAsLastSibling(); UITween.PopIn(_quizEraserSizes, 0f, UITween.Fast); }
        }

        /// <summary>Hiện thẻ hình mẫu (sprite nét mẫu, tô màu `color`); null = ẩn.</summary>
        public void ShowSample(Sprite sprite, Color color)
        {
            if (_sample == null) return;
            _sample.gameObject.SetActive(sprite != null);
            if (sprite == null) return;
            _sampleImage.sprite = sprite;
            _sampleImage.color = color;
            UITween.PopIn(_sample, 0f, UITween.Fast);
        }

        /// <summary>Bài kiểm tra ẩn nút "Xem mẫu" (đáp án).</summary>
        public void SetDemoVisible(bool v) { if (_demoBtn != null) _demoBtn.gameObject.SetActive(v); }

        void BuildResult(Transform parent)
        {
            // Lớp phủ mờ + thẻ trắng giữa màn hình
            var host = UIFactory.CreatePanel(parent, "ResultPanel", new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f));
            _result = host.rectTransform;
            UIFactory.Untheme(host);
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
            UIFactory.Untheme(_praise);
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
            if (_sample != null) _sample.gameObject.SetActive(false);
            SetQuizMode(false);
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
