using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.AI
{
    /// <summary>
    /// Không gian tọa độ chung khi gửi nét qua mạng / lưu trữ: 0..1000, y hướng XUỐNG (như ảnh, như Quick, Draw!).
    /// World (Unity, y lên) trong vùng `area` được co đều theo cạnh lớn nhất của vùng → không méo trên mọi màn hình.
    /// </summary>
    public static class StrokeSpace
    {
        public const float Extent = 1000f;

        public static Vector2 ToNet(Vector2 world, Rect area)
        {
            float s = Extent / Mathf.Max(1e-4f, Mathf.Max(area.width, area.height));
            return new Vector2((world.x - area.xMin) * s, (area.yMax - world.y) * s);
        }

        public static Vector2 FromNet(Vector2 net, Rect area)
        {
            float s = Mathf.Max(area.width, area.height) / Extent;
            return new Vector2(area.xMin + net.x * s, area.yMax - net.y * s);
        }

        public static List<List<Vector2>> ToNet(IList<List<Vector2>> world, Rect area)
        {
            var r = new List<List<Vector2>>(world.Count);
            foreach (var s in world)
            {
                var o = new List<Vector2>(s.Count);
                foreach (var p in s) o.Add(ToNet(p, area));
                r.Add(o);
            }
            return r;
        }

        /// <summary>Nét y-xuống (0..1000) → nét ảnh cho rasterizer.</summary>
        public static List<DrawingRasterizer.ImageStroke> NetToImage(IList<List<Vector2>> net)
        {
            var r = new List<DrawingRasterizer.ImageStroke>(net.Count);
            foreach (var s in net)
            {
                if (s.Count == 0) continue;
                var x = new double[s.Count];
                var y = new double[s.Count];
                for (int i = 0; i < s.Count; i++) { x[i] = s[i].x; y[i] = s[i].y; }
                r.Add(new DrawingRasterizer.ImageStroke(x, y));
            }
            return r;
        }
    }
}
