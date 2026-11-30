using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// Các hàm hình học cho nét vẽ (danh sách điểm 2D). Không phụ thuộc scene → dễ unit test.
    /// </summary>
    public static class StrokeMath
    {
        /// <summary>Độ dài đường gấp khúc = tổng độ dài các đoạn liên tiếp.</summary>
        public static float PathLength(IList<Vector2> pts)
        {
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += Vector2.Distance(pts[i - 1], pts[i]);
            return len;
        }

        /// <summary>
        /// Lấy mẫu lại (resample) thành n điểm cách đều nhau theo chiều dài đường đi
        /// (thuật toán của bộ nhận dạng $1 – Wobbrock 2007).
        /// Khoảng cách mỗi bước I = L/(n-1); đi dọc nét, mỗi khi tích lũy đủ I thì nội suy thêm một điểm.
        /// Nhờ vậy mật độ điểm không phụ thuộc tốc độ vẽ.
        /// </summary>
        public static List<Vector2> Resample(IList<Vector2> pts, int n)
        {
            var result = new List<Vector2>(n);
            if (pts == null || pts.Count == 0 || n <= 0) return result;
            float total = PathLength(pts);
            if (total < 1e-6f || n == 1)
            {
                for (int i = 0; i < n; i++) result.Add(pts[0]);
                return result;
            }

            float interval = total / (n - 1);
            float acc = 0f;
            Vector2 prev = pts[0];
            result.Add(prev);
            for (int i = 1; i < pts.Count && result.Count < n; i++)
            {
                Vector2 cur = pts[i];
                float d = Vector2.Distance(prev, cur);
                while (d > 0f && acc + d >= interval && result.Count < n)
                {
                    float t = (interval - acc) / d;
                    Vector2 q = prev + t * (cur - prev);
                    result.Add(q);
                    prev = q;
                    d = Vector2.Distance(prev, cur);
                    acc = 0f;
                }
                acc += d;
                prev = cur;
            }
            while (result.Count < n) result.Add(pts[pts.Count - 1]);
            result[n - 1] = pts[pts.Count - 1];   // điểm cuối trùng đúng điểm cuối nét
            return result;
        }

        /// <summary>
        /// Làm mượt (lọc thông thấp) bằng nhân [1 2 1]/4, lặp `passes` lần; giữ nguyên hai đầu mút.
        /// Khử rung tay tần số cao trước khi đo độ thẳng/độ tròn.
        /// </summary>
        public static List<Vector2> Smooth(IList<Vector2> pts, int passes)
        {
            var cur = new List<Vector2>(pts);
            if (cur.Count < 3) return cur;
            var tmp = new List<Vector2>(cur);
            for (int k = 0; k < passes; k++)
            {
                for (int i = 1; i < cur.Count - 1; i++)
                    tmp[i] = (cur[i - 1] + 2f * cur[i] + cur[i + 1]) * 0.25f;
                var swap = cur; cur = tmp; tmp = swap;
                tmp[0] = cur[0];
                tmp[cur.Count - 1] = cur[cur.Count - 1];
            }
            return cur;
        }

        /// <summary>Trọng tâm = trung bình cộng các điểm (dùng trên nét đã resample nên ≈ trọng tâm theo chiều dài).</summary>
        public static Vector2 Centroid(IList<Vector2> pts)
        {
            if (pts.Count == 0) return Vector2.zero;
            Vector2 s = Vector2.zero;
            foreach (var p in pts) s += p;
            return s / pts.Count;
        }

        /// <summary>Khung bao (axis-aligned bounding box).</summary>
        public static Rect BoundingBox(IList<Vector2> pts)
        {
            if (pts.Count == 0) return new Rect();
            Vector2 min = pts[0], max = pts[0];
            foreach (var p in pts)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static float Diagonal(Rect r) => r.size.magnitude;

        /// <summary>
        /// Khung bao chung của NHIỀU nét (bỏ qua nét null). Không có điểm nào → trả `empty` (mặc định Rect rỗng tại gốc).
        /// Dùng chung cho nhận dạng, chấm bài, màn chơi, chữ mẫu.
        /// </summary>
        public static Rect BoundsOf(IEnumerable<IList<Vector2>> strokes, Rect empty = default)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            if (strokes != null)
                foreach (var s in strokes)
                    if (s != null) foreach (var p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return min.x > max.x ? empty : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// Co đều + dời các nét vào khung `target`: cạnh dài ↔ cạnh dài, tâm ↔ tâm (giữ tỉ lệ). Bỏ nét null; bức vẽ gần như một
        /// điểm (cạnh &lt; 1e-4) → chỉ dời, không phóng.
        /// </summary>
        public static List<List<Vector2>> FitToBounds(IEnumerable<IList<Vector2>> strokes, Rect target)
        {
            Rect src = BoundsOf(strokes);
            float sl = Mathf.Max(src.width, src.height);
            float s = sl < 1e-4f ? 1f : Mathf.Max(target.width, target.height) / sl;
            var r = new List<List<Vector2>>();
            foreach (var st in strokes)
            {
                if (st == null) continue;
                var t = new List<Vector2>(st.Count);
                foreach (var p in st) t.Add((p - src.center) * s + target.center);
                r.Add(t);
            }
            return r;
        }

        /// <summary>Khoảng cách từ điểm p tới đoạn thẳng ab (chiếu vuông góc, kẹp trong đoạn).</summary>
        public static float DistancePointSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-12f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return Vector2.Distance(p, a + t * ab);
        }

        /// <summary>Khoảng cách nhỏ nhất từ p tới đường gấp khúc (closed = nối điểm cuối về điểm đầu).</summary>
        public static float DistanceToPolyline(Vector2 p, IList<Vector2> poly, bool closed)
        {
            if (poly.Count == 0) return float.MaxValue;
            if (poly.Count == 1) return Vector2.Distance(p, poly[0]);
            float best = float.MaxValue;
            for (int i = 1; i < poly.Count; i++)
                best = Mathf.Min(best, DistancePointSegment(p, poly[i - 1], poly[i]));
            if (closed) best = Mathf.Min(best, DistancePointSegment(p, poly[poly.Count - 1], poly[0]));
            return best;
        }

        public static float MeanDistanceToPolyline(IList<Vector2> pts, IList<Vector2> poly, bool closed)
        {
            if (pts.Count == 0) return 0f;
            float s = 0f;
            foreach (var p in pts) s += DistanceToPolyline(p, poly, closed);
            return s / pts.Count;
        }

        /// <summary>
        /// Ramer–Douglas–Peucker: đơn giản hóa đường gấp khúc.
        /// Tìm điểm xa đoạn nối hai đầu nhất; nếu xa hơn epsilon thì giữ điểm đó và đệ quy hai nửa,
        /// ngược lại bỏ hết các điểm ở giữa. Kết quả là các "đỉnh" chính của nét.
        /// (Cài đặt bằng ngăn xếp thay cho đệ quy.)
        /// </summary>
        public static List<Vector2> RamerDouglasPeucker(IList<Vector2> pts, float epsilon)
        {
            var result = new List<Vector2>();
            int n = pts.Count;
            if (n < 3)
            {
                result.AddRange(pts);
                return result;
            }
            var keep = new bool[n];
            keep[0] = keep[n - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, n - 1));
            while (stack.Count > 0)
            {
                var (s, e) = stack.Pop();
                float maxD = 0f;
                int idx = -1;
                for (int i = s + 1; i < e; i++)
                {
                    float d = DistancePointSegment(pts[i], pts[s], pts[e]);
                    if (d > maxD) { maxD = d; idx = i; }
                }
                if (idx >= 0 && maxD > epsilon)
                {
                    keep[idx] = true;
                    stack.Push((s, idx));
                    stack.Push((idx, e));
                }
            }
            for (int i = 0; i < n; i++) if (keep[i]) result.Add(pts[i]);
            return result;
        }

        /// <summary>
        /// RDP cho đường KÍN: cắt vòng tại điểm xa điểm đầu nhất thành hai nửa, chạy RDP từng nửa rồi ghép.
        /// Sau đó gộp các đỉnh quá gần nhau và bỏ các đỉnh gần thẳng hàng (kể cả điểm đầu,
        /// vốn có thể nằm giữa một cạnh). Trả về danh sách đỉnh KHÔNG lặp lại điểm đầu.
        /// </summary>
        public static List<Vector2> SimplifyClosed(IList<Vector2> pts, float epsilon, float collinearAngle, float minEdge)
        {
            var list = TrimClosedOverlap(pts);
            if (list.Count > 2 && Vector2.Distance(list[0], list[list.Count - 1]) < 1e-4f) list.RemoveAt(list.Count - 1);
            if (list.Count < 3) return list;

            int far = 0;
            float farD = -1f;
            for (int i = 1; i < list.Count; i++)
            {
                float d = Vector2.Distance(list[0], list[i]);
                if (d > farD) { farD = d; far = i; }
            }
            var first = list.GetRange(0, far + 1);
            var second = list.GetRange(far, list.Count - far);
            second.Add(list[0]);
            var a = RamerDouglasPeucker(first, epsilon);
            var b = RamerDouglasPeucker(second, epsilon);

            var verts = new List<Vector2>(a);
            for (int i = 1; i < b.Count - 1; i++) verts.Add(b[i]);

            MergeCloseVertices(verts, minEdge);
            RemoveCollinear(verts, collinearAngle);
            return verts;
        }

        /// <summary>
        /// Cắt phần "vẽ lố" khi khép kín: người vẽ thường đi quá điểm đầu một đoạn.
        /// Trong `searchFraction` cuối của nét, tìm điểm gần điểm đầu nhất và bỏ mọi điểm sau nó.
        /// </summary>
        public static List<Vector2> TrimClosedOverlap(IList<Vector2> pts, float searchFraction = 0.25f)
        {
            var list = new List<Vector2>(pts);
            if (list.Count < 6) return list;
            int from = Mathf.Max(1, Mathf.FloorToInt(list.Count * (1f - searchFraction)));
            int best = list.Count - 1;
            float bestD = float.MaxValue;
            for (int i = from; i < list.Count; i++)
            {
                float d = (list[i] - list[0]).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < list.Count - 1) list.RemoveRange(best + 1, list.Count - best - 1);
            return list;
        }

        /// <summary>
        /// Giảm đỉnh tham lam: lần lượt bỏ đỉnh mà khi bỏ đi sai số khớp tăng ít nhất,
        /// chừng nào sai số trung bình (khoảng cách điểm → đa giác) còn &lt; maxError và còn &gt; minVerts đỉnh.
        /// Dùng để loại các đỉnh thừa do rung tay mà RDP còn giữ lại.
        /// </summary>
        public static void ReduceVertices(List<Vector2> verts, IList<Vector2> pts, float maxError, int minVerts)
        {
            while (verts.Count > minVerts)
            {
                int bestIdx = -1;
                float bestErr = float.MaxValue;
                for (int i = 0; i < verts.Count; i++)
                {
                    var trial = new List<Vector2>(verts);
                    trial.RemoveAt(i);
                    float err = MeanDistanceToPolyline(pts, trial, true);
                    if (err < bestErr) { bestErr = err; bestIdx = i; }
                }
                if (bestIdx < 0 || bestErr > maxError) break;
                verts.RemoveAt(bestIdx);
            }
        }

        /// <summary>Gộp hai đỉnh liên tiếp (vòng kín) cách nhau ít hơn minEdge thành trung điểm.</summary>
        public static void MergeCloseVertices(List<Vector2> verts, float minEdge)
        {
            bool changed = true;
            while (changed && verts.Count > 3)
            {
                changed = false;
                for (int i = 0; i < verts.Count; i++)
                {
                    int j = (i + 1) % verts.Count;
                    if (Vector2.Distance(verts[i], verts[j]) < minEdge)
                    {
                        verts[i] = (verts[i] + verts[j]) * 0.5f;
                        verts.RemoveAt(j);
                        changed = true;
                        break;
                    }
                }
            }
        }

        /// <summary>Bỏ lần lượt đỉnh "phẳng" nhất (góc gần 180°) cho tới khi mọi góc &lt; maxAngle.</summary>
        public static void RemoveCollinear(List<Vector2> verts, float maxAngle)
        {
            while (verts.Count > 3)
            {
                int worst = -1;
                float worstAngle = maxAngle;
                for (int i = 0; i < verts.Count; i++)
                {
                    float ang = AngleAt(verts[(i - 1 + verts.Count) % verts.Count], verts[i], verts[(i + 1) % verts.Count]);
                    if (ang > worstAngle) { worstAngle = ang; worst = i; }
                }
                if (worst < 0) break;
                verts.RemoveAt(worst);
            }
        }

        /// <summary>Góc (độ, 0..180) tại đỉnh v giữa hai cạnh v→prev và v→next.</summary>
        public static float AngleAt(Vector2 prev, Vector2 v, Vector2 next)
        {
            Vector2 a = prev - v, b = next - v;
            if (a.sqrMagnitude < 1e-12f || b.sqrMagnitude < 1e-12f) return 180f;
            return Vector2.Angle(a, b);
        }

        /// <summary>Diện tích có dấu (công thức shoelace): &gt; 0 nếu các điểm đi ngược chiều kim đồng hồ.</summary>
        public static float SignedArea(IList<Vector2> pts)
        {
            float s = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i], q = pts[(i + 1) % pts.Count];
                s += p.x * q.y - q.x * p.y;
            }
            return s * 0.5f;
        }

        /// <summary>
        /// Căn đa giác kín cho khớp nét gốc: cùng chiều quay với nét gốc và bắt đầu tại điểm trên
        /// chu vi đa giác gần điểm đầu nét gốc nhất (hình chiếu lên cạnh gần nhất).
        /// Trả về đường đã khép kín (điểm cuối = điểm đầu). Giúp hiệu ứng morph không bị xoắn.
        /// </summary>
        public static List<Vector2> AlignClosedTo(IList<Vector2> verts, IList<Vector2> reference)
        {
            var v = new List<Vector2>(verts);
            if (v.Count < 2 || reference.Count == 0) return v;
            if (Mathf.Sign(SignedArea(v)) != Mathf.Sign(SignedArea(reference))) v.Reverse();

            // Tìm cạnh (i, i+1) gần điểm đầu nét gốc nhất và hình chiếu q lên cạnh đó
            Vector2 r0 = reference[0];
            int edge = 0;
            float best = float.MaxValue;
            for (int i = 0; i < v.Count; i++)
            {
                float d = DistancePointSegment(r0, v[i], v[(i + 1) % v.Count]);
                if (d < best) { best = d; edge = i; }
            }
            Vector2 a = v[edge], b = v[(edge + 1) % v.Count];
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector2.Dot(r0 - a, ab) / ab.sqrMagnitude) : 0f;
            Vector2 q = a + t * ab;

            var result = new List<Vector2>(v.Count + 2) { q };
            for (int k = 1; k <= v.Count; k++)
            {
                Vector2 p = v[(edge + k) % v.Count];
                if (Vector2.Distance(p, result[result.Count - 1]) > 1e-3f) result.Add(p);
            }
            if (Vector2.Distance(q, result[result.Count - 1]) > 1e-3f) result.Add(q);
            else result[result.Count - 1] = q;
            return result;
        }
    
        /// <summary>Resample theo khoảng cách cố định (số điểm = độ dài / spacing + 1, tối thiểu 2).</summary>
        public static List<Vector2> ResampleBySpacing(IList<Vector2> pts, float spacing)
        {
            if (pts.Count == 1) return new List<Vector2> { pts[0] };
            float len = PathLength(pts);
            int n = Mathf.Max(2, Mathf.CeilToInt(len / spacing) + 1);
            return Resample(pts, n);
        }

        /// <summary>Chèn thêm điểm trên từng đoạn để khoảng cách ≤ spacing, GIỮ NGUYÊN các đỉnh (góc sắc).</summary>
        public static List<Vector2> Densify(List<Vector2> poly, float spacing = 0.05f)
        {
            var result = new List<Vector2>();
            if (poly.Count == 0) return result;
            result.Add(poly[0]);
            for (int i = 1; i < poly.Count; i++)
            {
                Vector2 a = poly[i - 1], b = poly[i];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / spacing));
                for (int k = 1; k <= n; k++) result.Add(Vector2.Lerp(a, b, k / (float)n));
            }
            return result;
        }
}
}
