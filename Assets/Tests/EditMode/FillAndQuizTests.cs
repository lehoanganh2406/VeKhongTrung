using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Levels;
using VeCuChiTay.Play;

namespace VeCuChiTay.Tests
{
    /// <summary>Tô màu vùng kín (FloodFill) + chấm bài Kiểm tra (StrokeJudge.JudgeQuiz, chọn màn đã qua).</summary>
    public class FillAndQuizTests
    {
        static List<Vector2> Square(Vector2 c, float half, float gap = 0f)
        {
            // Vuông theo chiều kim đồng hồ, bỏ đoạn cuối dài `gap` (nét chưa khép)
            var pts = new List<Vector2>
            {
                c + new Vector2(-half, -half), c + new Vector2(-half, half), c + new Vector2(half, half),
                c + new Vector2(half, -half), c + new Vector2(-half + gap, -half),
            };
            return pts;
        }

        static (FloodFill.Grid g, bool[] barrier) Setup(float gapClose, params List<Vector2>[] strokes)
        {
            var g = FloodFill.MakeGrid(new Rect(-5, -5, 10, 10), 200);
            var barrier = new bool[g.W * g.H];
            foreach (var s in strokes) FloodFill.StampStroke(barrier, g, s, 0.06f + gapClose);
            return (g, barrier);
        }

        static int CountInside(FloodFill.Grid g, List<int> region, Rect r)
        {
            int n = 0;
            foreach (int i in region) if (r.Contains(g.CenterOf(i % g.W, i / g.W))) n++;
            return n;
        }

        [Test]
        public void ClosedSquare_FillsInsideOnly()
        {
            var (g, barrier) = Setup(0.1f, Square(Vector2.zero, 2f));
            var c = g.CellOf(Vector2.zero);
            var region = FloodFill.Region(barrier, null, g.W, g.H, c.x, c.y, 4);
            Assert.IsNotNull(region);
            var inner = new Rect(-2.2f, -2.2f, 4.4f, 4.4f);
            Assert.AreEqual(region.Count, CountInside(g, region, inner), "màu tràn ra ngoài hình vuông");
            Assert.Greater(region.Count, 0.8f * (4f / g.Cell) * (4f / g.Cell), "chưa tô kín bên trong");
        }

        [Test]
        public void SmallGap_IsBridged_LargeGapLeaks()
        {
            // Khe 0.15 < 2·(0.06 + 0.1) → vẫn kín
            var (g, barrier) = Setup(0.1f, Square(Vector2.zero, 2f, 0.15f));
            var c = g.CellOf(Vector2.zero);
            var region = FloodFill.Region(barrier, null, g.W, g.H, c.x, c.y, 0);
            Assert.AreEqual(region.Count, CountInside(g, region, new Rect(-2.2f, -2.2f, 4.4f, 4.4f)), "khe nhỏ phải được bịt");
            // Khe 1.0 → tràn ra ngoài
            (g, barrier) = Setup(0.1f, Square(Vector2.zero, 2f, 1f));
            region = FloodFill.Region(barrier, null, g.W, g.H, c.x, c.y, 0);
            Assert.Greater(region.Count - CountInside(g, region, new Rect(-2.2f, -2.2f, 4.4f, 4.4f)), 100, "khe lớn thì màu tràn");
        }

        [Test]
        public void Grow_ReachesUnderStroke_ButNotAcross()
        {
            var (g, barrier) = Setup(0.1f, Square(Vector2.zero, 2f));
            var c = g.CellOf(Vector2.zero);
            int grow = Mathf.CeilToInt(0.16f / g.Cell);
            var region = FloodFill.Region(barrier, null, g.W, g.H, c.x, c.y, grow);
            var onLine = g.CellOf(new Vector2(-2f, 0f));
            Assert.IsTrue(region.Contains(onLine.y * g.W + onLine.x), "màu phải lan tới dưới nét (không chừa viền trắng)");
            var outside = g.CellOf(new Vector2(-2.3f, 0f));
            Assert.IsFalse(region.Contains(outside.y * g.W + outside.x), "không được xuyên qua nét ra ngoài");
            Assert.IsNull(FloodFill.Region(barrier, null, g.W, g.H, onLine.x, onLine.y, 0), "chạm trúng nét → không tô");
            Assert.IsNotNull(FloodFill.NearestFree(barrier, null, g.W, g.H, onLine.x, onLine.y, grow + 2));
        }

