using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.AI;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// So bản C# với bản Python của rasterizer qua file golden (ml/golden/rasterizer_golden.txt, sinh bởi
    /// `python -m quickdraw_ml golden`). Sai số cho phép 1e-5 (golden làm tròn 6 chữ số).
    /// </summary>
    public class DrawingRasterizerTests
    {
        const string GoldenPath = "ml/golden/rasterizer_golden.txt";

        class GoldenItem
        {
            public string Name;
            public List<DrawingRasterizer.ImageStroke> Strokes = new List<DrawingRasterizer.ImageStroke>();
            public float[] Pixels;
        }

        static List<GoldenItem> ReadGolden()
        {
            var items = new List<GoldenItem>();
            GoldenItem cur = null;
            var inv = CultureInfo.InvariantCulture;
            foreach (var line in File.ReadAllLines(GoldenPath))
            {
                var parts = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].StartsWith("#")) continue;
                switch (parts[0])
                {
                    case "drawing": cur = new GoldenItem { Name = parts[1] }; break;
                    case "stroke":
                        int n = (parts.Length - 1) / 2;
                        var x = new double[n];
                        var y = new double[n];
                        for (int i = 0; i < n; i++)
                        {
                            x[i] = double.Parse(parts[1 + 2 * i], inv);
                            y[i] = double.Parse(parts[2 + 2 * i], inv);
                        }
                        cur.Strokes.Add(new DrawingRasterizer.ImageStroke(x, y));
                        break;
                    case "pixels":
                        cur.Pixels = new float[parts.Length - 1];
                        for (int i = 1; i < parts.Length; i++) cur.Pixels[i - 1] = float.Parse(parts[i], inv);
                        break;
                    case "end": items.Add(cur); break;
                }
            }
            return items;
        }

        [Test]
        public void MatchesPythonGolden()
        {
            Assert.IsTrue(File.Exists(GoldenPath), "Thiếu file golden — chạy: cd ml && python -m quickdraw_ml golden");
            var items = ReadGolden();
            Assert.GreaterOrEqual(items.Count, 7);
            foreach (var it in items)
            {
                var img = DrawingRasterizer.Rasterize(it.Strokes);
                Assert.AreEqual(it.Pixels.Length, img.Length, it.Name);
                float maxDiff = 0f;
                for (int i = 0; i < img.Length; i++) maxDiff = Mathf.Max(maxDiff, Mathf.Abs(img[i] - it.Pixels[i]));
                Assert.Less(maxDiff, 1e-5f, $"{it.Name}: sai khác tối đa {maxDiff}");
            }
        }

        [Test]
        public void FromWorld_FlipsY()
        {
            // Đường chéo đi LÊN trong Unity phải thành đi XUỐNG trong ảnh → điểm cuối ở hàng trên cùng
            var world = new List<List<Vector2>> { new List<Vector2> { new Vector2(0, 0), new Vector2(10, 10) } };
            var img = DrawingRasterizer.Rasterize(DrawingRasterizer.FromWorld(world));
            Assert.Greater(img[2 * 28 + 25], 0.5f, "góc trên-phải phải có nét");
            Assert.Greater(img[25 * 28 + 2], 0.5f, "góc dưới-trái phải có nét");
            Assert.AreEqual(0f, img[2 * 28 + 2], "góc trên-trái trống");
        }

        [Test]
        public void ReusesOutputBuffer()
        {
            var buf = new float[28 * 28];
            buf[0] = 5f;
            var s = new List<DrawingRasterizer.ImageStroke> { new DrawingRasterizer.ImageStroke(new double[] { 0, 1 }, new double[] { 0, 1 }) };
            Assert.AreSame(buf, DrawingRasterizer.Rasterize(s, buf));
            Assert.LessOrEqual(buf[0], 1f);
        }
    }
}
