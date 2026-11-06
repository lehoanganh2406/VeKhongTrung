using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Vùng cuộn dọc tự viết (không cần EventSystem):
    /// - Kéo bằng chuột/ngón tay (vượt 20 đơn vị thì coi là kéo, nút bên dưới không bị kích hoạt khi thả).
    /// - Lăn chuột.
    /// - Con trỏ bàn tay (camera) đặt gần mép trên/dưới thì tự cuộn chậm.
    /// Nội dung bị cắt bởi RectMask2D; các nút bên trong nên đặt ClipRect = Viewport.
    /// </summary>
    public class ScrollArea : MonoBehaviour
    {
        [SerializeField] RectTransform _viewport, _content;
        public RectTransform Viewport { get => _viewport; private set => _viewport = value; }
        public RectTransform Content { get => _content; private set => _content = value; }

        float _offset;
        bool _pressInside, _dragging;
        Vector2 _pressPos;
        float _pressOffset;
        readonly Vector3[] _corners = new Vector3[4];

        /// <summary>Tạo vùng cuộn (hoặc dùng lại vùng cùng tên có sẵn trong scene).</summary>
        public static ScrollArea Create(Transform parent, string name)
        {
            var vp = UIFactory.CreateRect(parent, name);
            UIFactory.GetOrAdd<RectMask2D>(vp.gameObject);
            var area = UIFactory.GetOrAdd<ScrollArea>(vp.gameObject);
            area.Viewport = vp;
            area.Content = UIFactory.CreateRect(vp, "Content");
            UIFactory.Layout(area.Content, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            return area;
        }

        public float MaxOffset => Mathf.Max(0f, Content.sizeDelta.y - Viewport.rect.height);

        public void ScrollToTop() => SetOffset(0f);

        void SetOffset(float v)
        {
            _offset = Mathf.Clamp(v, 0f, MaxOffset);
            Content.anchoredPosition = new Vector2(0f, _offset);
        }

        void Update()
        {
            if (Viewport == null) return;
            Vector2 pointer = InputCompat.PointerPosition;
            bool inside = UIHitTest.Contains(Viewport, pointer);
            float scale = UIMetrics.CanvasScale;

            float wheel = InputCompat.ScrollDelta;
            if (inside && Mathf.Abs(wheel) > 0.01f) SetOffset(_offset - wheel * 90f);

            if (InputCompat.PointerDown && inside)
            {
                _pressInside = true;
                _dragging = false;
                _pressPos = pointer;
                _pressOffset = _offset;
            }
            if (_pressInside && InputCompat.PointerHeld)
            {
                float dy = (pointer.y - _pressPos.y) / Mathf.Max(0.01f, scale);
                if (!_dragging && Mathf.Abs(dy) > 20f) _dragging = true;
                if (_dragging)
                {
                    DwellButton.SuppressRelease = true;
                    SetOffset(_pressOffset + dy);
                }
            }
            if (InputCompat.PointerUp || !InputCompat.PointerHeld) _pressInside = false;

            // Con trỏ bàn tay gần mép → tự cuộn
            var hand = HandInput.Instance;
            if (hand != null && hand.SupportsDwell && hand.PointerVisible && UIHitTest.Contains(Viewport, hand.ScreenPosition))
            {
                var c = _corners;
                Viewport.GetWorldCorners(c);
                float h = c[1].y - c[0].y;
                float rel = (hand.ScreenPosition.y - c[0].y) / Mathf.Max(1f, h);
                if (rel > 0.88f) SetOffset(_offset - 500f * Time.unscaledDeltaTime);
                else if (rel < 0.12f) SetOffset(_offset + 500f * Time.unscaledDeltaTime);
            }
        }

        void LateUpdate()
        {
            // Sau khi các nút đã xử lý cú thả của lần kéo → cho phép bấm lại
            if (!InputCompat.PointerHeld) DwellButton.SuppressRelease = false;
            if (_offset > MaxOffset) SetOffset(_offset);
        }

        /// <summary>
        /// Xếp các ô thành lưới trong Content: số cột = vừa chiều rộng viewport. Trả về chiều cao nội dung.
        /// </summary>
        public float LayoutGrid(IList<RectTransform> items, Vector2 cell, float gap)
        {
            float width = Viewport.rect.width;
            int cols = Mathf.Max(1, Mathf.FloorToInt((width + gap) / (cell.x + gap)));
            float used = cols * cell.x + (cols - 1) * gap;
            float x0 = (width - used) * 0.5f;
            for (int i = 0; i < items.Count; i++)
            {
                int r = i / cols, c = i % cols;
                var rt = items[i];
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x0 + c * (cell.x + gap), -gap - r * (cell.y + gap));
                rt.sizeDelta = cell;
            }
            int rows = Mathf.CeilToInt(items.Count / (float)cols);
            float h = rows * (cell.y + gap) + gap;
            Content.sizeDelta = new Vector2(0f, h);
            SetOffset(_offset);
            return h;
        }
    }
}
