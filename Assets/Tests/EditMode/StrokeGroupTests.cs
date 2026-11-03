using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    public class StrokeGroupTests
    {
        static List<Vector2> Seg(float x0, float y0, float x1, float y1) => new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y1) };

        [Test]
        public void MatchStrokes_PairsByProximity()
        {
            var src = new List<List<Vector2>> { Seg(5, 5, 6, 6), Seg(0, 0, 1, 1) };
            var dst = new List<List<Vector2>> { Seg(0, 0.1f, 1, 1.1f), Seg(5, 5.2f, 6, 6.2f), Seg(10, 10, 11, 11) };
            var pairs = ShapeBeautifier.MatchStrokes(src, dst);
            Assert.AreEqual(1, pairs[0]);
            Assert.AreEqual(0, pairs[1]);
            Assert.AreEqual(-1, pairs[2], "Nét chuẩn thừa không có cặp");
        }

        [Test]
        public void PDollar_IsStrokeOrderAndDirectionInvariant()
        {
            var rec = new PDollarRecognizer();
            var a = StrokeFont.Get("U:A");
            rec.AddTemplate(a.Id, a.Strokes);
            rec.AddTemplate("U:H", StrokeFont.Get("U:H").Strokes);
            var shuffled = new List<List<Vector2>>();
            for (int i = a.Strokes.Count - 1; i >= 0; i--)
            {
                var s = new List<Vector2>(a.Strokes[i]);
                s.Reverse();
                shuffled.Add(s);
            }
            var m = rec.Recognize(shuffled);
            Assert.AreEqual("U:A", m[0].Label);
            Assert.Greater(m[0].Score, 0.85f);
        }

        [Test]
        public void Resample_GivesDiacriticsMinimumPoints()
        {
            var g = StrokeFont.Get("L:ô");
            var pts = PDollarRecognizer.Resample(g.Strokes, 32, 3);
            Assert.AreEqual(32, pts.Count);
            int hat = 0;
            foreach (var p in pts) if (p.StrokeId == 1) hat++;
            Assert.GreaterOrEqual(hat, 3, "Dấu mũ phải có ít nhất 3 điểm");
        }
    }
}
