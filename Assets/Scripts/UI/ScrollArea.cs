using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Vùng cuộn dọc chuẩn uGUI: Viewport (RectMask2D + ScrollRect) → Content (ContentSizeFitter cao theo nội dung).
    /// - Chuột/chạm: ScrollRect (kéo có quán tính, lăn chuột) qua EventSystem; kéo để cuộn thì nút không bị bấm.
    /// - Con trỏ bàn tay (camera) đặt gần mép trên/dưới thì tự cuộn chậm.
    /// - Lưới thẻ: AdaptiveGrid (GridLayoutGroup tự tính số cột + cỡ ô theo bề ngang) — xem ConfigureGrid.
    /// Các nút bên trong nên đặt ClipRect = Viewport (dự phòng khi không có EventSystem).
    /// </summary>
    public class ScrollArea : MonoBehaviour
    {
        [SerializeField] RectTransform _viewport, _content;
        [SerializeField] ScrollRect _scroll;
        public RectTransform Viewport { get => _viewport; private set => _viewport = value; }
        public RectTransform Content { get => _content; private set => _content = value; }
        public ScrollRect Scroll => _scroll;
        readonly Vector3[] _corners = new Vector3[4];

        /// <summary>Tạo vùng cuộn (hoặc dùng lại vùng cùng tên có sẵn trong scene).</summary>
        public static ScrollArea Create(Transform parent, string name)
        {
            var vp = UIFactory.CreateRect(parent, name);
            UIFactory.GetOrAdd<RectMask2D>(vp.gameObject);
            // Nền trong suốt nhận raycast → kéo ở khoảng trống giữa các thẻ vẫn cuộn được
            var hitArea = UIFactory.GetOrAdd<Image>(vp.gameObject);
            if (UIFactory.IsNew(vp)) { hitArea.color = new Color(0, 0, 0, 0); hitArea.sprite = null; }
            hitArea.raycastTarget = true;
            var area = UIFactory.GetOrAdd<ScrollArea>(vp.gameObject);
            area.Viewport = vp;
            area.Content = UIFactory.CreateRect(vp, "Content");
            UIFactory.Layout(area.Content, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var fitter = UIFactory.GetOrAdd<ContentSizeFitter>(area.Content.gameObject);
            // Chỉ đặt khi tạo mới: vùng cuộn NGANG (ConfigureHorizontal) trong prefab giữ cấu hình của nó
            if (UIFactory.IsNew(area.Content))
            {
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            area._scroll = UIFactory.GetOrAdd<ScrollRect>(vp.gameObject);
            area._scroll.content = area.Content;
            area._scroll.viewport = vp;
            if (UIFactory.IsNew(vp))
            {
                area._scroll.horizontal = false;
                area._scroll.vertical = true;
                area._scroll.movementType = ScrollRect.MovementType.Elastic;
                area._scroll.inertia = true;
                area._scroll.scrollSensitivity = 40f;
            }
            return area;
        }

        /// <summary>
        /// Lưới thẻ tự co giãn: số cột = số ô rộng ≥ minCell vừa bề ngang, ô rộng tối đa maxCell, cao = rộng × aspect
        /// (hoặc cố định fixedHeight). Chỉ đặt giá trị khi object mới tạo (giữ chỉnh tay trong prefab).
        /// </summary>
        public AdaptiveGrid ConfigureGrid(float minCell, float maxCell, float aspect, float spacing, float fixedHeight = 0f,
            int maxColumns = 0, float minTouchMultiplier = 0f)
        {
            var grid = UIFactory.GetOrAdd<AdaptiveGrid>(Content.gameObject);
            if (!UIFactory.IsNew(Content)) return grid;
            grid.minCellWidth = minCell;
            grid.maxCellWidth = maxCell;
            grid.aspect = aspect;
            grid.fixedHeight = fixedHeight;
            grid.spacing = spacing;
            grid.maxColumns = maxColumns;
            grid.minTouchMultiplier = minTouchMultiplier;
            grid.Apply();
            return grid;
        }

        /// <summary>
        /// Hàng NGANG cuộn bằng vuốt trái/phải (chọn chủ đề): HorizontalLayoutGroup, Content co giãn theo bề ngang các
        /// phần tử, cao = vùng nhìn. Ô rộng `cellWidth`, cao theo vùng nhìn.
        /// </summary>
        public HorizontalLayoutGroup ConfigureHorizontal(float cellWidth, float spacing, int sidePadding)
        {
            var h = UIFactory.GetOrAdd<HorizontalLayoutGroup>(Content.gameObject);
            if (!UIFactory.IsNew(Content)) return h;
            UIFactory.Layout(Content, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            var fitter = Content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            h.spacing = spacing;
            h.padding = new RectOffset(sidePadding, sidePadding, 0, 0);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            _scroll.horizontal = true;
            _scroll.vertical = false;
            return h;
        }

        /// <summary>Danh sách dọc (một cột) bằng VerticalLayoutGroup.</summary>
        public VerticalLayoutGroup ConfigureList(float spacing, RectOffset padding = null)
        {
            var v = UIFactory.GetOrAdd<VerticalLayoutGroup>(Content.gameObject);
            if (!UIFactory.IsNew(Content)) return v;
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset(0, 0, 0, 0);
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public void ScrollToTop()
        {
            if (_scroll != null) { _scroll.StopMovement(); _scroll.verticalNormalizedPosition = 1f; }
        }

        /// <summary>Xếp lại ngay (sau khi thêm/bớt phần tử).</summary>
        public void Rebuild()
        {
            var g = Content != null ? Content.GetComponent<AdaptiveGrid>() : null;
            if (g != null) g.Apply();
            if (Content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
        }

        void Update()
        {
            if (Viewport == null || _scroll == null) return;
            // Con trỏ bàn tay gần mép → tự cuộn (chuột/chạm do ScrollRect lo)
            var hand = HandInput.Instance;
            if (hand == null || !hand.SupportsDwell || !hand.PointerVisible || !UIHitTest.Contains(Viewport, hand.ScreenPosition)) return;
            if (_scroll.horizontal && !_scroll.vertical)
            {
                float over = Content.rect.width - Viewport.rect.width;
                if (over <= 1f) return;
                Viewport.GetWorldCorners(_corners);
                var c = UIFactory.CanvasCamera(Viewport);
                float x0 = RectTransformUtility.WorldToScreenPoint(c, _corners[0]).x;
                float x1 = RectTransformUtility.WorldToScreenPoint(c, _corners[2]).x;
                float relX = (hand.ScreenPosition.x - x0) / Mathf.Max(1f, x1 - x0);
                float stepX = 600f * Time.unscaledDeltaTime / over;
                if (relX > 0.9f) _scroll.horizontalNormalizedPosition = Mathf.Clamp01(_scroll.horizontalNormalizedPosition + stepX);
                else if (relX < 0.1f) _scroll.horizontalNormalizedPosition = Mathf.Clamp01(_scroll.horizontalNormalizedPosition - stepX);
                return;
            }
            float overflow = Content.rect.height - Viewport.rect.height;
            if (overflow <= 1f) return;
            Viewport.GetWorldCorners(_corners);
            var cam = UIFactory.CanvasCamera(Viewport);
            float y0 = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]).y;
            float y1 = RectTransformUtility.WorldToScreenPoint(cam, _corners[1]).y;
            float rel = (hand.ScreenPosition.y - y0) / Mathf.Max(1f, y1 - y0);
            float step = 500f * Time.unscaledDeltaTime / overflow;
            if (rel > 0.88f) _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + step);
            else if (rel < 0.12f) _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition - step);
        }
    }
}
