using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Challenge;

namespace VeCuChiTay.Tests
{
    public class ScoreCalculatorTests
    {
        static readonly int[] Levels = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };

        static List<IList<Vector2>> Copy(TemplateShape t, Vector2 offset, float noise, int seed)
        {
            var rnd = new System.Random(seed);
            var result = new List<IList<Vector2>>();
            foreach (var s in t.Strokes)
            {
                var c = new List<Vector2>();
                foreach (var p in s)
                    c.Add(p + offset + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 2f * noise);
                result.Add(c);
            }
            return result;
        }

        [Test]
        public void TemplateLibrary_HasNineLevelsInsideScreen()
        {
            Assert.AreEqual(9, TemplateLibrary.Count);
            foreach (var t in TemplateLibrary.All)
            {
                Assert.Greater(t.Strokes.Count, 0, t.Name);
                foreach (var p in t.AllPoints())
                {
                    Assert.Less(Mathf.Abs(p.x), 8f, t.Name);
                    Assert.Less(Mathf.Abs(p.y), 4.1f, t.Name);
                }
            }
            Assert.Greater(TemplateLibrary.All[6].Strokes.Count, 1, "Ngôi nhà nhiều nét");
            Assert.Greater(TemplateLibrary.All[8].Strokes.Count, 1, "Chữ A nhiều nét");
        }

        [Test]
        public void PerfectTrace_ThreeStars([ValueSource(nameof(Levels))] int level)
        {
            var t = TemplateLibrary.All[level];
            var r = ScoreCalculator.Compute(t, Copy(t, Vector2.zero, 0.03f, level));
            Assert.AreEqual(3, r.Stars, $"{t.Name}: acc={r.Accuracy:0} cov={r.Coverage:0} score={r.Score:0}");
            Assert.Greater(r.Coverage, 95f);
        }

        [Test]
        public void ShiftedTrace_LowerScore()
        {
            var t = TemplateLibrary.All[1];
            var good = ScoreCalculator.Compute(t, Copy(t, Vector2.zero, 0.03f, 1));
            var bad = ScoreCalculator.Compute(t, Copy(t, new Vector2(0.6f, 0f), 0.03f, 1));
            var awful = ScoreCalculator.Compute(t, Copy(t, new Vector2(2.5f, 0f), 0.03f, 1));
            Assert.Greater(good.Score, bad.Score);
            Assert.Greater(bad.Score, awful.Score);
            Assert.Less(awful.Stars, 2);
        }

        [Test]
        public void NothingDrawn_ZeroScore()
        {
            var r = ScoreCalculator.Compute(TemplateLibrary.All[0], new List<IList<Vector2>>());
            Assert.AreEqual(0f, r.Score);
            Assert.AreEqual(0, r.Stars);
        }

        [Test]
        public void TinyDotOnTemplate_DoesNotEarnStars()
        {
            var t = TemplateLibrary.All[2];
            var dot = new List<IList<Vector2>> { new List<Vector2> { t.Strokes[0][0], t.Strokes[0][3] } };
            var r = ScoreCalculator.Compute(t, dot);
            Assert.AreEqual(0, r.Stars, $"score={r.Score:0}");
        }

        [Test]
        public void StarThresholds()
        {
            Assert.AreEqual(3, ScoreCalculator.StarsFor(85f));
            Assert.AreEqual(2, ScoreCalculator.StarsFor(84.9f));
            Assert.AreEqual(2, ScoreCalculator.StarsFor(65f));
            Assert.AreEqual(1, ScoreCalculator.StarsFor(40f));
            Assert.AreEqual(0, ScoreCalculator.StarsFor(39.9f));
        }
    }
}
