using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Play;
using VeCuChiTay.Recognition;
using VeCuChiTay.Challenge;

namespace VeCuChiTay.Tests
{
    public class StrokeJudgeTests
    {
        static List<Vector2> Line(Vector2 a, Vector2 b, int n, float noise = 0f, int seed = 1)
        {
            var rnd = new System.Random(seed);
            var r = new List<Vector2>();
            for (int i = 0; i < n; i++)
                r.Add(Vector2.Lerp(a, b, i / (float)(n - 1)) + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * noise);
            return r;
        }

        [Test]
        public void GoodTrace_Passes_EvenReversed()
        {
            var target = Line(new Vector2(-3, 0), new Vector2(3, 0), 60);
            var player = Line(new Vector2(3, 0.1f), new Vector2(-3, -0.1f), 80, 0.2f);
            var v = StrokeJudge.Judge(player, target, 0.5f, 0.6f);
            Assert.IsTrue(v.Passed, $"d={v.MeanDistance} cov={v.Coverage}");
            Assert.Greater(v.Accuracy, 0.7f);
        }

        [Test]
        public void FarTrace_Fails()
        {
            var target = Line(new Vector2(-3, 0), new Vector2(3, 0), 60);
            var player = Line(new Vector2(-3, 1.5f), new Vector2(3, 1.5f), 60);
            Assert.IsFalse(StrokeJudge.Judge(player, target, 0.5f, 0.6f).Passed);
        }

        [Test]
        public void HalfTrace_FailsCoverage()
        {
            var target = Line(new Vector2(-3, 0), new Vector2(3, 0), 60);
            var player = Line(new Vector2(-3, 0), new Vector2(0, 0), 30);
            var v = StrokeJudge.Judge(player, target, 0.5f, 0.6f);
            Assert.IsFalse(v.Passed);
            Assert.Less(v.Coverage, 0.6f);
        }

        [Test]
        public void Tap_IsIgnored_NotFailed()
        {
            var target = Line(new Vector2(-3, 0), new Vector2(3, 0), 60);
            var v = StrokeJudge.Judge(new List<Vector2> { new Vector2(0, 0) }, target, 0.5f, 0.6f);
            Assert.IsTrue(v.TooShort);
        }

        [Test]
        public void DotTarget_AcceptsTap()
        {
            var dot = new List<Vector2> { new Vector2(1, 1), new Vector2(1, 1.05f) };
            var v = StrokeJudge.Judge(new List<Vector2> { new Vector2(1.1f, 1f), new Vector2(1.12f, 1.02f) }, dot, 0.5f, 0.6f);
            Assert.IsTrue(v.Passed);
        }

        [Test]
        public void LevelScore_AlwaysAtLeastOneStar()
        {
            Assert.AreEqual(1, StrokeJudge.LevelScore(new List<float> { 0.1f, 0.2f }, 10).stars);
            Assert.AreEqual(3, StrokeJudge.LevelScore(new List<float> { 0.95f, 0.9f }, 0).stars);
            Assert.AreEqual(2, StrokeJudge.LevelScore(new List<float> { 0.95f, 0.9f }, 5).stars);
        }
    
        /// <summary>
        /// Mô phỏng bé tô theo mọi ký tự / hình ở kích thước màn (cao ~6 đơn vị) với rung tay ±0.15 đơn vị:
        /// mọi nét phải ĐẠT ở độ khó Dễ và Vừa (≥ 97%), kể cả dấu mũ, dấu chấm.
        /// </summary>
        [Test]
        public void ChildLikeTracing_PassesOnEasyAndMedium()
        {
            foreach (var diff in new[] { 0, 1 })
            {
                int total = 0, passed = 0;
                var failed = new List<string>();
                foreach (var g in StrokeFont.All)
                {
                    var targets = new List<List<Vector2>>();
                    foreach (var st in g.Strokes)
                    {
                        var t = new List<Vector2>();
                        foreach (var p in st) t.Add(p * 6f);
                        targets.Add(TemplateLibrary.Densify(t));
                    }
                    float size = Mathf.Max(1f, RecognitionPipeline.BoundsOf(targets).size.magnitude);
                    float tol = GameConfig.TraceTolerance[diff] * size;
                    for (int i = 0; i < targets.Count; i++)
                    {
                        var rnd = new System.Random(i * 31 + g.Id.Length * 7 + diff);
                        var player = new List<Vector2>();
                        float ph = (float)rnd.NextDouble() * 6f;
                        for (int k = 0; k < targets[i].Count; k++)
                        {
                            float tt = k / (float)targets[i].Count;
                            player.Add(targets[i][k] + new Vector2(Mathf.Sin(tt * 6f + ph), Mathf.Cos(tt * 5f + ph)) * 0.1f +
                                       new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 0.1f);
                        }
                        var v = StrokeJudge.Judge(player, targets[i], tol, GameConfig.TraceCoverage[diff]);
                        total++;
                        if (v.Passed) passed++;
                        else failed.Add($"{g.Id}#{i + 1}(d={v.MeanDistance:0.00},c={v.Coverage:0.00},tol={tol:0.00})");
                    }
                }
                float rate = passed / (float)total;
                Assert.GreaterOrEqual(rate, 0.97f, $"Độ khó {diff}: {passed}/{total}. Trượt: {string.Join(", ", failed)}");
            }
        }
    }
}
