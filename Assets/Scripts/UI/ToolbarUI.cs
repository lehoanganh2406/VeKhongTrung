using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Thanh công cụ cạnh trái của chế độ Tự do:
    /// 5 màu, 3 độ dày, thời gian giữ để nắn hình, Hoàn tác, Xóa hết, Lưu ảnh, Menu.
    /// Panel được đăng ký với UIHitTest để không vẽ khi con trỏ nằm trên nó.
    /// </summary>
    public class ToolbarUI : MonoBehaviour
    {
        const float Width = 250f, Pad = 14f, Gap = 10f;

        public event Action<int> ColorSelected;
        public event Action<int> WidthSelected;
        public event Action<float> HoldSelected;
        public event Action UndoClicked, ClearClicked, SaveClicked, MenuClicked;

        RectTransform _panel;
        float _y;
        readonly List<DwellButton> _colorButtons = new List<DwellButton>();
        readonly List<DwellButton> _widthButtons = new List<DwellButton>();
        readonly List<DwellButton> _holdButtons = new List<DwellButton>();

        public RectTransform Panel => _panel;

        public void Build(Canvas canvas)
        {
            var bg = UIFactory.CreatePanel(canvas.transform, "Toolbar", UITheme.PanelColor);
            _panel = bg.rectTransform;
            _y = -Pad;

            Header("Màu");
            for (int row = 0; row < 2; row++)
            {
                int start = row * 3, count = Mathf.Min(3, GameConfig.Palette.Length - start);
                Row(count, 62f, i => CreateColorButton(start + i));
            }

            Header("Độ dày");
            Row(GameConfig.BrushWidths.Length, 58f, i =>
            {
                int idx = i;
                var b = UIFactory.CreateButton(_panel, "Width" + i, GameConfig.BrushWidthNames[i], Vector2.zero,
                    () => { SetSelectedWidth(idx); WidthSelected?.Invoke(idx); }, GameConfig.FontSizeSmall);
                _widthButtons.Add(b);
                return b;
            });

            Header("Giữ yên để nắn hình");
            Row(GameConfig.HoldDurationOptions.Length, 58f, i =>
            {
                float v = GameConfig.HoldDurationOptions[i];
                var b = UIFactory.CreateButton(_panel, "Hold" + i, v.ToString("0.#") + "s", Vector2.zero,
                    () => { SetSelectedHold(v); HoldSelected?.Invoke(v); }, GameConfig.FontSizeSmall);
                _holdButtons.Add(b);
                return b;
            });

            _y -= Gap;
            Row(1, 64f, _ => UIFactory.CreateButton(_panel, "Undo", "Hoàn tác", Vector2.zero, () => UndoClicked?.Invoke()));
            Row(1, 64f, _ => UIFactory.CreateButton(_panel, "Clear", "Xóa hết", Vector2.zero, () => ClearClicked?.Invoke()));
            Row(1, 64f, _ => UIFactory.CreateButton(_panel, "Save", "Lưu ảnh", Vector2.zero, () => SaveClicked?.Invoke()));
            Row(1, 64f, _ => UIFactory.CreateButton(_panel, "Menu", "Menu", Vector2.zero, () => MenuClicked?.Invoke()));

            float height = -_y + Pad - Gap;
            UIFactory.Place(_panel, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(Width, height));
            UIHitTest.Register(_panel);
        }

        DwellButton CreateColorButton(int idx)
        {
            Color c = GameConfig.Palette[idx];
            var b = UIFactory.CreateButton(_panel, "Color" + idx, "", Vector2.zero,
                () => { SetSelectedColor(idx); ColorSelected?.Invoke(idx); });
            b.NormalColor = b.SelectedColor = c;
            b.HoverColor = Color.Lerp(c, Color.white, 0.35f);
            var outline = b.Background.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(4, -4);
            outline.enabled = false;
            _colorButtons.Add(b);
            return b;
        }

        void Header(string text)
        {
            var t = UIFactory.CreateText(_panel, "H_" + text, text, GameConfig.FontSizeSmall, UITheme.TextDim, TextAnchor.LowerLeft);
            UIFactory.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, _y), new Vector2(Width - 2 * Pad, 34f));
            t.rectTransform.pivot = new Vector2(0.5f, 1f);
            _y -= 38f;
        }

        /// <summary>Xếp `count` nút trên một hàng, chia đều chiều rộng panel.</summary>
        void Row(int count, float height, Func<int, DwellButton> create)
        {
            float inner = Width - 2 * Pad;
            float w = (inner - Gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                var b = create(i);
                var rt = b.Rect;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(Pad + i * (w + Gap), _y);
                rt.sizeDelta = new Vector2(w, height);
            }
            _y -= height + Gap;
        }

        public void SetSelectedColor(int idx)
        {
            for (int i = 0; i < _colorButtons.Count; i++)
            {
                var o = _colorButtons[i].Background.GetComponent<Outline>();
                if (o != null) o.enabled = i == idx;
            }
        }

        public void SetSelectedWidth(int idx)
        {
            for (int i = 0; i < _widthButtons.Count; i++) _widthButtons[i].Selected = i == idx;
        }

        public void SetSelectedHold(float seconds)
        {
            for (int i = 0; i < _holdButtons.Count; i++)
                _holdButtons[i].Selected = Mathf.Approximately(GameConfig.HoldDurationOptions[i], seconds);
        }

        public void SetVisible(bool v) => _panel.gameObject.SetActive(v);
    }
}
