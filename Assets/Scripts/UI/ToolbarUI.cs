using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Thanh công cụ chế độ Tự do dạng HỘP BÚT MÀU bên trái:
    /// - Trên cùng: Về nhà (Menu) + "…" (ngăn công cụ phụ).
    /// - Giữa: các cây bút sáp thật to (GameConfig.Palette); bút đang chọn NHÔ ra bên phải.
    /// - Dưới: Hoàn tác và Xóa hết (giữ 1 giây — thao tác nguy hiểm) — hai nút tròn lớn.
    /// - Ngăn "…" (popup bên phải hộp): Độ dày · Lưu ảnh · Thời gian giữ · Tự nhận · Loại · Dạy mẫu · AI đoán · 2 tay.
    /// Ít lựa chọn trên màn hình cho trẻ, công cụ nâng cao vẫn đủ. Mọi nút dựng sẵn trong Build (có trong prefab);
    /// FreeDrawMode chỉ gắn hành động qua AddButton (cùng id → dùng lại). [ExecuteAlways]: tự xếp lại theo chiều cao màn
    /// hình (bút co lại khi màn thấp); tắt "Auto Layout" để tự xếp tay.
    /// </summary>
    [ExecuteAlways]
    public class ToolbarUI : MonoBehaviour
    {
        public event Action<int> ColorSelected;
        public event Action<int> WidthSelected;
        public event Action<float> HoldSelected;
        public event Action UndoClicked, ClearClicked, SaveClicked, MenuClicked;

        /// <summary>Nút nằm thẳng trong hộp bút (còn lại vào ngăn "…").</summary>
        static readonly HashSet<string> BoxIds = new HashSet<string> { "Menu", "More", "Undo", "Clear" };

        [SerializeField] RectTransform _parent, _panel, _drawer;
        [SerializeField] List<DwellButton> _items = new List<DwellButton>();      // công cụ trong ngăn "…"
        [SerializeField] List<DwellButton> _swatches = new List<DwellButton>();   // bút sáp
        [SerializeField] DwellButton _menuBtn, _moreBtn, _undoBtn, _clearBtn, _widthBtn, _holdBtn;
        [SerializeField] bool autoLayout = true;
        int _widthIndex, _colorIndex;
        float _hold;
        Vector2 _lastParentSize;

        public RectTransform Panel => _panel;
        public bool Vertical => true;

        public void Build(Transform parent)
        {
            _items.Clear();
            _swatches.Clear();
            _parent = (RectTransform)parent;
            var bg = UIFactory.CreateRoundedPanel(parent, "Toolbar", UITheme.PanelColor);
            _panel = bg.rectTransform;
            UIHitTest.Register(_panel);

            _menuBtn = AddButton("Menu", "home", "", () => MenuClicked?.Invoke());
            _moreBtn = AddButton("More", "more", "", ToggleDrawer);
            if (UIFactory.IsNew(_moreBtn)) _moreBtn.NormalColor = KidPalette.Purple;
            for (int i = 0; i < GameConfig.Palette.Length; i++) BuildCrayon(i);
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
                LayoutDrawer();
                UITween.PopIn(_drawer, 0f, UITween.Fast);
            }
            if (_moreBtn != null) _moreBtn.Selected = open;
        }

        void Update()
        {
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
            int n = _swatches.Count;
            float top = pad + btn + gap * 1.5f, bottom = pad + 8f + btn + gap * 1.5f;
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
            for (int i = 0; i < _swatches.Count; i++) _swatches[i].Selected = i == idx;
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
            if (v) Relayout();
        }
    }
}