        [Test]
        public void InsideMask_LimitsFillToPaper()
        {
            var (g, barrier) = Setup(0.1f);
            var inside = new bool[g.W * g.H];
            var paper = new Rect(-3, -3, 6, 6);
            for (int y = 0; y < g.H; y++) for (int x = 0; x < g.W; x++) inside[y * g.W + x] = paper.Contains(g.CenterOf(x, y));
            var c = g.CellOf(Vector2.zero);
            var region = FloodFill.Region(barrier, inside, g.W, g.H, c.x, c.y, 0);
            Assert.AreEqual(region.Count, CountInside(g, region, paper));
        }

        // ------------------------------------------------------------------ kiểm tra

        static List<List<Vector2>> Letter(Vector2 offset, float scale)
        {
            // Chữ "A": hai nét xiên + gạch ngang
            var a = new List<List<Vector2>>
            {
                new List<Vector2> { new Vector2(0, 0), new Vector2(0.5f, 1f) },
                new List<Vector2> { new Vector2(0.5f, 1f), new Vector2(1f, 0f) },
                new List<Vector2> { new Vector2(0.25f, 0.45f), new Vector2(0.75f, 0.45f) },
            };
            var r = new List<List<Vector2>>();
            foreach (var s in a)
            {
                var o = new List<Vector2>();
                foreach (var p in Shapes.StrokeMath.Densify(s)) o.Add(offset + p * scale);
                r.Add(o);
            }
            return r;
        }

        [Test]
        public void Quiz_DrawingAnywhereAnySize_Passes_WrongShapeFails()
        {
            var target = Letter(new Vector2(-2, -2), 4f);
            var smallElsewhere = Letter(new Vector2(3, 1), 1.3f);
            Assert.IsTrue(StrokeJudge.JudgeQuiz(smallElsewhere, target).Passed, "vẽ nhỏ ở chỗ khác vẫn phải đúng");
            // Hình vuông khác hẳn chữ A
            var square = new List<List<Vector2>> { Shapes.StrokeMath.Densify(Square(new Vector2(4, 4), 0.6f)) };
            Assert.IsFalse(StrokeJudge.JudgeQuiz(square, target).Passed, "hình khác hẳn không được tính đúng");
            // Thiếu gạch ngang
            var missing = Letter(new Vector2(0, 0), 2f);
            missing.RemoveAt(2);
            Assert.IsFalse(StrokeJudge.JudgeQuiz(missing, target).Passed, "thiếu một nét → chưa đúng");
        }

        [Test]
        public void QuizStars_ByCorrectCount()
        {
            Assert.AreEqual(3, StrokeJudge.QuizStars(5, 5));
            Assert.AreEqual(2, StrokeJudge.QuizStars(3, 5));
            Assert.AreEqual(1, StrokeJudge.QuizStars(1, 5));
            Assert.AreEqual(0, StrokeJudge.QuizStars(0, 5));
        }

        [Test]
        public void PickQuizLevels_OnlyPassed_Distinct_MixedThemes()
        {
            var themes = new List<ThemeDefinition>();
            var passed = new HashSet<string>();
            for (int t = 0; t < 3; t++)
            {
                var th = new ThemeDefinition { Id = "t" + t, Name = "T" + t };
                for (int i = 0; i < 6; i++)
                {
                    var l = new LevelDefinition { Id = $"t{t}_{i}", Name = "L", Index = i, Theme = th };
                    l.Strokes.Add(new List<Vector2> { Vector2.zero, Vector2.one });
                    th.Levels.Add(l);
                    if (i < 2) passed.Add(l.Id);   // mỗi chủ đề qua 2 màn đầu
                }
                themes.Add(th);
            }
            var pick = KidPlayController.PickQuizLevels(themes, id => passed.Contains(id) ? 2 : 0, GameConfig.QuizQuestions, new System.Random(7));
            Assert.AreEqual(GameConfig.QuizQuestions, pick.Count);
            var ids = new HashSet<string>();
            foreach (var l in pick)
            {
                Assert.IsTrue(passed.Contains(l.Id), "chỉ lấy màn đã qua: " + l.Id);
                Assert.IsTrue(ids.Add(l.Id), "không trùng");
            }
            Assert.AreEqual(0, KidPlayController.PickQuizLevels(themes, _ => 0, 5, new System.Random(1)).Count, "chưa qua màn nào → rỗng");
        }
    }
}
