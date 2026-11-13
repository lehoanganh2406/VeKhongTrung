using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Vẽ nét trong giao diện (canvas overlay) bằng mesh: mỗi đoạn thẳng là một hình chữ nhật dày Thickness.
    /// Nét đầu vào ở tọa độ bất kỳ (ví dụ 0..1000, y xuống) — tự co đều cho vừa khung, căn giữa.
    /// Dùng cho khung xem nét đối thủ (realtime) và hai bức vẽ cạnh nhau ở màn kết quả.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class UIStrokeGraphic : MaskableGraphic
    {
        protected override void Awake()
        {
            // Prefab cũ có thể thiếu CanvasRenderer → không bao giờ được vẽ
            if (GetComponent<CanvasRenderer>() == null) gameObject.AddComponent<CanvasRenderer>();
            base.Awake();
        }

        public float Thickness = 6f;
        public bool YDown = true;
        /// <summary>Nếu đặt: dùng khung tọa độ cố định (ví dụ 0..1000) thay vì tự co theo khung bao nét.</summary>
        public Rect? FixedSpace;
        readonly List<List<Vector2>> _strokes = new List<List<Vector2>>();

        public static UIStrokeGraphic Create(Transform parent, string name, Color color, float thickness)
        {
            var rt = UIFactory.CreateRect(parent, name);
            UIFactory.GetOrAdd<CanvasRenderer>(rt.gameObject);
            var g = UIFactory.GetOrAdd<UIStrokeGraphic>(rt.gameObject);
            if (!UIFactory.IsNew(rt)) return g;
            g.color = color;
            g.Thickness = thickness;
            g.raycastTarget = false;
            return g;
        }

        public void Clear()
        {
            _strokes.Clear();
            SetVerticesDirty();
        }

        public void SetStrokes(IEnumerable<List<Vector2>> strokes)
        {
            _strokes.Clear();
            foreach (var s in strokes) _strokes.Add(new List<Vector2>(s));
            SetVerticesDirty();
        }

        /// <summary>Thêm điểm vào nét thứ index (tạo nét mới nếu cần).</summary>
        public void AddPoints(int index, IList<Vector2> pts)
        {
            while (_strokes.Count <= index) _strokes.Add(new List<Vector2>());
            _strokes[index].AddRange(pts);
            SetVerticesDirty();
        }

        public int StrokeCount => _strokes.Count;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect space;
            if (FixedSpace.HasValue) space = FixedSpace.Value;
            else
            {
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
                bool any = false;
                foreach (var s in _strokes) foreach (var p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); any = true; }
                if (!any) return;
                space = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            Rect r = rectTransform.rect;
            float pad = Thickness + 4f;
            float ext = Mathf.Max(space.width, space.height, 1e-4f);
            float scale = Mathf.Min(r.width - 2 * pad, r.height - 2 * pad) / ext;
            Vector2 c = space.center;
            Vector2 Map(Vector2 p)
            {
                Vector2 d = (p - c) * scale;
                if (YDown) d.y = -d.y;
                return r.center + d;
            }
            Color32 col = color;
            float h = Thickness * 0.5f;
            foreach (var s in _strokes)
            {
                for (int i = 0; i < s.Count; i++)
                {
                    Vector2 a = Map(s[i]), b = Map(i + 1 < s.Count ? s[i + 1] : s[i]);
                    Vector2 dir = b - a;
                    if (dir.sqrMagnitude < 1e-6f) dir = Vector2.right * 0.01f;
                    Vector2 n = new Vector2(-dir.y, dir.x).normalized * h;
                    Vector2 e = dir.normalized * h;   // kéo dài mỗi đầu nửa độ dày → nối liền mạch
                    int v = vh.currentVertCount;
                    vh.AddVert(a - e + n, col, Vector2.zero);
                    vh.AddVert(b + e + n, col, Vector2.zero);
                    vh.AddVert(b + e - n, col, Vector2.zero);
                    vh.AddVert(a - e - n, col, Vector2.zero);
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v, v + 2, v + 3);
                    if (i + 1 >= s.Count - 1) break;
                }
            }
        }
    }
}
