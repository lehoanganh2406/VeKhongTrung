using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Cục tẩy kiểu iPad (tẩy theo điểm, không xóa cả nét): đầu tẩy là hình tròn bán kính r quét theo đoạn a→b
    /// (vị trí ngón tay khung trước → khung này, để kéo nhanh không bỏ sót). Thuật toán cho một nét:
    /// 1) Loại nhanh: không đoạn nào của nét cách đoạn a→b ≤ r → nét không bị chạm (trả null).
    /// 2) Chia nhỏ những đoạn nằm gần đầu tẩy (bước r/4) để vết cắt khớp mép hình tròn — nét đã nắn (hình vuông chỉ
    ///    có 5 điểm) cũng bị cắt đúng chỗ; đoạn ở xa giữ nguyên số điểm.
    /// 3) Bỏ các điểm nằm trong vùng tẩy → nét tách thành các khúc còn lại (mỗi khúc ≥ 2 điểm; chấm lẻ bị bỏ).
    /// Hàm thuần (không gọi API native) → test EditMode / chạy ngoài Unity.
    /// </summary>
    public static class StrokeEraser
    {
        /// <summary>Khoảng cách từ điểm p tới đoạn a–b.</summary>
        public static float PointSegment(Vector2 p, Vector2 a, Vector2 b) => Shapes.StrokeMath.DistancePointSegment(p, a, b);

        /// <summary>Khoảng cách nhỏ nhất giữa hai đoạn p–q và a–b (cắt nhau → 0).</summary>
        public static float SegmentSegment(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            if (Intersect(p, q, a, b)) return 0f;
            return Mathf.Min(Mathf.Min(PointSegment(p, a, b), PointSegment(q, a, b)),
                             Mathf.Min(PointSegment(a, p, q), PointSegment(b, p, q)));
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        static bool Intersect(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            float d1 = Cross(a, b, p), d2 = Cross(a, b, q), d3 = Cross(p, q, a), d4 = Cross(p, q, b);
            return (d1 > 0f) != (d2 > 0f) && (d3 > 0f) != (d4 > 0f) && d1 != 0f && d2 != 0f && d3 != 0f && d4 != 0f;
        }

        /// <summary>Nét có bị đầu tẩy (tròn bán kính r quét theo a→b) chạm vào không.</summary>
        public static bool Touches(IList<Vector2> pts, Vector2 a, Vector2 b, float r)
        {
            if (pts == null || pts.Count == 0) return false;
            if (pts.Count == 1) return PointSegment(pts[0], a, b) <= r;
            for (int i = 1; i < pts.Count; i++)
                if (SegmentSegment(pts[i - 1], pts[i], a, b) <= r) return true;
            return false;
        }

        /// <summary>
        /// Tẩy một nét. null = không chạm (giữ nguyên nét); ngược lại = các khúc còn lại (rỗng = cả nét bị xóa).
        /// </summary>
        public static List<List<Vector2>> Erase(IList<Vector2> pts, Vector2 a, Vector2 b, float r)
        {
            if (!Touches(pts, a, b, r)) return null;
            var pieces = new List<List<Vector2>>();
            if (pts.Count == 1) return pieces;   // chấm tròn → xóa hẳn

            // Chia nhỏ đoạn gần đầu tẩy để vết cắt nằm sát mép hình tròn
            float step = Mathf.Max(r * 0.25f, 1e-4f);
            var dense = new List<Vector2>(pts.Count + 16) { pts[0] };
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 p = pts[i - 1], q = pts[i];
                float len = Vector2.Distance(p, q);
                if (len > step && SegmentSegment(p, q, a, b) <= r + step)
                {
                    int n = Mathf.Min(2000, Mathf.CeilToInt(len / step));
                    for (int k = 1; k < n; k++) dense.Add(Vector2.Lerp(p, q, k / (float)n));
                }
                dense.Add(q);
            }

            // Giữ các khúc nằm ngoài vùng tẩy
            List<Vector2> run = null;
            foreach (var p in dense)
            {
                if (PointSegment(p, a, b) > r)
                {
                    (run ??= new List<Vector2>()).Add(p);
                    continue;
                }
                if (run != null && run.Count >= 2) pieces.Add(run);
                run = null;
            }
            if (run != null && run.Count >= 2) pieces.Add(run);
            return pieces;
        }
    }
}
