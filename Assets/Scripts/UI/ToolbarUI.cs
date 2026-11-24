using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Thanh công cụ chế độ Tự do, dùng nút biểu tượng (vẽ bằng code).
    ///
    /// Bố cục tự thích ứng: cạnh nút = max(ToolbarButtonSize, ~9 mm). Thử xếp DỌC ở mép trái và
    /// NGANG ở mép dưới; mỗi kiểu tự chia nhiều cột/hàng nếu không đủ chỗ; chọn kiểu chiếm ít diện tích
    /// vùng vẽ nhất. Tự xếp lại khi kích thước màn hình / safe area thay đổi.
    /// Bảng màu là popup mở cạnh nút "Màu" (prefab riêng Sections/PalettePopup).
    /// Mọi nút (kể cả Tự nhận / Loại / Dạy mẫu / AI đoán / Menu) được dựng sẵn trong Build để có trong prefab;
    /// FreeDrawMode chỉ gắn hành động qua AddButton (cùng id → dùng lại nút có sẵn).
    /// [ExecuteAlways]: trong Editor tự xếp lại khi đổi tỉ lệ khung hình; tắt "Auto Layout" để tự xếp tay.
    /// </summary>
    [ExecuteAlways]
    public class ToolbarUI : MonoBehaviour
    {
        public event Action<int> ColorSelected;
        public event Action<int> WidthSelected;
        public event Action<float> HoldSelected;
        public event Action UndoClicked, ClearClicked, SaveClicked, MenuClicked;

        [SerializeField] RectTransform _parent, _panel, _palettePopup;
        [SerializeField] List<DwellButton> _items = new List<DwellButton>();
        [SerializeField] List<DwellButton> _swatches = new List<DwellButton>();
        [SerializeField] DwellButton _colorBtn, _widthBtn, _holdBtn;
        [SerializeField] bool autoLayout = true;
        int _widthIndex, _colorIndex;
        float _hold;
        Vector2 _lastParentSize;
        bool _vertical = true;

        public RectTransform Panel => _panel;
        public bool Vertical => _vertical;

        public void Build(Transform parent)
        {
            _items.Clear();
            _swatches.Clear();
            _parent = (RectTransform)parent;
            var bg = UIFactory.CreateRoundedPanel(parent, "Toolbar", UITheme.PanelColor);
            _panel = bg.rectTransform;
            UIHitTest.Register(_panel);

            _colorBtn = AddButton("Color", "palette", "Màu", TogglePalette);
            _colorBtn.TintBackground = false;
            var ctg = _colorBtn.Label != null ? _colorBtn.Label.GetComponent<ThemedGraphic>() : null;
            if (ctg != null && UIFactory.IsNew(_colorBtn)) ctg.color = ThemeColor.None;   // màu chữ theo màu bút đang chọn
            _widthBtn = AddButton("Width", "width", GameConfig.BrushWidthNames[GameConfig.DefaultWidthIndex], () =>
            {
                SetSelectedWidth((_widthIndex + 1) % GameConfig.BrushWidths.Length);
                WidthSelected?.Invoke(_widthIndex);
            });
            AddButton("Undo", "undo", "Hoàn tác", () => UndoClicked?.Invoke());
            AddButton("Clear", "trash", "Xóa hết", () => ClearClicked?.Invoke());
            AddButton("Save", "camera", "Lưu ảnh", () => SaveClicked?.Invoke());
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
            AddMenuButton();
            BuildPalette(parent);
        }

        /// <summary>Thêm nút vào thanh (gọi Relayout() sau khi thêm xong).</summary>
        public DwellButton AddButton(string id, string icon, string caption, Action onClick)
        {
            // Đã có nút cùng id (dựng sẵn trong Build) → chỉ gắn hành động
            var existing = _items.Find(x => x != null && x.name == id);
            if (existing != null)
            {
                if (onClick != null) existing.SetOnClick(onClick);
                return existing;
            }
            var b = UIFactory.CreateIconButton(_panel, id, icon, caption, Vector2.one * 96f, onClick);
            _items.Add(b);
            _lastParentSize = Vector2.zero;   // buộc xếp lại
            return b;
        }

        /// <summary>Nút "Menu" luôn ở cuối thanh.</summary>
        public void AddMenuButton() => AddButton("Menu", "home", "Menu", () => MenuClicked?.Invoke());

        void BuildPalette(Transform parent)
        {
            var bg = UIFactory.CreateRoundedPanel(parent, "PalettePopup", UITheme.PanelColor);
            _palettePopup = bg.rectTransform;
            UIFactory.MarkSection(bg, "PalettePopup");
            UIHitTest.Register(_palettePopup);
            for (int i = 0; i < GameConfig.Palette.Length; i++)
            {
                int idx = i;
                Color c = GameConfig.Palette[i];
                var b = UIFactory.CreateButton(_palettePopup, "Swatch" + i, "", Vector2.one * 96f, () =>
                {
                    SetSelectedColor(idx);
                    ColorSelected?.Invoke(idx);
                    _palettePopup.gameObject.SetActive(false);
                });
                // Màu ô = màu bút (logic, GameConfig.Palette) → luôn đặt
                b.NormalColor = b.SelectedColor = c;
                b.HoverColor = Color.Lerp(c, Color.white, 0.35f);
                if (b.Background.GetComponent<Outline>() == null)
                {
                    var o = b.Background.gameObject.AddComponent<Outline>();
                    o.effectColor = Color.white;
                    o.effectDistance = new Vector2(5, -5);
                    o.enabled = false;
                }
                _swatches.Add(b);
            }
            _palettePopup.gameObject.SetActive(false);
        }

        void TogglePalette()
        {
            _palettePopup.gameObject.SetActive(!_palettePopup.gameObject.activeSelf);
            if (_palettePopup.gameObject.activeSelf) LayoutPalette();
        }

        void Update()
        {
            if (_parent == null || _panel == null || !autoLayout) return;
            if (_parent.rect.size != _lastParentSize) Relayout();
        }

        /// <summary>
        /// Chọn bố cục: với mỗi hướng tính số hàng/cột cần thiết để chứa hết nút trong không gian có sẵn,
        /// rồi so sánh tỉ lệ diện tích bị chiếm (bề dày thanh / kích thước màn hình theo chiều vuông góc).
        /// </summary>
        public void Relayout()
        {
            _lastParentSize = _parent.rect.size;
            Vector2 avail = _lastParentSize;
            _items.RemoveAll(x => x == null);
            if (avail.x < 10 || avail.y < 10 || _items.Count == 0 || !autoLayout) return;
            float size = Mathf.Max(GameConfig.ToolbarButtonSize, UIMetrics.MinTouch);
            float gap = size * 0.12f, pad = gap;
            int n = _items.Count;

            int rowsFitV = Mathf.Max(1, Mathf.FloorToInt((avail.y - 2 * pad + gap) / (size + gap)));
            int colsV = Mathf.CeilToInt(n / (float)rowsFitV);
            float lostV = (colsV * (size + gap) + pad) / avail.x;

            int colsFitH = Mathf.Max(1, Mathf.FloorToInt((avail.x * 0.92f - 2 * pad + gap) / (size + gap)));
            int rowsH = Mathf.CeilToInt(n / (float)colsFitH);
            float lostH = (rowsH * (size + gap) + pad) / avail.y;

            _vertical = lostV <= lostH * 1.05f;
            int cols, rows;
            if (_vertical) { rows = Mathf.CeilToInt(n / (float)colsV); cols = colsV; }
            else { cols = Mathf.CeilToInt(n / (float)rowsH); rows = rowsH; }

            Vector2 panelSize = new Vector2(cols * size + (cols - 1) * gap + 2 * pad, rows * size + (rows - 1) * gap + 2 * pad);
            if (_vertical) UIFactory.PlaceNow(_panel, new Vector2(0f, 0.5f), new Vector2(8f, 0f), panelSize);
            else UIFactory.PlaceNow(_panel, new Vector2(0.5f, 0f), new Vector2(0f, 8f), panelSize);

            for (int i = 0; i < n; i++)
            {
                // Dọc: điền theo cột (trên→dưới); ngang: điền theo hàng (trái→phải)
                int r = _vertical ? i % rows : i / cols;
                int c = _vertical ? i / rows : i % cols;
                var rt = _items[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(pad + c * (size + gap), -pad - r * (size + gap));
                rt.sizeDelta = new Vector2(size, size);
            }
            if (_palettePopup.gameObject.activeSelf) LayoutPalette();
        }

        /// <summary>Popup bảng màu: cạnh phải thanh dọc, hoặc phía trên thanh ngang.</summary>
        void LayoutPalette()
        {
            float size = Mathf.Max(GameConfig.ToolbarButtonSize, UIMetrics.MinTouch);
            float gap = size * 0.15f;
            int n = _swatches.Count;
            Vector2 popup = _vertical
                ? new Vector2(size + 2 * gap, n * size + (n + 1) * gap)
                : new Vector2(n * size + (n + 1) * gap, size + 2 * gap);
            if (_vertical)
                UIFactory.PlaceNow(_palettePopup, new Vector2(0f, 0.5f), new Vector2(_panel.sizeDelta.x + 20f, 0f), popup);
            else
                UIFactory.PlaceNow(_palettePopup, new Vector2(0.5f, 0f), new Vector2(0f, _panel.sizeDelta.y + 20f), popup);
            for (int i = 0; i < n; i++)
            {
                var rt = _swatches[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = _vertical
                    ? new Vector2(gap, -gap - i * (size + gap))
                    : new Vector2(gap + i * (size + gap), -gap);
                rt.sizeDelta = new Vector2(size, size);
            }
        }

        public void SetSelectedColor(int idx)
        {
            _colorIndex = idx;
            for (int i = 0; i < _swatches.Count; i++)
            {
                var o = _swatches[i].Background.GetComponent<Outline>();
                if (o != null) o.enabled = i == idx;
            }
            // Nút "Màu" mang màu đang chọn
            Color c = GameConfig.Palette[idx];
            _colorBtn.Background.color = Color.Lerp(c, Color.black, 0.15f);
            if (_colorBtn.Icon != null) _colorBtn.Icon.color = c.grayscale > 0.7f ? new Color(0.2f, 0.2f, 0.3f) : Color.white;
            _colorBtn.Label.color = _colorBtn.Icon != null ? _colorBtn.Icon.color : Color.white;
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
            if (!v) _palettePopup.gameObject.SetActive(false);
            if (v) Relayout();
        }
    }
}
