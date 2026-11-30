using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Thanh công cụ chế độ Tự do dạng HỘP BÚT MÀU bên trái:
    /// - Trên cùng: Về nhà (Menu) + "…" (ngăn công cụ phụ).
    /// - Giữa: các cây bút sáp thật to (GameConfig.Palette); bút đang chọn NHÔ ra bên phải.
    /// - Dưới: "Bảng màu" (mở bảng 60 màu đầy đủ GameConfig.FullPalette — nút đổi sang màu vừa chọn) + "Cục tẩy"
    ///   (bật/tắt chế độ tẩy kiểu iPad), Hoàn tác và Xóa hết (giữ 1 giây — thao tác nguy hiểm) — nút tròn lớn.
    /// - Ngăn "…" (popup bên phải hộp): Độ dày · Lưu ảnh · Ảnh nền · Thời gian giữ · Tự nhận · Loại · Dạy mẫu · AI đoán · 2 tay.
    /// - Bảng "Ảnh nền" (section BackgroundPicker): ô xem trước các mẫu (DrawingBackground.Presets) + "Ảnh từ máy".
    /// - BẤM RA NGOÀI = ĐÓNG: khi ngăn "…" / Bảng màu / Ảnh nền đang mở, lớp nền trong suốt "Backdrop" (dưới hộp bút) phủ màn
    ///   hình: chạm/chụm tay vào đó → đóng bảng, và vì Backdrop là UI nên cú chạm đó KHÔNG vẽ thành chấm. Bảng cỡ tẩy không
    ///   dùng Backdrop (chạm ra ngoài là bắt đầu tẩy luôn, bảng tự thu lại).
    /// Ít lựa chọn trên màn hình cho trẻ, công cụ nâng cao vẫn đủ. Mọi nút dựng sẵn trong Build (có trong prefab);
    /// FreeDrawMode chỉ gắn hành động qua AddButton (cùng id → dùng lại). [ExecuteAlways]: tự xếp lại theo chiều cao màn
    /// hình (bút co lại khi màn thấp); tắt "Auto Layout" để tự xếp tay.
    /// </summary>
    [ExecuteAlways]
    public class ToolbarUI : MonoBehaviour
    {
        public event Action<int> ColorSelected;
        /// <summary>Chọn một màu trong bảng màu đầy đủ (không phải bút sáp).</summary>
        public event Action<Color> CustomColorSelected;
        public event Action<int> WidthSelected;
        public event Action<float> HoldSelected;
        public event Action UndoClicked, ClearClicked, SaveClicked, MenuClicked;
        /// <summary>Bấm nút Cục tẩy (FreeDrawMode bật/tắt chế độ tẩy).</summary>
        public event Action EraserClicked;
        /// <summary>Bấm nút Tô màu (thùng sơn).</summary>
        public event Action FillClicked;
        /// <summary>Chọn ô "Không màu" trong bảng MÀU TÔ (tô = xóa màu đã tô của vùng).</summary>
        public event Action NoColorSelected;
        /// <summary>Chọn một màu trong bảng MÀU TÔ (riêng với màu bút).</summary>
        public event Action<Color> FillColorSelected;
        /// <summary>Bấm ô nhãn dán thứ i (FreeDrawMode kiểm tra đã mở khóa chưa).</summary>
        public event Action<int> StickerPicked;
        /// <summary>Vừa mở bảng Nhãn dán → FreeDrawMode nạp hình / trạng thái khóa (SetStickerItem, SetUserStickers).</summary>
        public event Action StickerPanelOpened;
        /// <summary>Bấm ô "Tải lên" trong bảng Nhãn dán → chọn ảnh từ máy làm nhãn.</summary>
        public event Action StickerUploadRequested;
        /// <summary>Bấm nhãn đã tải lên thứ i (thứ tự UserStickers.All()).</summary>
        public event Action<int> UserStickerPicked;
        /// <summary>Chọn cỡ cục tẩy (chỉ số GameConfig.EraserRadii).</summary>
        public event Action<int> EraserSizeSelected;
        /// <summary>Chọn ảnh nền mẫu (id trong DrawingBackground.Presets).</summary>
        public event Action<string> BackgroundSelected;
        /// <summary>Bấm "Ảnh từ máy" trong bảng Ảnh nền.</summary>
        public event Action PhotoRequested;

        /// <summary>Nút nằm thẳng trong hộp bút (còn lại vào ngăn "…").</summary>
        static readonly HashSet<string> BoxIds = new HashSet<string> { "Menu", "More", "Palette", "Eraser", "Fill", "Undo", "Clear" };

        [SerializeField] RectTransform _parent, _panel, _drawer, _colorPanel, _bgPanel, _fillPanel;
        [SerializeField] List<DwellButton> _fillSwatches = new List<DwellButton>();   // ô màu của bảng màu tô
        [SerializeField] RectTransform _stickerPanel;
        [SerializeField] List<DwellButton> _stickerItems = new List<DwellButton>();   // ô nhãn dán (Sticker0..)
        [SerializeField] DwellButton _stickerUpload;   // ô "Tải lên" (đầu lưới)
        readonly List<DwellButton> _userStickerItems = new List<DwellButton>();   // ô nhãn tải lên (UserSticker0..) — sinh lúc chạy
        [SerializeField] List<DwellButton> _bgItems = new List<DwellButton>();   // ô của bảng Ảnh nền
        [SerializeField] DwellButton _eraserBtn, _fillBtn;
        [SerializeField] RectTransform _eraserSizePanel;
        [SerializeField] Image _backdrop;   // lớp trong suốt: chạm ra ngoài bảng đang mở → đóng
        GestureType _lastHandGesture;
        [SerializeField] List<DwellButton> _eraserSizes = new List<DwellButton>();
        [SerializeField] List<DwellButton> _fullSwatches = new List<DwellButton>();   // ô màu của bảng màu đầy đủ
        [SerializeField] DwellButton _paletteBtn, _noColorBtn;
        bool _noColor;
        Color _fillColor = Color.white;
        [SerializeField] List<DwellButton> _items = new List<DwellButton>();      // công cụ trong ngăn "…"
        [SerializeField] List<DwellButton> _swatches = new List<DwellButton>();   // bút sáp
        [SerializeField] DwellButton _menuBtn, _moreBtn, _undoBtn, _clearBtn, _widthBtn, _holdBtn;
        [SerializeField] bool autoLayout = true;
        int _widthIndex, _colorIndex, _customIndex = -1;
        float _hold;
        Vector2 _lastParentSize;

        public RectTransform Panel => _panel;
        public bool Vertical => true;

        public void Build(Transform parent)
        {
            _items.Clear();
            _swatches.Clear();
            _fullSwatches.Clear();
            _parent = (RectTransform)parent;
            // Con đầu tiên → nằm dưới hộp bút + các bảng. Click EventSystem (chuột/chạm) cũng đóng (UIBackdrop)
            _backdrop = UIFactory.AddBackdrop(parent, new Color(0f, 0f, 0f, 0f), CloseAllPopups);
            _backdrop.gameObject.SetActive(false);
            var bg = UIFactory.CreateRoundedPanel(parent, "Toolbar", UITheme.PanelColor);
            _panel = bg.rectTransform;
            UIHitTest.Register(_panel);

            _menuBtn = AddButton("Menu", "home", "", () => MenuClicked?.Invoke());
            _moreBtn = AddButton("More", "more", "", ToggleDrawer);
            if (UIFactory.IsNew(_moreBtn)) _moreBtn.NormalColor = KidPalette.Purple;
            for (int i = 0; i < GameConfig.Palette.Length; i++) BuildCrayon(i);
            _paletteBtn = AddButton("Palette", "palette", "", ToggleColorPanel);
            if (UIFactory.IsNew(_paletteBtn)) _paletteBtn.NormalColor = KidPalette.Pink;
            _eraserBtn = AddButton("Eraser", "eraser", "", () => EraserClicked?.Invoke());
            if (UIFactory.IsNew(_eraserBtn)) _eraserBtn.NormalColor = KidPalette.Orange;
            // Bấm Tô màu → FreeDrawMode bật chế độ tô + mở bảng MÀU TÔ riêng (SetFillPanelOpen)
            _fillBtn = AddButton("Fill", "bucket", "", () => FillClicked?.Invoke());
            // Tắt = nút trắng (thùng sơn màu mực); bật = nút mang MÀU ĐANG TÔ + nhô lên (SetFillSelected / SetFillColor)
            if (UIFactory.IsNew(_fillBtn)) _fillBtn.NormalColor = Color.white;
            _undoBtn = AddButton("Undo", "undo", "", () => UndoClicked?.Invoke());
            _clearBtn = AddButton("Clear", "trash", "", () => ClearClicked?.Invoke());
            if (UIFactory.IsNew(_clearBtn)) _clearBtn.NormalColor = KidPalette.TryAgain;
            _clearBtn.HoldSeconds = 1f;   // xóa hết → phải giữ 1 giây

            // Ngăn công cụ phụ
            var drawer = UIFactory.CreateRoundedPanel(parent, "MoreTools", UITheme.PanelColor);
            _drawer = drawer.rectTransform;
            UIFactory.MarkSection(drawer, "MoreTools");
            UIHitTest.Register(_drawer);
            _widthBtn = AddButton("Width", "width", GameConfig.BrushWidthNames[GameConfig.DefaultWidthIndex], () =>
            {
                SetSelectedWidth((_widthIndex + 1) % GameConfig.BrushWidths.Length);
                WidthSelected?.Invoke(_widthIndex);
            });
            AddButton("Save", "save", "Lưu ảnh", () => SaveClicked?.Invoke());
            AddButton("Background", "image", "Ảnh nền", ToggleBackgroundPanel);
            AddButton("Stickers", "gift", "Nhãn dán", ToggleStickerPanel);
            _holdBtn = AddButton("Hold", "clock", "", () =>
            {
                var opts = GameConfig.HoldDurationOptions;
                int i = Array.FindIndex(opts, o => Mathf.Approximately(o, _hold));
                float v = opts[(i + 1) % opts.Length];
                SetSelectedHold(v);
                HoldSelected?.Invoke(v);
            });
            // Nút của chế độ Tự do (FreeDrawMode.FinishToolbar gắn hành động)
            AddButton("AutoRecognize", "magic", "Tự nhận", null);
            AddButton("RecognizeKind", "both", "Cả hai", null);
            AddButton("Teach", "teach", "Dạy mẫu", null);
            AddButton("AiGuess", "ai", "AI đoán", null);
            AddButton("TwoHands", "hand", "2 tay", null);
            _drawer.gameObject.SetActive(false);
            BuildColorPanel(parent);
            BuildFillPanel(parent);
            BuildBackgroundPanel(parent);
            BuildStickerPanel(parent);
            BuildEraserSizePanel(parent);
        }

        // ------------------------------------------------------------------ cỡ cục tẩy

        /// <summary>Bảng nhỏ cạnh nút Cục tẩy: các ô tròn trắng với chấm mực to dần = cỡ đầu tẩy (KidUI.EraserSizePanel).</summary>
        void BuildEraserSizePanel(Transform parent)
        {
            _eraserSizePanel = KidUI.EraserSizePanel(parent, "EraserSizes", "EraserSizes", 96f, _eraserSizes, PickEraserSize, out _);
        }

        void PickEraserSize(int idx)
        {
            SetSelectedEraserSize(idx);
            SetEraserSizePanelOpen(false);
            EraserSizeSelected?.Invoke(idx);
        }

        public void SetSelectedEraserSize(int idx)
        {
            for (int i = 0; i < _eraserSizes.Count; i++)
                if (_eraserSizes[i] != null) _eraserSizes[i].Selected = i == idx;
        }

        public bool EraserSizePanelOpen => _eraserSizePanel != null && _eraserSizePanel.gameObject.activeSelf;

        public void SetEraserSizePanelOpen(bool open)
        {
            if (_eraserSizePanel == null || _eraserSizePanel.gameObject.activeSelf == open) return;
            _eraserSizePanel.gameObject.SetActive(open);
            if (open)
            {
                if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
                HidePalettes();
                if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
                LayoutEraserSizePanel();
                UITween.PopIn(_eraserSizePanel, 0f, UITween.Fast);
            }
        }

        /// <summary>Hàng ngang ngay bên phải hộp bút, ngang tầm nút Cục tẩy.</summary>
        void LayoutEraserSizePanel()
        {
            if (_eraserSizePanel == null || _panel == null || _eraserBtn == null) return;
            _eraserSizes.RemoveAll(x => x == null);
            float cell = Mathf.Max(96f, UIMetrics.MinTouch), gap = 14f, pad = 16f;
            int n = _eraserSizes.Count;
            var size = new Vector2(n * cell + (n - 1) * gap + 2 * pad, cell + 2 * pad);
            // Tâm nút Cục tẩy trong hệ tọa độ của _parent → căn giữa bảng theo chiều dọc
            Vector3 world = _eraserBtn.Rect.TransformPoint(_eraserBtn.Rect.rect.center);
            Vector2 local = _parent.InverseTransformPoint(world);
            float y = local.y - _parent.rect.yMin - size.y * 0.5f;
            UIFactory.PlaceNow(_eraserSizePanel, Vector2.zero, new Vector2(_panel.sizeDelta.x + 24f, Mathf.Max(10f, y)), size);
            for (int i = 0; i < n; i++)
            {
                var rt = _eraserSizes[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(pad + i * (cell + gap), 0f);
                rt.sizeDelta = new Vector2(cell, cell);
            }
        }

        // ------------------------------------------------------------------ bảng Ảnh nền

        /// <summary>Bảng "Ảnh nền": tiêu đề + nút Đóng + lưới ô (ảnh xem trước + tên), ô cuối "Ảnh từ máy".</summary>
        void BuildBackgroundPanel(Transform parent)
        {
            _bgItems.Clear();
            var panel = UIFactory.CreateRoundedPanel(parent, "BackgroundPicker", UITheme.PanelColor);
            _bgPanel = panel.rectTransform;
            UIFactory.MarkSection(panel, "BackgroundPicker");
            UIHitTest.Register(_bgPanel);
            var title = UIFactory.CreateText(_bgPanel, "Title", "Ảnh nền", 44, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Anchors(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -78f), new Vector2(-28f, -12f));
            var close = KidUI.RoundButton(_bgPanel, "CloseButton", "close", KidPalette.TryAgain, 76f, () => SetBackgroundPanelOpen(false));
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-18f, -10f), Vector2.one * 76f);
            foreach (var (id, name) in VeCuChiTay.Drawing.DrawingBackground.Presets)
            {
                string bid = id;
                _bgItems.Add(BuildBackgroundItem("Bg_" + id, name, VeCuChiTay.Drawing.DrawingBackground.Thumbnail(id), false,
                    () => PickBackground(bid)));
            }
            _bgItems.Add(BuildBackgroundItem("Bg_photo", "Ảnh từ máy", IconFactory.Get("image"), true, () =>
            {
                SetBackgroundPanelOpen(false);
                PhotoRequested?.Invoke();
            }));
            _bgPanel.gameObject.SetActive(false);
        }

        /// <summary>Ô chọn ảnh nền: nền trắng, ảnh xem trước "Thumb" phía trên, tên phía dưới.</summary>
        DwellButton BuildBackgroundItem(string objName, string label, Sprite thumb, bool icon, Action onClick) =>
            BuildGridItem(_bgPanel, objName, label, thumb, icon, onClick);

        /// <summary>Ô lưới dùng chung (Ảnh nền, Nhãn dán): nền trắng, ảnh "Thumb" phía trên, chữ phía dưới.</summary>
        DwellButton BuildGridItem(RectTransform panel, string objName, string label, Sprite thumb, bool icon, Action onClick)
        {
            var b = UIFactory.CreateButton(panel, objName, label, new Vector2(220f, 180f), onClick, 26);
            if (UIFactory.IsNew(b))
            {
                b.NormalColor = Color.white;
                b.HoverScale = 1.06f;
                if (b.Label != null)
                    UIFactory.Anchors(b.Label.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.3f), new Vector2(8f, 6f), new Vector2(-8f, 0f));
            }
            var img = UIFactory.CreateImage(b.Rect, "Thumb", icon ? KidPalette.Purple : Color.white, thumb);
            if (UIFactory.IsNew(img))
            {
                img.raycastTarget = false;
                img.preserveAspect = icon;
                UIFactory.Anchors(img.rectTransform, new Vector2(0f, 0.3f), new Vector2(1f, 1f), new Vector2(14f, 4f), new Vector2(-14f, -12f));
            }
            img.sprite = thumb;   // sprite sinh lúc chạy không lưu vào prefab → luôn gán
            return b;
        }

        void PickBackground(string id)
        {
            SetSelectedBackground(id);
            SetBackgroundPanelOpen(false);
            BackgroundSelected?.Invoke(id);
        }

        /// <summary>Bảng Nhãn dán: tiêu đề, nút Đóng, ô "Sticker&lt;i&gt;" (hình + tên/sao cần, huy hiệu khóa) — dữ liệu nạp lúc mở.</summary>
        void BuildStickerPanel(Transform parent)
        {
            _stickerItems.Clear();
            var panel = UIFactory.CreateRoundedPanel(parent, "StickerPicker", UITheme.PanelColor);
            _stickerPanel = panel.rectTransform;
            UIFactory.MarkSection(panel, "StickerPicker");
            UIHitTest.Register(_stickerPanel);
            var title = UIFactory.CreateText(_stickerPanel, "Title", "Nhãn dán", 44, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Anchors(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -78f), new Vector2(-28f, -12f));
            var close = KidUI.RoundButton(_stickerPanel, "CloseButton", "close", KidPalette.TryAgain, 76f, () => SetStickerPanelOpen(false));
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-18f, -10f), Vector2.one * 76f);
            // Ô "Tải lên" đứng đầu lưới: chọn ảnh trong thư viện máy làm nhãn dán
            _stickerUpload = BuildGridItem(_stickerPanel, "UploadSticker", "Tải lên", IconFactory.Get("image"), true, () =>
            {
                SetStickerPanelOpen(false);
                StickerUploadRequested?.Invoke();
            });
            for (int i = 0; i < GameConfig.StickerThresholds.Length; i++)
            {
                int idx = i;
                var b = BuildGridItem(_stickerPanel, "Sticker" + i, "", IconFactory.Get("star"), false, () => StickerPicked?.Invoke(idx));
                var lk = UIFactory.CreateImage(b.Rect, "Lock", Color.white, KidArt.Get("LockBadge"));
                if (UIFactory.IsNew(lk))
                {
                    lk.raycastTarget = false;
                    lk.preserveAspect = true;
                    UIFactory.Untheme(lk);
                    UIFactory.Place(lk.rectTransform, new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(56f, 56f));
                }
                _stickerItems.Add(b);
            }
            _stickerPanel.gameObject.SetActive(false);
        }

        /// <summary>Nạp ô nhãn dán i: hình (màu), tên hoặc "Cần N sao", trạng thái khóa (mờ + ổ khóa).</summary>
        public void SetStickerItem(int i, Sprite sprite, Color color, bool unlocked, string label)
        {
            if (i < 0 || i >= _stickerItems.Count || _stickerItems[i] == null) return;
            var b = _stickerItems[i];
            var img = b.transform.Find("Thumb")?.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = sprite;
                img.preserveAspect = true;
                img.color = unlocked ? color : new Color(0.72f, 0.75f, 0.8f, 0.45f);
            }
            b.SetLabel(label);
            var lk = b.transform.Find("Lock");
            if (lk != null) lk.gameObject.SetActive(!unlocked);
        }

        /// <summary>
        /// Ô nhãn bé đã tải lên ("UserSticker&lt;i&gt;", sau các nhãn có sẵn): tạo thêm / xóa bớt cho khớp danh sách, ảnh giữ màu gốc.
        /// </summary>
        public void SetUserStickers(IList<Sprite> sprites)
        {
            if (_stickerPanel == null) return;
            _userStickerItems.RemoveAll(x => x == null);
            while (_userStickerItems.Count > sprites.Count)
            {
                var last = _userStickerItems[_userStickerItems.Count - 1];
                _userStickerItems.RemoveAt(_userStickerItems.Count - 1);
                last.transform.SetParent(null, false);
                Destroy(last.gameObject);
            }
            for (int i = 0; i < sprites.Count; i++)
            {
                if (i >= _userStickerItems.Count)
                {
                    int idx = i;
                    _userStickerItems.Add(BuildGridItem(_stickerPanel, "UserSticker" + i, "Của bé", sprites[i], false,
                        () => UserStickerPicked?.Invoke(idx)));
                }
                var img = _userStickerItems[i].transform.Find("Thumb")?.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = sprites[i];
                    img.preserveAspect = true;
                    img.color = Color.white;
                }
            }
            if (StickerPanelOpen) LayoutGridPanel(_stickerPanel, StickerGridItems());
        }

        /// <summary>Thứ tự ô trong lưới Nhãn dán: Tải lên → nhãn có sẵn → nhãn bé tải lên.</summary>
        List<DwellButton> StickerGridItems()
        {
            var all = new List<DwellButton>();
            if (_stickerUpload != null) all.Add(_stickerUpload);
            all.AddRange(_stickerItems);
            _userStickerItems.RemoveAll(x => x == null);
            all.AddRange(_userStickerItems);
            return all;
        }

        public bool StickerPanelOpen => _stickerPanel != null && _stickerPanel.gameObject.activeSelf;

        public void SetStickerPanelOpen(bool open)
        {
            if (_stickerPanel != null && _stickerPanel.gameObject.activeSelf != open) ToggleStickerPanel();
        }

        void ToggleStickerPanel()
        {
            if (_stickerPanel == null) return;
            bool open = !_stickerPanel.gameObject.activeSelf;
            _stickerPanel.gameObject.SetActive(open);
            if (!open) return;
            if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
            if (_colorPanel != null) _colorPanel.gameObject.SetActive(false);
            if (_fillPanel != null) _fillPanel.gameObject.SetActive(false);
            if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
            SetEraserSizePanelOpen(false);
            StickerPanelOpened?.Invoke();
            LayoutGridPanel(_stickerPanel, StickerGridItems());
            UITween.PopIn(_stickerPanel, 0f, UITween.Fast);
        }

        /// <summary>Đánh dấu ô ảnh nền đang dùng ("photo" = ô Ảnh từ máy).</summary>
        public void SetSelectedBackground(string id)
        {
            foreach (var b in _bgItems)
                if (b != null) b.Selected = b.name == "Bg_" + (string.IsNullOrEmpty(id) ? VeCuChiTay.Drawing.DrawingBackground.None : id);
        }

        /// <summary>Mở/đóng bảng Ảnh nền (test, chụp ảnh màn hình).</summary>
        public void SetBackgroundPanelOpen(bool open)
        {
            if (_bgPanel != null && _bgPanel.gameObject.activeSelf != open) ToggleBackgroundPanel();
        }

        void ToggleBackgroundPanel()
        {
            if (_bgPanel == null) return;
            bool open = !_bgPanel.gameObject.activeSelf;
            _bgPanel.gameObject.SetActive(open);
            if (open)
            {
                if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
                HidePalettes();
                LayoutBackgroundPanel();
                UITween.PopIn(_bgPanel, 0f, UITween.Fast);
            }
        }

        void LayoutBackgroundPanel() => LayoutGridPanel(_bgPanel, _bgItems);

        /// <summary>Lưới 3 cột (màn rộng: 4–5 cột), ô 3:2.4 co theo chỗ trống bên phải hộp bút.</summary>
        void LayoutGridPanel(RectTransform panelRt, List<DwellButton> items)
        {
            if (panelRt == null || _parent == null) return;
            items.RemoveAll(x => x == null);
            int n = items.Count;
            float left = _panel.sizeDelta.x + 24f, pad = 24f, gap = 16f, head = 84f;
            float availW = _parent.rect.width - left - 20f - 2 * pad;
            float availH = _parent.rect.height - 40f - head - 2 * pad;
            int bestCols = 3;
            float bestW = 0f;
            for (int cols = 3; cols <= 5; cols++)
            {
                int rows = Mathf.CeilToInt(n / (float)cols);
                float cw = Mathf.Min((availW - (cols - 1) * gap) / cols, (availH - (rows - 1) * gap) / rows / 0.82f);
                if (cw > bestW) { bestW = cw; bestCols = cols; }
            }
            float cellW = Mathf.Clamp(bestW, 150f, 260f), cellH = cellW * 0.82f;
            int r = Mathf.CeilToInt(n / (float)bestCols);
            var size = new Vector2(bestCols * cellW + (bestCols - 1) * gap + 2 * pad, head + r * cellH + (r - 1) * gap + 2 * pad);
            UIFactory.PlaceNow(panelRt, new Vector2(0f, 1f), new Vector2(left, -20f), size);
            for (int i = 0; i < n; i++)
            {
                var rt = items[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(pad + (i % bestCols) * (cellW + gap), -head - pad - (i / bestCols) * (cellH + gap));
                rt.sizeDelta = new Vector2(cellW, cellH);
            }
        }

        /// <summary>
        /// Nút Tô màu: TẮT = trắng (thùng sơn màu mực); BẬT = đổ màu đang tô (hoặc xám nhạt khi "Không màu") + nảy lên →
        /// bé nhìn là biết đang ở chế độ tô hay không.
        /// </summary>
        public void SetFillSelected(bool on)
        {
            if (_fillBtn == null) return;
            bool was = _fillBtn.Selected;
            _fillBtn.SelectedColor = _noColor ? new Color(0.86f, 0.88f, 0.92f) : _fillColor;
            _fillBtn.Selected = on;
            if (on != was && Application.isPlaying) UITween.Bounce(_fillBtn.transform, on ? 0.14f : 0.06f);
        }

        /// <summary>Màu đang tô (nút Tô màu mang màu này khi bật).</summary>
        public void SetFillColor(Color c)
        {
            _fillColor = c;
            if (_fillBtn != null) _fillBtn.SelectedColor = _noColor ? new Color(0.86f, 0.88f, 0.92f) : c;
        }

        public bool FillSelected => _fillBtn != null && _fillBtn.Selected;
        public bool NoColor => _noColor;

        /// <summary>Nút Cục tẩy sáng lên khi đang tẩy.</summary>
        public void SetEraserSelected(bool on)
        {
            if (_eraserBtn != null) _eraserBtn.Selected = on;
            if (!on) SetEraserSizePanelOpen(false);
        }

        /// <summary>Bảng màu đầy đủ: tiêu đề + lưới ô màu tròn (to, đủ cho con trỏ bàn tay dwell), mở cạnh phải hộp bút.</summary>
        void BuildColorPanel(Transform parent)
        {
            _colorPanel = BuildPalettePanel(parent, "ColorPalette", "Bảng màu", "Swatch", _fullSwatches, PickCustom, () => SetColorPanelOpen(false));
        }

        /// <summary>
        /// Bảng MÀU TÔ (riêng với màu bút): tiêu đề "Màu tô", nút "Không màu" (chạm vùng = xóa màu tô), lưới 60 màu như bảng màu
        /// bút. Chọn màu → FillColorSelected, bảng đóng, nút Tô màu mang màu đó.
        /// </summary>
        void BuildFillPanel(Transform parent)
        {
            _fillPanel = BuildPalettePanel(parent, "FillPalette", "Màu tô", "FillSwatch", _fillSwatches, PickFill, () => SetFillPanelOpen(false));
            // "Không màu": chọn rồi chạm vào vùng đã tô → xóa màu cả vùng (nhanh hơn dùng cục tẩy)
            var noSize = new Vector2(300f, 76f);
            _noColorBtn = KidUI.PillButton(_fillPanel, "NoColorButton", "no_color", "Không màu", Color.white, noSize, PickNoColor, 32);
            UIFactory.Place(_noColorBtn.Rect, new Vector2(1f, 1f), new Vector2(-110f, -10f), noSize);
        }

        /// <summary>
        /// Bảng màu đầy đủ dùng chung (màu bút / màu tô): panel section `name`, tiêu đề, nút Đóng, ô tròn `prefix&lt;i&gt;` cho từng
        /// màu GameConfig.FullPalette (xếp lưới bằng LayoutPalette khi mở). Panel tạo ra đang ẨN.
        /// </summary>
        RectTransform BuildPalettePanel(Transform parent, string name, string titleText, string prefix, List<DwellButton> swatches,
            Action<int> onPick, Action onClose)
        {
            swatches.Clear();
            var panel = UIFactory.CreateRoundedPanel(parent, name, UITheme.PanelColor);
            var rt = panel.rectTransform;
            UIFactory.MarkSection(panel, name);
            UIHitTest.Register(rt);
            var title = UIFactory.CreateText(rt, "Title", titleText, 44, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Anchors(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -78f), new Vector2(-28f, -12f));
            var close = KidUI.RoundButton(rt, "CloseButton", "close", KidPalette.TryAgain, 76f, onClose);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-18f, -10f), Vector2.one * 76f);
            var colors = GameConfig.FullPalette;
            for (int i = 0; i < colors.Length; i++)
            {
                int idx = i;
                var b = KidUI.Swatch(rt, prefix + i, colors[i], 96f, () => onPick(idx));
                b.SelectedColor = colors[i];
                b.HoverColor = KidPalette.Lighter(colors[i], 0.15f);
                swatches.Add(b);
            }
            rt.gameObject.SetActive(false);
            return rt;
        }

        public bool FillPanelOpen => _fillPanel != null && _fillPanel.gameObject.activeSelf;

        /// <summary>Mở/đóng bảng màu tô.</summary>
        public void SetFillPanelOpen(bool open)
        {
            if (_fillPanel == null || _fillPanel.gameObject.activeSelf == open) return;
            _fillPanel.gameObject.SetActive(open);
            if (!open) return;
            if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
            if (_colorPanel != null) _colorPanel.gameObject.SetActive(false);
            if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
            if (_stickerPanel != null) _stickerPanel.gameObject.SetActive(false);
            SetEraserSizePanelOpen(false);
            LayoutPalette(_fillPanel, _fillSwatches);
            UITween.PopIn(_fillPanel, 0f, UITween.Fast);
        }

        void PickFill(int idx)
        {
            _noColor = false;
            if (_noColorBtn != null) _noColorBtn.Selected = false;
            for (int i = 0; i < _fillSwatches.Count; i++) _fillSwatches[i].Selected = i == idx;
            Color c = GameConfig.FullPalette[idx];
            SetFillColor(c);
            if (_fillBtn != null) UITween.Bounce(_fillBtn.transform, 0.12f);
            SetFillPanelOpen(false);
            FillColorSelected?.Invoke(c);
        }

        /// <summary>Mở/đóng bảng màu đầy đủ (chụp ảnh màn hình, test).</summary>
        public void SetColorPanelOpen(bool open)
        {
            if (_colorPanel != null && _colorPanel.gameObject.activeSelf != open) ToggleColorPanel();
        }

        void ToggleColorPanel()
        {
            if (_colorPanel == null) return;
            bool open = !_colorPanel.gameObject.activeSelf;
            _colorPanel.gameObject.SetActive(open);
            if (open)
            {
                if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
                if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
                if (_fillPanel != null) _fillPanel.gameObject.SetActive(false);
                if (_stickerPanel != null) _stickerPanel.gameObject.SetActive(false);
                LayoutColorPanel();
                UITween.PopIn(_colorPanel, 0f, UITween.Fast);
            }
        }

        /// <summary>Ô "Không màu" (bảng màu tô): nút Tô màu chuyển xám nhạt; FreeDrawMode bật chế độ tô-xóa.</summary>
        void PickNoColor()
        {
            _noColor = true;
            for (int i = 0; i < _fillSwatches.Count; i++) _fillSwatches[i].Selected = false;
            if (_noColorBtn != null) _noColorBtn.Selected = true;
            SetFillColor(_fillColor);
            SetFillPanelOpen(false);
            NoColorSelected?.Invoke();
        }

        /// <summary>Bỏ "Không màu" (tắt chế độ tô / chọn màu tô khác).</summary>
        public void ClearNoColor()
        {
            if (!_noColor) return;
            _noColor = false;
            if (_noColorBtn != null) _noColorBtn.Selected = false;
            SetFillColor(_fillColor);
        }

        void PickCustom(int idx)
        {
            _customIndex = idx;
            _colorIndex = -1;
            for (int i = 0; i < _swatches.Count; i++) _swatches[i].Selected = false;
            for (int i = 0; i < _fullSwatches.Count; i++) _fullSwatches[i].Selected = i == idx;
            Color c = GameConfig.FullPalette[idx];
            if (_paletteBtn != null)
            {
                // Nút "Bảng màu" mang màu vừa chọn (bé thấy đang vẽ màu gì) + nhô lên như bút đang chọn
                _paletteBtn.NormalColor = _paletteBtn.SelectedColor = c;
                _paletteBtn.Selected = true;
                UITween.Bounce(_paletteBtn.transform, 0.1f);
            }
            _colorPanel.gameObject.SetActive(false);
            _lastParentSize = Vector2.zero;
            CustomColorSelected?.Invoke(c);
        }

        void LayoutColorPanel() => LayoutPalette(_colorPanel, _fullSwatches);

        /// <summary>Lưới GameConfig.FullPaletteColumns cột; ô co lại cho vừa bề ngang còn lại (tối thiểu 72 đơn vị).</summary>
        void LayoutPalette(RectTransform panelRt, List<DwellButton> swatches)
        {
            if (panelRt == null || _parent == null) return;
            int cols = GameConfig.FullPaletteColumns, rows = Mathf.CeilToInt(swatches.Count / (float)cols);
            float left = _panel.sizeDelta.x + 24f, pad = 24f, gap = 12f, head = 84f;
            float availW = _parent.rect.width - left - 20f - 2 * pad - (cols - 1) * gap;
            float availH = _parent.rect.height - 40f - head - 2 * pad - (rows - 1) * gap;
            float cell = Mathf.Clamp(Mathf.Min(availW / cols, availH / rows), 72f, Mathf.Max(110f, UIMetrics.MinTouch));
            var size = new Vector2(cols * cell + (cols - 1) * gap + 2 * pad, head + rows * cell + (rows - 1) * gap + 2 * pad);
            UIFactory.PlaceNow(panelRt, new Vector2(0f, 1f), new Vector2(left, -20f), size);
            for (int i = 0; i < swatches.Count; i++)
            {
                var rt = swatches[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(pad + (i % cols) * (cell + gap), -head - pad - (i / cols) * (cell + gap));
                rt.sizeDelta = new Vector2(cell, cell);
            }
        }

        /// <summary>Một cây bút sáp (thân thang xám × màu bút), bấm để chọn màu.</summary>
        void BuildCrayon(int i)
        {
            int idx = i;
            Color c = GameConfig.Palette[i];
            var b = UIFactory.CreateButton(_panel, "Crayon" + i, "", new Vector2(200, 70), () =>
            {
                SetSelectedColor(idx);
                ColorSelected?.Invoke(idx);
            });
            if (UIFactory.IsNew(b))
            {
                b.Background.sprite = KidArt.Get("Crayon");
                b.Background.type = Image.Type.Sliced;
                b.HoverScale = 1.04f;
            }
            // Màu bút = logic (GameConfig.Palette) → luôn đặt
            b.NormalColor = b.SelectedColor = c;
            b.HoverColor = KidPalette.Lighter(c, 0.2f);
            _swatches.Add(b);
        }

        /// <summary>Thêm/gắn nút theo id: Menu/More/Undo/Clear trong hộp bút, còn lại vào ngăn "…".</summary>
        public DwellButton AddButton(string id, string icon, string caption, Action onClick)
        {
            bool inBox = BoxIds.Contains(id);
            var existing = inBox ? FindChild(_panel, id) : _items.Find(x => x != null && x.name == id);
            if (existing != null)
            {
                if (onClick != null) existing.SetOnClick(onClick);
                return existing;
            }
            var parent = inBox || _drawer == null ? _panel : _drawer;
            var b = inBox ? KidUI.RoundButton(parent, id, icon, KidPalette.Blue, 110f, onClick)
                          : UIFactory.CreateIconButton(parent, id, icon, caption, Vector2.one * 130f, onClick);
            if (!inBox) _items.Add(b);
            _lastParentSize = Vector2.zero;   // buộc xếp lại
            return b;
        }

        static DwellButton FindChild(Transform parent, string name)
        {
            var t = parent != null ? parent.Find(name) : null;
            return t != null ? t.GetComponent<DwellButton>() : null;
        }

        /// <summary>Nút "Menu" (đã có sẵn trong hộp bút) — giữ API cũ.</summary>
        public void AddMenuButton() => AddButton("Menu", "home", "", () => MenuClicked?.Invoke());

        void ToggleDrawer()
        {
            bool open = !_drawer.gameObject.activeSelf;
            _drawer.gameObject.SetActive(open);
            if (open)
            {
                HidePalettes();
                if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
                LayoutDrawer();
                UITween.PopIn(_drawer, 0f, UITween.Fast);
            }
            if (_moreBtn != null) _moreBtn.Selected = open;
        }

        /// <summary>Ngăn "…", Bảng màu hoặc Ảnh nền đang mở (các bảng đóng khi chạm ra ngoài).</summary>
        public bool AnyPopupOpen =>
            _drawer != null && _drawer.gameObject.activeSelf || _colorPanel != null && _colorPanel.gameObject.activeSelf
            || _bgPanel != null && _bgPanel.gameObject.activeSelf || FillPanelOpen || StickerPanelOpen;

        /// <summary>Ẩn bảng màu bút, bảng màu tô và bảng nhãn dán.</summary>
        void HidePalettes()
        {
            if (_colorPanel != null) _colorPanel.gameObject.SetActive(false);
            if (_fillPanel != null) _fillPanel.gameObject.SetActive(false);
            if (_stickerPanel != null) _stickerPanel.gameObject.SetActive(false);
        }

        /// <summary>Đóng mọi bảng bật lên (ngăn "…", Bảng màu, Ảnh nền, cỡ tẩy).</summary>
        public void CloseAllPopups()
        {
            if (_drawer != null && _drawer.gameObject.activeSelf) ToggleDrawer();
            HidePalettes();
            if (_bgPanel != null) _bgPanel.gameObject.SetActive(false);
            SetEraserSizePanelOpen(false);
        }

        /// <summary>Chạm chuột/ngón tay hoặc bắt đầu chụm tay lên Backdrop (ngoài mọi bảng) → đóng các bảng.</summary>
        void UpdateOutsideClose()
        {
            if (_backdrop == null) return;
            bool any = AnyPopupOpen;
            if (_backdrop.gameObject.activeSelf != any) _backdrop.gameObject.SetActive(any);
            var hand = HandInput.Instance;
            var gesture = hand != null ? hand.Gesture : GestureType.None;
            if (any && Application.isPlaying)
            {
                bool outside = InputCompat.PointerDown && UIRaycast.Top(InputCompat.PointerPosition) == _backdrop.gameObject;
                if (!outside && gesture == GestureType.Draw && _lastHandGesture != GestureType.Draw)
                    outside = UIRaycast.Top(hand.ScreenPosition) == _backdrop.gameObject;
                if (outside) CloseAllPopups();
            }
            _lastHandGesture = gesture;
        }

        void Update()
        {
            UpdateOutsideClose();
            if (_parent == null || _panel == null || !autoLayout) return;
            if (_parent.rect.size != _lastParentSize) Relayout();
        }

        /// <summary>
        /// Hộp bút dọc bên trái cao gần hết màn hình: hàng trên (Menu, …), bút sáp chia đều phần giữa (cao 56–84 đơn vị),
        /// hàng dưới (Hoàn tác, Xóa hết). Bút đang chọn lệch phải 34 đơn vị (nhô ra khỏi hộp).
        /// </summary>
        public void Relayout()
        {
            _lastParentSize = _parent.rect.size;
            Vector2 avail = _lastParentSize;
            if (avail.x < 10 || avail.y < 10 || !autoLayout) return;
            float btn = Mathf.Max(104f, UIMetrics.MinTouch);
            float pad = 16f, gap = 12f;
            float w = btn * 2f + gap + pad * 2f;
            float h = avail.y - 24f;
            UIFactory.PlaceNow(_panel, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(w, h));
            PlaceTL(_menuBtn, new Vector2(pad, -pad), btn);
            PlaceTL(_moreBtn, new Vector2(pad + btn + gap, -pad), btn);
            PlaceBL(_undoBtn, new Vector2(pad, pad + 8f), btn);
            PlaceBL(_clearBtn, new Vector2(pad + btn + gap, pad + 8f), btn);
            // Trên Hoàn tác/Xóa hết: hàng Tô màu + Cục tẩy, trên nữa Bảng màu (giữa). Prefab cũ thiếu nút → dồn lại.
            float row1 = pad + 8f + btn + gap, row2 = row1 + btn + gap;
            int extraRows = 0;
            if (_fillBtn != null && _eraserBtn != null)
            {
                PlaceBL(_fillBtn, new Vector2(pad, row1), btn);
                PlaceBL(_eraserBtn, new Vector2(pad + btn + gap, row1), btn);
                PlaceBL(_paletteBtn, new Vector2((w - btn) * 0.5f, row2), btn);
                extraRows = 2;
            }
            else if (_eraserBtn != null)
            {
                PlaceBL(_paletteBtn, new Vector2(pad, row1), btn);
                PlaceBL(_eraserBtn, new Vector2(pad + btn + gap, row1), btn);
                extraRows = 1;
            }
            else { PlaceBL(_paletteBtn, new Vector2((w - btn) * 0.5f, row1), btn); extraRows = 1; }
            int n = _swatches.Count;
            float top = pad + btn + gap * 1.5f, bottom = pad + 8f + btn + gap * 1.5f + extraRows * (btn + gap);
            float slot = n > 0 ? (h - top - bottom) / n : 0f;
            float ch = Mathf.Clamp(slot - 6f, 48f, 84f);
            for (int i = 0; i < n; i++)
            {
                var rt = _swatches[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                bool sel = i == _colorIndex;
                rt.sizeDelta = new Vector2(w - pad * 1.2f, ch);
                rt.anchoredPosition = new Vector2(pad * 0.4f + (sel ? 34f : 0f), -top - i * slot - (slot - ch) * 0.5f);
            }
            if (_drawer != null && _drawer.gameObject.activeSelf) LayoutDrawer();
            if (_colorPanel != null && _colorPanel.gameObject.activeSelf) LayoutColorPanel();
            if (FillPanelOpen) LayoutPalette(_fillPanel, _fillSwatches);
            if (StickerPanelOpen) LayoutGridPanel(_stickerPanel, StickerGridItems());
            if (_bgPanel != null && _bgPanel.gameObject.activeSelf) LayoutBackgroundPanel();
            if (EraserSizePanelOpen) LayoutEraserSizePanel();
        }

        static void PlaceTL(DwellButton b, Vector2 pos, float size)
        {
            if (b == null) return;
            UIFactory.PlaceNow(b.Rect, new Vector2(0f, 1f), pos, Vector2.one * size);
        }

        static void PlaceBL(DwellButton b, Vector2 pos, float size)
        {
            if (b == null) return;
            UIFactory.PlaceNow(b.Rect, new Vector2(0f, 0f), pos, Vector2.one * size);
        }

        /// <summary>Ngăn "…": lưới 2 cột nút biểu tượng + chữ, mở cạnh phải hộp bút.</summary>
        void LayoutDrawer()
        {
            _items.RemoveAll(x => x == null);
            var shown = _items.FindAll(x => x.gameObject.activeSelf);
            float cell = Mathf.Max(130f, UIMetrics.MinTouch * 1.15f), gap = 14f, pad = 20f;
            int cols = 2, rows = Mathf.CeilToInt(shown.Count / (float)cols);
            var size = new Vector2(cols * cell + (cols - 1) * gap + 2 * pad, rows * cell + (rows - 1) * gap + 2 * pad);
            UIFactory.PlaceNow(_drawer, new Vector2(0f, 1f), new Vector2(_panel.sizeDelta.x + 24f, -20f), size);
            for (int i = 0; i < shown.Count; i++)
            {
                var rt = shown[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(pad + (i % cols) * (cell + gap), -pad - (i / cols) * (cell + gap));
                rt.sizeDelta = new Vector2(cell, cell);
            }
        }

        public void SetSelectedColor(int idx)
        {
            _colorIndex = idx;
            _customIndex = -1;
            for (int i = 0; i < _swatches.Count; i++) _swatches[i].Selected = i == idx;
            for (int i = 0; i < _fullSwatches.Count; i++) _fullSwatches[i].Selected = false;
            if (_paletteBtn != null)
            {
                _paletteBtn.NormalColor = _paletteBtn.SelectedColor = KidPalette.Pink;
                _paletteBtn.Selected = false;
            }
            _lastParentSize = Vector2.zero;   // bút đang chọn nhô ra → xếp lại
            if (Application.isPlaying && idx < _swatches.Count) UITween.Bounce(_swatches[idx].transform, 0.08f);
        }

        public void SetSelectedWidth(int idx)
        {
            _widthIndex = idx;
            _widthBtn.SetLabel(GameConfig.BrushWidthNames[idx]);
        }

        public void SetSelectedHold(float seconds)
        {
            _hold = seconds;
            _holdBtn.SetLabel(seconds.ToString("0.#") + "s");
        }

        public void SetVisible(bool v)
        {
            _panel.gameObject.SetActive(v);
            if (!v && _drawer != null) _drawer.gameObject.SetActive(false);
            if (!v && _colorPanel != null) _colorPanel.gameObject.SetActive(false);
            if (!v && _fillPanel != null) _fillPanel.gameObject.SetActive(false);
            if (!v && _stickerPanel != null) _stickerPanel.gameObject.SetActive(false);
            if (!v && _bgPanel != null) _bgPanel.gameObject.SetActive(false);
            if (!v && _eraserSizePanel != null) _eraserSizePanel.gameObject.SetActive(false);
            if (!v && _backdrop != null) _backdrop.gameObject.SetActive(false);
            if (v) Relayout();
        }
    }
}
