using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Hình vẽ tay "thật": góc BO TRÒN, cạnh hơi cong, rung, đầu–cuối hở/lố, xoay, điểm bắt đầu + chiều ngẫu nhiên.
    /// Lỗi cũ: tam giác ra giọt nước/tứ giác (~52% đúng), hình vuông ra hình tròn (~24% đúng) — RDP tách góc bo tròn thành
    /// 2 đỉnh và CV bán kính của hình vuông chỉ ~0.12. Bộ dò góc theo độ cong (ShapeRecognizer.CornerPolygon) sửa lỗi này.
    /// </summary>
    public class RoundedShapeTests
    {
        static readonly RecognitionPipeline Pipe = new RecognitionPipeline();

        static List<Vector2> Poly(Vector2[] corners, System.Random r, float round, float bulge, float gap)
        {
            int n = corners.Length;
            var pts = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % n];
                Vector2 nrm = new Vector2(-(b - a).y, (b - a).x).normalized;
                float bl = bulge * (float)(r.NextDouble() * 2 - 1);
                for (int k = 0; k < 30; k++)
                {
                    float t = k / 30f;
                    pts.Add(Vector2.Lerp(a, b, t) + nrm * Mathf.Sin(t * Mathf.PI) * bl * (b - a).magnitude);
                }
            }
            pts.Add(corners[0]);
            int w = Mathf.Max(0, (int)(round * 30));   // bo góc = trung bình trượt (cửa sổ theo bán kính)
            var sm = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 s = Vector2.zero;
                int c = 0;
                for (int j = -w; j <= w; j++)
                {
                    int q = i + j;
                    if (q < 0) q += pts.Count - 1;
                    if (q >= pts.Count) q -= pts.Count - 1;
                    s += pts[q];
                    c++;
                }
                sm.Add(s / c);
            }
            int cut = (int)(sm.Count * gap);
            if (cut > 0) sm = sm.GetRange(0, sm.Count - cut);
            else if (cut < 0) sm.AddRange(sm.GetRange(1, -cut));
            for (int i = 0; i < sm.Count; i++)
                sm[i] += new Vector2((float)(r.NextDouble() - .5), (float)(r.NextDouble() - .5)) * 0.03f;
            return sm;
        }

        static Vector2[] Corners(string kind, System.Random r)
        {
            float rot = (float)(r.NextDouble() * 2 - 1) * (kind == "tri" ? 25f : 12f) * Mathf.Deg2Rad;
            Vector2[] c = kind == "tri"
                ? new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2((float)(r.NextDouble() - .5) * 0.6f, (0.8f + 0.5f * (float)r.NextDouble()) * 1.6f) }
                : new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            int start = r.Next(c.Length);
            bool rev = r.Next(2) == 0;
            var o = new Vector2[c.Length];
            for (int i = 0; i < c.Length; i++)
            {
                var p = c[(start + (rev ? -i : i) + c.Length * 2) % c.Length];
                o[i] = new Vector2(p.x * Mathf.Cos(rot) - p.y * Mathf.Sin(rot), p.x * Mathf.Sin(rot) + p.y * Mathf.Cos(rot)) * 2f;
            }
            return o;
        }

        static float Rate(string kind, string expect, RecognizeKind mode, out string worst)
        {
            int ok = 0, n = 150;
            var wrong = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                var r = new System.Random(i * 7 + 3);
                var s = Poly(Corners(kind, r), r, 0.05f + 0.3f * (float)r.NextDouble(), 0.08f * (float)r.NextDouble(),
                    (float)(r.NextDouble() * 0.16 - 0.06));
                var res = Pipe.Recognize(new List<List<Vector2>> { s }, mode);
                if (res.IsRecognized && res.Id == expect) ok++;
                else
                {
                    string k = res.IsRecognized ? res.Id : "?";
                    wrong[k] = wrong.TryGetValue(k, out var v) ? v + 1 : 1;
                }
            }
            worst = string.Join(", ", new List<string>(wrong.Keys).ConvertAll(k => $"{k}×{wrong[k]}"));
            return ok / (float)n;
        }

        [Test]
        public void RoundedTriangle_StaysTriangle_NotDrop()
        {
            foreach (var mode in new[] { RecognizeKind.Shapes, RecognizeKind.Both })
            {
                float rate = Rate("tri", "S:triangle", mode, out string worst);
                Assert.GreaterOrEqual(rate, 0.85f, $"{mode}: tam giác góc tròn {rate:P0} — sai: {worst}");
                StringAssert.DoesNotContain("S:drop", worst, "Tam giác không được thành giọt nước");
            }
        }

        [Test]
        public void RoundedSquare_StaysSquare_NotCircle()
        {
            float rate = Rate("sq", "S:square", RecognizeKind.Shapes, out string worst);
            Assert.GreaterOrEqual(rate, 0.85f, $"hình vuông góc tròn {rate:P0} — sai: {worst}");
        }

        [Test]
        public void CornerPolygon_RejectsCircleAndRetracedStroke()
        {
            var circle = new List<Vector2>();
            for (int i = 0; i < 64; i++) circle.Add(new Vector2(Mathf.Cos(i / 64f * 6.283f), Mathf.Sin(i / 64f * 6.283f)) * 2f);
            ShapeRecognizer.CornerPolygon(circle, out float side, out _);
            Assert.Greater(side, GameConfig.PolygonSideTurnMax, "hình tròn cong đều → không phải đa giác");

            // Chữ T viết liền: gạch ngang rồi quay ngược về giữa, kéo xuống → nét gập/lõm → không phải tam giác
            var t = new List<Vector2>();
            for (int i = 0; i <= 20; i++) t.Add(new Vector2(-1 + i * 0.1f, 1));
            for (int i = 1; i <= 10; i++) t.Add(new Vector2(1 - i * 0.1f, 1));
            for (int i = 1; i <= 20; i++) t.Add(new Vector2(0, 1 - i * 0.1f));
            for (int i = 1; i <= 14; i++) t.Add(Vector2.Lerp(new Vector2(0, -1), new Vector2(-1, 1), i / 14f));
            var loop = StrokeMath.Resample(t, 64);
            loop.RemoveAt(loop.Count - 1);
            Assert.IsNull(ShapeRecognizer.CornerPolygon(loop, out _, out _));
        }
    }
}
