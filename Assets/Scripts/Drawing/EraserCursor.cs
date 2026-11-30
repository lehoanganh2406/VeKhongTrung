using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Vòng tròn đầu tẩy bám theo con trỏ (bàn tay / chuột / chạm): bé thấy trước vùng sẽ bị xóa. Bán kính = EraserRadius
    /// + nửa độ dày nét đang dùng (đúng vùng StrokeEraser xóa). Dùng chung cho Thách đấu và Kiểm tra.
    /// </summary>
    public class EraserCursor
    {
        readonly Transform _parent;
        readonly string _name;
        LineRenderer _ring;

        public EraserCursor(Transform parent, string name)
        {
            _parent = parent;
            _name = name;
        }

        /// <summary>Gọi mỗi khung hình; show = đang ở chế độ tẩy và đang trong màn chơi.</summary>
        public void Update(DrawingManager drawing, bool show)
        {
            var input = HandInput.Instance;
            show = show && drawing != null && drawing.Eraser && input != null && input.PointerVisible;
            if (!show)
            {
                if (_ring != null && _ring.enabled) _ring.enabled = false;
                return;
            }
            if (_ring == null)
            {
                _ring = RenderUtil.CreateLine(_parent, _name, new Color(0.3f, 0.32f, 0.4f, 0.75f), 0.035f, drawing.SortingOrder + 5);
                _ring.loop = true;
                _ring.positionCount = 32;
            }
            _ring.enabled = true;
            float r = drawing.EraserRadius + drawing.CurrentWidth * 0.5f;
            Vector2 c = input.WorldPosition;
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                _ring.SetPosition(i, new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f));
            }
        }
    }
}
