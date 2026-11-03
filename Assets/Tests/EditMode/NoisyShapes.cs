using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Sinh dữ liệu nét vẽ "giống tay người" để test: hình chuẩn + rung ngẫu nhiên (nhiễu trắng)
    /// + lắc lư tần số thấp + điểm đầu ngẫu nhiên + hở/vượt ở chỗ khép kín. Dùng seed cố định để lặp lại được.
    /// </summary>
    public static class NoisyShapes
    {
        /// <summary>Đa giác kín từ các đỉnh: lấy mẫu dày dọc chu vi, bắt đầu tại vị trí ngẫu nhiên.</summary>
        public static List<Vector2> Polygon(IList<Vector2> verts, float noise, int seed, int samples = 160)
        {
            var closed = new List<Vector2>(verts) { verts[0] };
            return ClosedPath(closed, noise, seed, samples);
        }

        public static List<Vector2> Ellipse(Vector2 c, float a, float b, float angleDeg, float noise, int seed, int samples = 160)
        {
            var pts = new List<Vector2>();
            float th = angleDeg * Mathf.Deg2Rad;
            Vector2 ax = new Vector2(Mathf.Cos(th), Mathf.Sin(th)), ay = new Vector2(-ax.y, ax.x);
            for (int i = 0; i <= 256; i++)
            {
                float t = 2f * Mathf.PI * i / 256;
                pts.Add(c + ax * (a * Mathf.Cos(t)) + ay * (b * Mathf.Sin(t)));
            }
            return ClosedPath(pts, noise, seed, samples);
        }

        public static List<Vector2> Line(Vector2 a, Vector2 b, float noise, int seed, int samples = 80)
        {
            var rnd = new System.Random(seed);
            var pts = new List<Vector2>();
            float phase = (float)rnd.NextDouble() * 6.28f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                pts.Add(Vector2.Lerp(a, b, t) + Jitter(rnd, noise, t, phase));
            }
            return pts;
        }

        public static List<Vector2> Rect(float w, float h, float angleDeg, float noise, int seed)
        {
            float th = angleDeg * Mathf.Deg2Rad;
            Vector2 ax = new Vector2(Mathf.Cos(th), Mathf.Sin(th)), ay = new Vector2(-ax.y, ax.x);
            var v = new List<Vector2>
            {
                ax * (-w / 2) + ay * (-h / 2), ax * (w / 2) + ay * (-h / 2),
                ax * (w / 2) + ay * (h / 2), ax * (-w / 2) + ay * (h / 2),
            };
            return Polygon(v, noise, seed);
        }

        /// <summary>Đi dọc đường kín từ vị trí ngẫu nhiên, kết thúc lệch ±4% chu vi (hở hoặc vượt).</summary>
        static List<Vector2> ClosedPath(List<Vector2> closed, float noise, int seed, int samples)
        {
            var rnd = new System.Random(seed);
            float total = 0f;
            for (int i = 1; i < closed.Count; i++) total += Vector2.Distance(closed[i - 1], closed[i]);
            float start = (float)rnd.NextDouble() * total;
            float extra = ((float)rnd.NextDouble() * 2f - 1f) * 0.04f * total;
            float phase = (float)rnd.NextDouble() * 6.28f;
            var result = new List<Vector2>();
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                float s = start + t * (total + extra);
                result.Add(PointAt(closed, total, s) + Jitter(rnd, noise, t, phase));
            }
            return result;
        }

        static Vector2 PointAt(List<Vector2> closed, float total, float s)
        {
            s = Mathf.Repeat(s, total);
            for (int i = 1; i < closed.Count; i++)
            {
                float d = Vector2.Distance(closed[i - 1], closed[i]);
                if (s <= d) return Vector2.Lerp(closed[i - 1], closed[i], d > 0 ? s / d : 0f);
                s -= d;
            }
            return closed[closed.Count - 1];
        }

        static Vector2 Jitter(System.Random rnd, float noise, float t, float phase)
        {
            float wx = Mathf.Sin(t * 9f + phase) * noise * 0.8f;
            float wy = Mathf.Cos(t * 7f + phase * 1.3f) * noise * 0.8f;
            float jx = ((float)rnd.NextDouble() * 2f - 1f) * noise;
            float jy = ((float)rnd.NextDouble() * 2f - 1f) * noise;
            return new Vector2(wx + jx, wy + jy);
        }
    }
}
