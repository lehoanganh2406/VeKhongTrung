using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Tô màu vùng kín (kiểu "thùng sơn") trên LƯỚI Ô phủ vùng vẽ — hàm thuần, không gọi API Unity native (test được ngoài Unity).
    /// 1. Rào chắn: mỗi nét = chuỗi viên nang bán kính (nửa độ dày nét + GapClose) đóng dấu lên lưới. GapClose làm dày nét thêm
    ///    → khe hở nhỏ giữa hai đầu nét (bé vẽ chưa khép kín) vẫn bị bịt, màu không tràn ra ngoài.
    /// 2. Loang (BFS 4 hướng) từ ô được chạm qua các ô KHÔNG phải rào chắn và nằm trong vùng giấy.
    /// 3. Nở ngược vào rào chắn tối đa `grow` ô (chỉ đi qua ô rào chắn) → màu lấp kín tới dưới nét vẽ, không chừa viền trắng
    ///    (nét vẽ nằm trên lớp tô nên phần tràn vào dưới nét bị che). grow &lt; nửa bề dày rào → không xuyên qua nét sang vùng bên kia.
    /// Gốc lưới: ô (0,0) ở góc dưới-trái của `area`; chỉ số ô = y·w + x.
    /// </summary>
    public static class FloodFill
    {
        public struct Grid
        {
            public int W, H;
            public Rect Area;
            public float Cell => Area.width / W;

            public Vector2Int CellOf(Vector2 p) => new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt((p.x - Area.xMin) / Area.width * W), 0, W - 1),
                Mathf.Clamp(Mathf.FloorToInt((p.y - Area.yMin) / Area.height * H), 0, H - 1));

            public Vector2 CenterOf(int x, int y) => new Vector2(Area.xMin + (x + 0.5f) * Area.width / W, Area.yMin + (y + 0.5f) * Area.height / H);
        }

        /// <summary>Lưới cho vùng `area`: cạnh dài có `longSide` ô, ô vuông.</summary>
        public static Grid MakeGrid(Rect area, int longSide)
        {
            float cell = Mathf.Max(area.width, area.height) / Mathf.Max(8, longSide);
            int w = Mathf.Max(1, Mathf.CeilToInt(area.width / cell)), h = Mathf.Max(1, Mathf.CeilToInt(area.height / cell));
            return new Grid { W = w, H = h, Area = new Rect(area.xMin, area.yMin, w * cell, h * cell) };
        }

        /// <summary>Đóng dấu một nét (polyline) bán kính r (world) lên mảng rào chắn.</summary>
        public static void StampStroke(bool[] barrier, Grid g, IList<Vector2> pts, float r)
        {
            if (pts == null || pts.Count == 0) return;
            if (pts.Count == 1) { StampSegment(barrier, g, pts[0], pts[0], r); return; }
            for (int i = 1; i < pts.Count; i++) StampSegment(barrier, g, pts[i - 1], pts[i], r);
        }

        static void StampSegment(bool[] barrier, Grid g, Vector2 a, Vector2 b, float r)
        {
            var lo = g.CellOf(Vector2.Min(a, b) - Vector2.one * r);
            var hi = g.CellOf(Vector2.Max(a, b) + Vector2.one * r);
            float r2 = r * r;
            for (int y = lo.y; y <= hi.y; y++)
                for (int x = lo.x; x <= hi.x; x++)
                {
                    var c = g.CenterOf(x, y);
                    if (SqrDistPointSegment(c, a, b) <= r2) barrier[y * g.W + x] = true;
                }
        }

        static float SqrDistPointSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-12f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (a + ab * t - p).sqrMagnitude;
        }

        /// <summary>
        /// Loang từ ô (sx, sy). `inside[i]` = ô được phép tô (trong giấy); null = cả lưới. Trả về danh sách ô vùng tô
        /// (đã nở `grow` ô vào rào chắn), hoặc null nếu ô bắt đầu nằm trên nét / ngoài giấy.
        /// </summary>
        public static List<int> Region(bool[] barrier, bool[] inside, int w, int h, int sx, int sy, int grow)
        {
            int start = sy * w + sx;
            if (sx < 0 || sy < 0 || sx >= w || sy >= h || barrier[start] || inside != null && !inside[start]) return null;
            var mark = new byte[w * h];   // 1 = vùng, 2 = phần nở vào rào chắn
            var region = new List<int>();
            var queue = new Queue<int>();
            mark[start] = 1;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                region.Add(i);
                int x = i % w, y = i / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (mark[j] != 0 || barrier[j] || inside != null && !inside[j]) continue;
                    mark[j] = 1;
                    queue.Enqueue(j);
                }
            }
            // Nở vào rào chắn theo từng lớp (chỉ qua ô rào chắn, trong giấy)
            var frontier = new List<int>(region);
            for (int step = 0; step < grow && frontier.Count > 0; step++)
            {
                var next = new List<int>();
                foreach (int i in frontier)
                {
                    int x = i % w, y = i / w;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int j = ny * w + nx;
                        if (mark[j] != 0 || !barrier[j] || inside != null && !inside[j]) continue;
                        mark[j] = 2;
                        next.Add(j);
                    }
                }
                region.AddRange(next);
                frontier = next;
            }
            return region;
        }

        /// <summary>Ô gần (sx, sy) nhất không nằm trên nét, trong bán kính `radius` ô (chạm trúng nét → vẫn tô vùng bên cạnh).</summary>
        public static Vector2Int? NearestFree(bool[] barrier, bool[] inside, int w, int h, int sx, int sy, int radius)
        {
            Vector2Int? best = null;
            int bestD = int.MaxValue;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = sx + dx, y = sy + dy, d = dx * dx + dy * dy;
                    if (x < 0 || y < 0 || x >= w || y >= h || d > radius * radius || d >= bestD) continue;
                    int i = y * w + x;
                    if (barrier[i] || inside != null && !inside[i]) continue;
                    best = new Vector2Int(x, y);
                    bestD = d;
                }
            return best;
        }
    }
}
