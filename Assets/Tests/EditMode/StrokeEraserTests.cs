using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Drawing;

namespace VeCuChiTay.Tests
{
    /// <summary>Cục tẩy kiểu iPad (StrokeEraser) + ảnh nền mẫu (DrawingBackground.Paint).</summary>
    public class StrokeEraserTests
    {
        static List<Vector2> Line(Vector2 a, Vector2 b, int n)
        {
            var r = new List<Vector2>();
            for (int i = 0; i < n; i++) r.Add(Vector2.Lerp(a, b, i / (float)(n - 1)));
            return r;
        }

        [Test]
        public void EraseMiddle_SplitsIntoTwoPieces()
        {
            var line = Line(new Vector2(-5, 0), new Vector2(5, 0), 101);
            var pieces = StrokeEraser.Erase(line, new Vector2(0, 1), new Vector2(0, -1), 0.5f);
            Assert.IsNotNull(pieces);
            Assert.AreEqual(2, pieces.Count);
            foreach (var pc in pieces)
                foreach (var p in pc)
                    Assert.Greater(Mathf.Abs(p.x), 0.5f - 1e-4f, "còn điểm trong vùng tẩy");
            Assert.AreEqual(-5f, pieces[0][0].x, 1e-4f);
            Assert.AreEqual(5f, pieces[1][pieces[1].Count - 1].x, 1e-4f);
        }

        [Test]
        public void SparseSegment_IsCutNearCircleEdge()
        {
            // Nét đã nắn chỉ có 2 điểm: vết cắt vẫn phải sát mép đầu tẩy (không xóa cả đoạn)
            var seg = new List<Vector2> { new Vector2(-4, 0), new Vector2(4, 0) };
            var pieces = StrokeEraser.Erase(seg, Vector2.zero, Vector2.zero, 1f);
            Assert.AreEqual(2, pieces.Count);
            float leftEnd = pieces[0][pieces[0].Count - 1].x, rightStart = pieces[1][0].x;
            Assert.That(leftEnd, Is.InRange(-1.3f, -1f));
            Assert.That(rightStart, Is.InRange(1f, 1.3f));
        }

        [Test]
        public void FarAway_ReturnsNull_AndDotIsRemoved()
        {
            var line = Line(new Vector2(-5, 0), new Vector2(5, 0), 20);
            Assert.IsNull(StrokeEraser.Erase(line, new Vector2(0, 3), new Vector2(1, 3), 0.5f));
            var dot = new List<Vector2> { new Vector2(2, 2) };
            Assert.IsNull(StrokeEraser.Erase(dot, Vector2.zero, Vector2.zero, 0.5f));
            Assert.AreEqual(0, StrokeEraser.Erase(dot, new Vector2(2.2f, 2f), new Vector2(2.2f, 2f), 0.5f).Count);
        }

        [Test]
        public void FastSwipe_ErasesAlongWholePath()
        {
            // Kéo nhanh: khung trước ở trên nét, khung sau ở dưới → đoạn quét cắt ngang nét dù hai điểm không chạm nét
            var line = Line(new Vector2(-5, 0), new Vector2(5, 0), 50);
            Assert.IsTrue(StrokeEraser.Touches(line, new Vector2(0, 3), new Vector2(0.2f, -3), 0.2f));
            var all = StrokeEraser.Erase(line, new Vector2(-6, 0), new Vector2(6, 0), 0.3f);
            Assert.AreEqual(0, all.Count, "quét dọc cả nét → xóa hết");
        }

        [Test]
        public void SegmentDistance_Basics()
        {
            Assert.AreEqual(0f, StrokeEraser.SegmentSegment(new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1)), 1e-6f);
            Assert.AreEqual(2f, StrokeEraser.SegmentSegment(new Vector2(-1, 0), new Vector2(1, 0), new Vector2(-1, 2), new Vector2(1, 2)), 1e-5f);
            Assert.AreEqual(1f, StrokeEraser.PointSegment(new Vector2(3, 0), new Vector2(0, 0), new Vector2(2, 0)), 1e-6f);
        }

        [Test]
        public void BackgroundPresets_PaintDistinctImages()
        {
            const int w = 120, h = 80;
            var white = new Color32[w * h];
            DrawingBackground.Paint(DrawingBackground.None, w, h, white);
            foreach (var (id, _) in DrawingBackground.Presets)
            {
                if (id == DrawingBackground.None) continue;
                var px = new Color32[w * h];
                DrawingBackground.Paint(id, w, h, px);
                int diff = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    Assert.AreEqual(255, px[i].a, id + ": ảnh nền phải đục");
                    if (!px[i].Equals(white[i])) diff++;
                }
                Assert.Greater(diff, w * h / 50, id + ": gần như trắng tinh");
            }
        }
    }
}
