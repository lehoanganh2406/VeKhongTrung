using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Biến nét vẽ 2D thành mesh 3D dạng ỐNG chạy theo nét (để làm "cúp", xem trong Bộ sưu tập, đặt vào AR).
    ///
    /// Thuật toán:
    /// 1) Chuẩn hóa: co đều mọi nét vào khung cao `height`, căn giữa gốc tọa độ (mặt phẳng XY, y lên).
    /// 2) Resample mỗi nét theo khoảng cách đều (spacing) để ống mượt và số đỉnh ổn định.
    /// 3) Tại mỗi điểm dựng một vòng `sides` đỉnh trong mặt phẳng vuông góc với tiếp tuyến
    ///    (khung Frenet đơn giản: tiếp tuyến t nằm trong XY nên pháp tuyến n = (−t.y, t.x, 0), b = trục Z).
    ///    Đỉnh = p + r·(cosθ·n + sinθ·b); pháp tuyến đỉnh = hướng từ tâm ra.
    /// 4) Nối vòng i với vòng i+1 bằng các tam giác; hai đầu nét bịt bằng "quạt" tam giác.
    /// 5) Màu đỉnh chuyển dần theo nét (cầu vồng) cho vui mắt. Tất cả nét gộp MỘT mesh → 1 draw call.
    /// Phần dựng hình học là hàm thuần (TubeData) để unit test được.
    /// </summary>
    public static class DrawingExtruder
    {
        public class TubeData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();
        }

        /// <param name="strokes">Nét 2D (tọa độ bất kỳ).</param>
        /// <param name="yDown">true nếu nét theo quy ước ảnh (y xuống) như StrokeSpace.</param>
        public static TubeData Build(IList<List<Vector2>> strokes, bool yDown, float height = 1f, float radius = 0.03f,
            int sides = 8, float spacing = 0.03f, Color[] palette = null)
        {
            var d = new TubeData();
            if (strokes == null || strokes.Count == 0) return d;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (var s in strokes) foreach (var p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            if (min.x > max.x) return d;
            float ext = Mathf.Max(max.x - min.x, max.y - min.y, 1e-4f);
            float scale = height / ext;
            Vector2 c = (min + max) * 0.5f;

            int si = 0;
            foreach (var s in strokes)
            {
                if (s.Count == 0) continue;
                var pts = new List<Vector2>(s.Count);
                foreach (var p in s)
                {
                    var q = (p - c) * scale;
                    if (yDown) q.y = -q.y;
                    pts.Add(q);
                }
                float len = StrokeMath.PathLength(pts);
                int n = Mathf.Max(2, Mathf.CeilToInt(len / spacing) + 1);
                var res = len < 1e-5f ? new List<Vector2> { pts[0], pts[0] + new Vector2(radius * 0.5f, 0) } : StrokeMath.Resample(pts, n);
                Color col = palette != null && palette.Length > 0 ? palette[si % palette.Length] : Color.HSVToRGB((si * 0.13f) % 1f, 0.65f, 1f);
                AddTube(d, res, radius, sides, col);
                si++;
            }
            return d;
        }

        static void AddTube(TubeData d, List<Vector2> pts, float r, int sides, Color col)
        {
            int start = d.Vertices.Count;
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 t2 = (pts[Mathf.Min(n - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]);
                if (t2.sqrMagnitude < 1e-10f) t2 = Vector2.right;
                t2.Normalize();
                Vector3 nrm = new Vector3(-t2.y, t2.x, 0f);
                Vector3 bin = Vector3.forward;
                Vector3 center = new Vector3(pts[i].x, pts[i].y, 0f);
                // Màu sáng dần dọc nét
                Color ci = Color.Lerp(col, Color.Lerp(col, Color.white, 0.35f), i / (float)Mathf.Max(1, n - 1));
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    Vector3 dir = Mathf.Cos(a) * nrm + Mathf.Sin(a) * bin;
                    d.Vertices.Add(center + dir * r);
                    d.Normals.Add(dir);
                    d.Colors.Add(ci);
                }
            }
            // Thân ống
            for (int i = 0; i < n - 1; i++)
            {
                int a0 = start + i * sides, b0 = start + (i + 1) * sides;
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    // Unity: mặt trước khi cross(B−A, C−A) hướng ra ngoài
                    d.Triangles.Add(a0 + k); d.Triangles.Add(a0 + k1); d.Triangles.Add(b0 + k);
                    d.Triangles.Add(a0 + k1); d.Triangles.Add(b0 + k1); d.Triangles.Add(b0 + k);
                }
            }
            // Bịt hai đầu (đỉnh tâm + quạt)
            Cap(d, start, sides, pts[0], pts[Mathf.Min(1, n - 1)], col, true);
            Cap(d, start + (n - 1) * sides, sides, pts[n - 1], pts[Mathf.Max(0, n - 2)], col, false);
        }

        static void Cap(TubeData d, int ring, int sides, Vector2 p, Vector2 neighbor, Color col, bool first)
        {
            Vector3 outward = new Vector3(p.x - neighbor.x, p.y - neighbor.y, 0f);
            if (outward.sqrMagnitude < 1e-10f) outward = first ? Vector3.left : Vector3.right;
            outward.Normalize();
            int ci = d.Vertices.Count;
            d.Vertices.Add(new Vector3(p.x, p.y, 0f));
            d.Normals.Add(outward);
            d.Colors.Add(col);
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                if (first) { d.Triangles.Add(ci); d.Triangles.Add(ring + k1); d.Triangles.Add(ring + k); }
                else { d.Triangles.Add(ci); d.Triangles.Add(ring + k); d.Triangles.Add(ring + k1); }
            }
        }

        public static Mesh ToMesh(TubeData d, string name = "DrawingTube")
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(d.Vertices);
            m.SetNormals(d.Normals);
            m.SetColors(d.Colors);
            m.SetTriangles(d.Triangles, 0);
            m.RecalculateBounds();
            return m;
        }

        public static Mesh BuildMesh(IList<List<Vector2>> strokes, bool yDown, float height = 1f, float radius = 0.03f) =>
            ToMesh(Build(strokes, yDown, height, radius));
    }
}
