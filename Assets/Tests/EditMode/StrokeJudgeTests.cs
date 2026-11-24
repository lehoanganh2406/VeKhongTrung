using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Play;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    /// <summary>Chấm bức vẽ tự do theo hình mẫu (StrokeJudge.JudgeDrawing).</summary>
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

        /// <summary>Hình mẫu chữ "T" cao 6 đơn vị: 2 nét.</summary>
        static List<List<Vector2>> T() => new List<List<Vector2>>
        {
            StrokeMath.Densify(new List<Vector2> { new Vector2(-3, 6), new Vector2(3, 6) }),
            StrokeMath.Densify(new List<Vector2> { new Vector2(0, 6), new Vector2(0, 0) }),
        };

        static float Size(List<List<Vector2>> t) => Mathf.Max(1f, RecognitionPipeline.BoundsOf(t).size.magnitude);

        /// <summary>Nét "bé" vẽ theo mẫu: rung tay hình sin + nhiễu ±amp.</summary>
        static List<Vector2> Shaky(List<Vector2> target, float amp, int seed)
        {
            var rnd = new System.Random(seed);
            float ph = (float)rnd.NextDouble() * 6f;
            var r = new List<Vector2>();
            for (int k = 0; k < target.Count; k++)
            {
                float tt = k / (float)target.Count;
                r.Add(target[k] + new Vector2(Mathf.Sin(tt * 6f + ph), Mathf.Cos(tt * 5f + ph)) * amp +
                      new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * amp);
            }
            return r;
        }

        [Test]
        public void FullDrawing_AnyOrderAndDirection_Passes()
        {
            var t = T();
            // Vẽ nét dọc trước, ngược chiều; nét ngang chia làm 2 nét
            var player = new List<List<Vector2>>
            {
                Line(new Vector2(0, 0), new Vector2(0, 6), 60, 0.15f),
                Line(new Vector2(3, 6.05f), new Vector2(0, 6f), 30, 0.15f, 2),
                Line(new Vector2(-3, 5.95f), new Vector2(0.2f, 6f), 30, 0.15f, 3),
            };
            var v = StrokeJudge.JudgeDrawing(player, t, Size(t), 1);
            Assert.IsTrue(v.Passed, $"cov={v.MinStrokeCoverage} prec={v.Precision}");
            Assert.AreEqual(0, v.Missing.Count);
            Assert.AreEqual(3, StrokeJudge.LevelScore(v, 0).stars);
        }

        [Test]
        public void MissingStroke_NotFinished()
        {
            var t = T();
            var player = new List<List<Vector2>> { Line(new Vector2(-3, 6), new Vector2(3, 6), 60, 0.1f) };
            var v = StrokeJudge.JudgeDrawing(player, t, Size(t), 0);
            Assert.IsFalse(v.Passed, "thiếu nét dọc mà vẫn đạt");
            Assert.Less(v.StrokeCoverage[1], 0.2f);
            Assert.Greater(v.Missing.Count, 0);
        }

        [Test]
        public void HalfDrawnStroke_NotFinished_EvenOnEasy()
        {
            var t = T();
            var player = new List<List<Vector2>>
            {
                Line(new Vector2(-3, 6), new Vector2(3, 6), 60),
                Line(new Vector2(0, 6), new Vector2(0, 3), 30),   // mới được nửa nét dọc
            };
            var v = StrokeJudge.JudgeDrawing(player, t, Size(t), 0);
            Assert.IsFalse(v.Passed);
            Assert.Less(v.StrokeCoverage[1], 0.7f);
            // Đoạn còn thiếu nằm ở nửa dưới nét dọc
            foreach (var part in v.Missing) foreach (var p in part) Assert.Less(p.y, 3.5f);
        }

        [Test]
        public void Scribble_OverWholeArea_Fails()
        {
            var t = T();
            var rnd = new System.Random(5);
            var scribble = new List<Vector2>();
            for (int i = 0; i < 400; i++) scribble.Add(new Vector2((float)rnd.NextDouble() * 6f - 3f, (float)rnd.NextDouble() * 6f));
            var v = StrokeJudge.JudgeDrawing(new List<List<Vector2>> { scribble }, t, Size(t), 0);
            Assert.IsFalse(v.Passed, $"prec={v.Precision}");
            Assert.Less(v.Precision, GameConfig.TracePrecision[0]);
        }

        [Test]
        public void StrayStroke_IsReported_ByInputIndex()
        {
            var t = T();
            var player = new List<List<Vector2>>
            {
                new List<Vector2>(),                                     // nét rỗng bị bỏ qua nhưng chỉ số vẫn giữ
                Line(new Vector2(-3, 6), new Vector2(3, 6), 60),
                Line(new Vector2(0, 6), new Vector2(0, 0), 60),
                Line(new Vector2(4, 0), new Vector2(6, 4), 60),          // lạc ra ngoài
            };
            var v = StrokeJudge.JudgeDrawing(player, t, Size(t), 1);
            CollectionAssert.AreEqual(new[] { 3 }, v.StrayStrokes);
        }

        [Test]
        public void Empty_NotPassed()
        {
            var t = T();
            var v = StrokeJudge.JudgeDrawing(new List<List<Vector2>>(), t, Size(t), 0);
            Assert.IsFalse(v.Passed);
            Assert.IsTrue(v.Empty);
        }

        [Test]
        public void DotTarget_CoveredByTap()
        {
            var t = new List<List<Vector2>>
            {
                StrokeMath.Densify(new List<Vector2> { new Vector2(0, 0), new Vector2(0, 4) }),
                new List<Vector2> { new Vector2(0, 5.5f), new Vector2(0, 5.55f) },   // dấu chấm chữ i
            };
            var player = new List<List<Vector2>> { Line(new Vector2(0, 0), new Vector2(0, 4), 40), new List<Vector2> { new Vector2(0.1f, 5.5f) } };
            var v = StrokeJudge.JudgeDrawing(player, t, Size(t), 1);
            Assert.IsTrue(v.Passed, $"cov={v.MinStrokeCoverage}");
        }

        [Test]
        public void Retries_LowerStars_ButPassAlwaysGivesOne()
        {
            var good = new DrawingVerdict { Coverage = 0.98f, Precision = 0.97f, Accuracy = 0.8f };
            Assert.AreEqual(3, StrokeJudge.LevelScore(good, 0).stars);
            Assert.AreEqual(2, StrokeJudge.LevelScore(good, 3).stars);
            Assert.AreEqual(1, StrokeJudge.LevelScore(good, 20).stars);
        }

        /// <summary>
        /// Cắt đúng đoạn cuối (từ tỉ lệ `from`) của nét mẫu `index` mà KHÔNG rung tay vẫn đạt → đoạn đó nằm đè lên phần
        /// còn lại của hình (vd. "u", "đ": nét đi lên rồi xuống lại cùng đường) → nhìn hình vẫn đủ, không tính là vẽ dở.
        /// </summary>
        static bool CutIsRetraced(List<List<Vector2>> targets, int index, float from, float size, int diff)
        {
            var ideal = new List<List<Vector2>>(targets);
            var t = targets[index];
            ideal[index] = t.GetRange(0, Mathf.Max(1, (int)(t.Count * from)));
            return StrokeJudge.JudgeDrawing(ideal, targets, size, diff).Passed;
        }

        /// <summary>
        /// Mô phỏng bé vẽ đủ mọi ký tự / hình (cao ~6 đơn vị, rung tay ±0.1): phải ĐẠT ở Dễ và Vừa (≥ 97%);
        /// cùng bức vẽ nhưng BỎ nét cuối (ký tự ≥ 2 nét) hoặc bỏ 40% cuối nét dài nhất (1 nét) → KHÔNG được đạt.
        /// </summary>
        [Test]
        public void ChildLikeDrawing_FullPasses_IncompleteFails()
        {
            foreach (var diff in new[] { 0, 1 })
            {
                int total = 0, passed = 0, incompletePassed = 0;
                var failed = new List<string>();
                var leaked = new List<string>();
                foreach (var g in StrokeFont.All)
                {
                    var targets = new List<List<Vector2>>();
                    foreach (var st in g.Strokes)
                    {
                        var t = new List<Vector2>();
                        foreach (var p in st) t.Add(p * 6f);
                        targets.Add(StrokeMath.Densify(t));
                    }
                    float size = Size(targets);
                    var player = new List<List<Vector2>>();
                    for (int i = 0; i < targets.Count; i++) player.Add(Shaky(targets[i], 0.1f, i * 31 + g.Id.Length * 7 + diff));

                    var v = StrokeJudge.JudgeDrawing(player, targets, size, diff);
                    total++;
                    if (v.Passed) passed++;
                    else failed.Add($"{g.Id}(c={v.MinStrokeCoverage:0.00},p={v.Precision:0.00})");

                    // Bỏ dở: nét cuối (nếu dài) hoặc 40% cuối của nét dài nhất
                    var partial = new List<List<Vector2>>(player);
                    int longest = 0;
                    for (int i = 1; i < targets.Count; i++)
                        if (StrokeMath.PathLength(targets[i]) > StrokeMath.PathLength(targets[longest])) longest = i;
                    if (StrokeMath.PathLength(targets[longest]) < size * 0.2f) continue;   // ký tự toàn nét rất ngắn
                    var cut = player[longest];
                    int keep = Mathf.Max(1, (int)(cut.Count * 0.6f));
                    partial[longest] = cut.GetRange(0, keep);
                    // Phần bị cắt đè lên chính phần còn lại / nét khác (vd. "u": nét phải đi lên rồi xuống lại) → hình vẫn đủ, bỏ qua
                    if (CutIsRetraced(targets, longest, keep / (float)cut.Count, size, diff)) continue;
                    var pv = StrokeJudge.JudgeDrawing(partial, targets, size, diff);
                    if (pv.Passed) { incompletePassed++; leaked.Add($"{g.Id}[nét {longest + 1}/{targets.Count}, phủ {string.Join("/", System.Array.ConvertAll(pv.StrokeCoverage, c => c.ToString("0.00")))}]"); }
                }
                float rate = passed / (float)total;
                Assert.GreaterOrEqual(rate, 0.97f, $"Độ khó {diff}: {passed}/{total}. Trượt: {string.Join(", ", failed)}");
                Assert.AreEqual(0, incompletePassed, $"Độ khó {diff}: vẽ dở mà vẫn đạt: {string.Join(", ", leaked)}");
            }
        }
    }
}
