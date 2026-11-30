using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Shapes;
using P = VeCuChiTay.Shapes.StrokeCleaner.P;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// StrokeCleaner (C#) phải cho kết quả TRÙNG ml/quickdraw_ml/cleaning.py (file golden ml/golden/cleaning_golden.txt:
    /// nét Quick, Draw! + nét giả lập vẽ tay) — CNN được train trên nét đã làm sạch bằng bản Python.
    /// </summary>
    public class StrokeCleanerTests
    {
        class Item { public string Name; public List<List<P>> In = new List<List<P>>(), Out = new List<List<P>>(); }

        static List<P> ParsePoints(string[] parts)
        {
            var l = new List<P>();
            for (int i = 1; i + 1 < parts.Length; i += 2)
                l.Add(new P(double.Parse(parts[i], CultureInfo.InvariantCulture), double.Parse(parts[i + 1], CultureInfo.InvariantCulture)));
            return l;
        }

        static List<Item> ReadGolden()
        {
            var items = new List<Item>();
            Item cur = null;
            foreach (var line in File.ReadAllLines("ml/golden/cleaning_golden.txt"))
            {
                var parts = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].StartsWith("#")) continue;
                if (parts[0] == "drawing") cur = new Item { Name = parts[1] };
                else if (parts[0] == "stroke") cur.In.Add(ParsePoints(parts));
                else if (parts[0] == "clean") cur.Out.Add(ParsePoints(parts));
                else if (parts[0] == "end") items.Add(cur);
            }
            return items;
        }

        [Test]
        public void MatchesPythonGolden()
        {
            var items = ReadGolden();
            Assert.GreaterOrEqual(items.Count, 10);
            foreach (var it in items)
            {
                var got = StrokeCleaner.Clean(it.In);
                Assert.AreEqual(it.Out.Count, got.Count, it.Name + ": số nét");
                for (int s = 0; s < got.Count; s++)
                {
                    Assert.AreEqual(it.Out[s].Count, got[s].Count, $"{it.Name}: số điểm nét {s}");
                    for (int i = 0; i < got[s].Count; i++)
                    {
                        Assert.AreEqual(it.Out[s][i].X, got[s][i].X, 1e-6, $"{it.Name} nét {s} điểm {i} x");
                        Assert.AreEqual(it.Out[s][i].Y, got[s][i].Y, 1e-6, $"{it.Name} nét {s} điểm {i} y");
                    }
                }
            }
        }

        [Test]
        public void RemovesHook_MergesBrokenStroke_DropsStrayDot()
        {
            // Móc ở hai đầu đường ngang bị cắt: điểm đầu/cuối nằm gần trục y = 0
            var hook = StrokeCleaner.Clean(new List<List<Vector2>>
                { new List<Vector2> { new Vector2(5, 6), new Vector2(0, 0), new Vector2(50, 0), new Vector2(100, 0), new Vector2(96, -5) } });
            Assert.AreEqual(1, hook.Count);
            Assert.Less(Mathf.Abs(hook[0][0].y), 1.5f);
            Assert.Less(Mathf.Abs(hook[0][hook[0].Count - 1].y), 1.5f);

            var broken = StrokeCleaner.Clean(new List<List<Vector2>>
                { new List<Vector2> { new Vector2(0, 0), new Vector2(40, 0) }, new List<Vector2> { new Vector2(41, 0), new Vector2(100, 0) } });
            Assert.AreEqual(1, broken.Count, "nét đứt được nối lại");

            var stray = StrokeCleaner.Clean(new List<List<Vector2>>
            {
                new List<Vector2> { new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100) },
                new List<Vector2> { new Vector2(50, 50), new Vector2(50.4f, 50) },
            });
            Assert.AreEqual(1, stray.Count, "chấm lạc bị bỏ");
        }

        [Test]
        public void KeepsSeparateStrokes_AndSinglePoint()
        {
            var plus = StrokeCleaner.Clean(new List<List<Vector2>>
                { new List<Vector2> { new Vector2(50, 0), new Vector2(50, 100) }, new List<Vector2> { new Vector2(0, 50), new Vector2(100, 50) } });
            Assert.AreEqual(2, plus.Count);
            var dot = StrokeCleaner.Clean(new List<List<Vector2>> { new List<Vector2> { new Vector2(10, 10) } });
            Assert.AreEqual(1, dot.Count);
            Assert.AreEqual(1, dot[0].Count);
        }
    }
}
