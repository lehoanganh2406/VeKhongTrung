using UnityEngine;
using UnityEngine.UI;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// GridLayoutGroup tự tính cellSize theo bề ngang khả dụng (dùng trong ScrollArea / ScrollRect):
    ///   cols = clamp( floor((W − pad + spacing) / (minCell + spacing)), 1, maxColumns )
    ///   cellW = min(maxCell, (W − pad − spacing·(cols−1)) / cols);  cellH = fixedHeight > 0 ? fixedHeight : cellW·aspect
    /// → màn hẹp ít cột, màn rộng nhiều cột, ô luôn vừa (không tràn, không quá nhỏ: minCell ≥ MinTouch·hệ số).
    /// [ExecuteAlways]: đổi độ phân giải trong Game view / Device Simulator là lưới xếp lại ngay.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(GridLayoutGroup))]
    public class AdaptiveGrid : MonoBehaviour
    {
        public float minCellWidth = 300f, maxCellWidth = 500f;
        [Tooltip("Cao / rộng của ô (khi Fixed Height = 0)")]
        public float aspect = 1f;
        public float fixedHeight;
        public float spacing = 20f;
        [Tooltip("0 = không giới hạn")]
        public int maxColumns;
        [Tooltip("Ô rộng tối thiểu = max(minCellWidth, MinTouch × hệ số); 0 = bỏ qua")]
        public float minTouchMultiplier;
        [Tooltip("Lề trong (trái, phải, trên, dưới)")]
        public int padLeft = 20, padRight = 20, padTop = 20, padBottom = 20;

        GridLayoutGroup _grid;
        float _lastWidth = -1f;

        void OnEnable()
        {
            _grid = GetComponent<GridLayoutGroup>();
            _lastWidth = -1f;
            Apply();
        }

        void Update()
        {
            float w = AvailableWidth();
            if (!Mathf.Approximately(w, _lastWidth)) Apply();
        }

        void OnRectTransformDimensionsChange() => _lastWidth = -1f;

        float AvailableWidth()
        {
            var parent = transform.parent as RectTransform;
            return parent != null ? parent.rect.width : ((RectTransform)transform).rect.width;
        }

        public void Apply()
        {
            if (_grid == null) _grid = GetComponent<GridLayoutGroup>();
            float w = AvailableWidth();
            _lastWidth = w;
            if (w < 10f) return;
            float minW = minCellWidth;
            if (minTouchMultiplier > 0f) minW = Mathf.Max(minW, UIMetrics.MinTouch * minTouchMultiplier);
            float inner = w - padLeft - padRight;
            int cols = Mathf.Max(1, Mathf.FloorToInt((inner + spacing) / (minW + spacing)));
            if (maxColumns > 0) cols = Mathf.Min(cols, maxColumns);
            float cellW = Mathf.Min(maxCellWidth, (inner - spacing * (cols - 1)) / cols);
            cellW = Mathf.Max(10f, cellW);
            float cellH = fixedHeight > 0f ? fixedHeight : cellW * aspect;
            var size = new Vector2(cellW, cellH);
            if (_grid.cellSize != size) _grid.cellSize = size;
            var sp = new Vector2(spacing, spacing);
            if (_grid.spacing != sp) _grid.spacing = sp;
            if (_grid.constraint != GridLayoutGroup.Constraint.FixedColumnCount) _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            if (_grid.constraintCount != cols) _grid.constraintCount = cols;
            if (_grid.childAlignment != TextAnchor.UpperCenter) _grid.childAlignment = TextAnchor.UpperCenter;
            var gp = _grid.padding;
            if (gp.left != padLeft || gp.top != padTop || gp.right != padRight || gp.bottom != padBottom)
                _grid.padding = new RectOffset(padLeft, padRight, padTop, padBottom);
        }
    }
}
