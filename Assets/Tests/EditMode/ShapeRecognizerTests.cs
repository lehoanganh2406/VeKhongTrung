using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Kiểm thử ShapeRecognizer với dữ liệu nhiễu (mô phỏng rung tay).
    /// Mỗi hình chạy nhiều seed khác nhau (điểm bắt đầu, nhiễu, độ hở khác nhau).
    /// </summary>
    public class ShapeRecognizerTests
    {
        const float Noise = 0.06f;   // ~2% kích thước hình (hình cỡ 3-4 đơn vị)
        static readonly int[] Seeds = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        readonly ShapeRecognizer _rec = new ShapeRecognizer();

        /// <summary>Kiểm tra loại hình; thông điệp lỗi kèm các số đo trung gian để dễ chỉnh ngưỡng.</summary>
        void AssertShape(ShapeType expected, List<Vector2> pts)
        {
            var r = _rec.Recognize(pts);
            Assert.AreEqual(expected, r.Type, r.ToString());
        }

        [Test]
        public void Line_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            var pts = NoisyShapes.Line(new Vector2(-3, -1), new Vector2(3, 1.5f), Noise, seed);
            AssertShape(ShapeType.Line, pts);
        }

        [Test]
        public void Circle_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            var pts = NoisyShapes.Ellipse(new Vector2(1, -0.5f), 2f, 2f, 0f, Noise, seed);
            AssertShape(ShapeType.Circle, pts);
        }

        [Test]
        public void Ellipse_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            var pts = NoisyShapes.Ellipse(Vector2.zero, 3f, 1.5f, 25f, Noise, seed);
            AssertShape(ShapeType.Ellipse, pts);
        }

        [Test]
        public void Triangle_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            var v = new List<Vector2> { new Vector2(-2, -1.5f), new Vector2(2.2f, -1.4f), new Vector2(0.1f, 2f) };
            AssertShape(ShapeType.Triangle, NoisyShapes.Polygon(v, Noise, seed));
        }

        [Test]
        public void Rectangle_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            AssertShape(ShapeType.Rectangle, NoisyShapes.Rect(4.5f, 2.2f, 15f, Noise, seed));
        }

        [Test]
        public void Square_IsRecognized([ValueSource(nameof(Seeds))] int seed)
        {
            AssertShape(ShapeType.Square, NoisyShapes.Rect(3.2f, 3f, -8f, Noise, seed));
        }

        [Test]
        public void SkewedQuad_IsQuadrilateral([ValueSource(nameof(Seeds))] int seed)
        {
            // Hình bình hành nghiêng (góc ~60°/120°) → tứ giác nhưng không phải chữ nhật
            var v = new List<Vector2> { new Vector2(-2.5f, -1.2f), new Vector2(1.5f, -1.2f), new Vector2(2.8f, 1.2f), new Vector2(-1.2f, 1.2f) };
            AssertShape(ShapeType.Quadrilateral, NoisyShapes.Polygon(v, Noise, seed));
        }

        [Test]
        public void OpenArc_IsUnknown([ValueSource(nameof(Seeds))] int seed)
        {
            // Nửa đường tròn: hở, không thẳng → giữ nét gốc
            var rnd = new System.Random(seed);
            var pts = new List<Vector2>();
            for (int i = 0; i <= 80; i++)
            {
                float a = Mathf.PI * i / 80f;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2f +
                        new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * Noise);
            }
            var r = _rec.Recognize(pts);
            Assert.AreEqual(ShapeType.Unknown, r.Type);
            Assert.AreEqual(pts.Count, r.CleanPoints.Count, "Unknown phải giữ nguyên nét gốc");
        }

        [Test]
        public void Scribble_IsUnknown()
        {
            // Nét ngoằn ngoèo kín hình ngôi sao 5 cánh nhiều đỉnh → không phải hình cơ bản
            var v = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2 + i * Mathf.PI / 5;
                float r = i % 2 == 0 ? 2.5f : 1f;
                v.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            AssertShape(ShapeType.Unknown, NoisyShapes.Polygon(v, 0.03f, 42, 240));
        }

        [Test]
        public void TooFewPoints_IsUnknown()
        {
            Assert.AreEqual(ShapeType.Unknown, _rec.Recognize(new List<Vector2> { Vector2.zero }).Type);
            Assert.AreEqual(ShapeType.Unknown, _rec.Recognize(new List<Vector2>()).Type);
            Assert.AreEqual(ShapeType.Unknown, _rec.Recognize(null).Type);
        }

        [Test]
        public void CleanCircle_IsClosedAndHasCorrectRadius()
        {
            var pts = NoisyShapes.Ellipse(new Vector2(1, 1), 2f, 2f, 0f, Noise, 3);
            var r = _rec.Recognize(pts);
            Assert.AreEqual(ShapeType.Circle, r.Type);
            Assert.Less(Vector2.Distance(r.CleanPoints[0], r.CleanPoints[r.CleanPoints.Count - 1]), 1e-3f);
            foreach (var p in r.CleanPoints) Assert.AreEqual(2f, Vector2.Distance(p, new Vector2(1, 1)), 0.15f);
        }

        [Test]
        public void CleanSquare_HasEqualSidesAndRightAngles()
        {
            var r = _rec.Recognize(NoisyShapes.Rect(3f, 3.1f, 12f, Noise, 5));
            Assert.AreEqual(ShapeType.Square, r.Type);
            // Đường kín: 4 đỉnh + điểm chiếu đầu/cuối
            var corners = StrokeMath.SimplifyClosed(r.CleanPoints, 0.05f, 170f, 0.1f);
            Assert.AreEqual(4, corners.Count);
            for (int i = 0; i < 4; i++)
            {
                float ang = StrokeMath.AngleAt(corners[(i + 3) % 4], corners[i], corners[(i + 1) % 4]);
                Assert.AreEqual(90f, ang, 0.5f);
                Assert.AreEqual(Vector2.Distance(corners[0], corners[1]), Vector2.Distance(corners[i], corners[(i + 1) % 4]), 0.01f);
            }
        }
    }
}
