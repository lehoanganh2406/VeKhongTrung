using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Recognition;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Lưới chọn ký tự / hình (cuộn được): chữ in hoa, chữ thường (gồm tiếng Việt), chữ số, hình.
    /// Ký tự hiện bằng chữ; hình hiện bằng biểu tượng vẽ từ nét chuẩn.
    /// </summary>
    public class GlyphPicker : MonoBehaviour
    {
        ScrollArea _scroll;
        readonly List<DwellButton> _buttons = new List<DwellButton>();
        readonly List<string> _ids = new List<string>();
        public string SelectedId { get; private set; }
        public event Action<string> Picked;
        Vector2 _lastSize;

        public static GlyphPicker Create(RectTransform area, Func<Glyph, bool> filter = null)
        {
            var picker = UIFactory.GetOrAdd<GlyphPicker>(area.gameObject);
            picker._buttons.Clear();
            picker._ids.Clear();
            picker._scroll = ScrollArea.Create(area, "GlyphScroll");
            UIFactory.Stretch(picker._scroll.Viewport);
            foreach (var g in StrokeFont.All)
            {
                if (filter != null && !filter(g)) continue;
                string id = g.Id;
                DwellButton b;
                if (g.IsText)
                {
                    b = UIFactory.CreateButton(picker._scroll.Content, "Glyph_" + UIFactory.SafeName(id), g.Symbol, Vector2.one * 90, null, 40);
                }
                else
                {
                    b = UIFactory.CreateButton(picker._scroll.Content, "Glyph_" + UIFactory.SafeName(id), "", Vector2.one * 90, null);
                    var img = UIFactory.CreateImage(b.Rect, "Icon", Color.white, IconFactory.FromStrokes("glyph_" + id, g.Strokes));
                    if (UIFactory.IsNew(img)) img.preserveAspect = true;
                    UIFactory.Stretch(img.rectTransform, new Vector2(8, 8), new Vector2(-8, -8));
                }
                b.ClipRect = picker._scroll.Viewport;
                b.SetOnClick(() => picker.Select(id));
                picker._buttons.Add(b);
                picker._ids.Add(id);
            }
            return picker;
        }

        public void Select(string id)
        {
            SelectedId = id;
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Selected = _ids[i] == id;
            Picked?.Invoke(id);
        }

        void Update()
        {
            if (_scroll == null) return;
            var size = _scroll.Viewport.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _lastSize = size;
            var rts = new List<RectTransform>();
            foreach (var b in _buttons) rts.Add(b.Rect);
            float cell = Mathf.Max(84f, UIMetrics.MinTouch);
            _scroll.LayoutGrid(rts, new Vector2(cell, cell), 10f);
        }
    }
}
