using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    public class StrokeMathTests
    {
        [Test]
        public void PathLength_OfSquare()
        {
            var sq = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0) };
            Assert.AreEqual(4f, StrokeMath.PathLength(sq), 1e-5f);
        }

        [Test]
        public void Resample_GivesEquallySpacedPoints()
        {
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(0.1f, 0), new Vector2(10, 0) };
            var r = StrokeMath.Resample(pts, 11);
            Assert.AreEqual(11, r.Count);
            for (int i = 0; i < 11; i++) Assert.AreEqual(i, r[i].x, 1e-3f);
        }

        [Test]
        public void Resample_DegenerateInput()
        {
            var r = StrokeMath.Resample(new List<Vector2> { Vector2.one, Vector2.one }, 5);
            Assert.AreEqual(5, r.Count);
        }

        [Test]
        public void RDP_RemovesCollinearPoints()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 10; i++) pts.Add(new Vector2(i, 0));
            for (int i = 1; i <= 10; i++) pts.Add(new Vector2(10, i));
            var r = StrokeMath.RamerDouglasPeucker(pts, 0.1f);
            Assert.AreEqual(3, r.Count);
            Assert.AreEqual(new Vector2(10, 0), r[1]);
        }

        [Test]
        public void SimplifyClosed_NoisySquareHasFourCorners([Values(1, 2, 3, 4, 5)] int seed)
        {
            var pts = NoisyShapes.Rect(3f, 3f, 0f, 0.05f, seed);
            var v = StrokeMath.SimplifyClosed(pts, 0.08f * StrokeMath.Diagonal(StrokeMath.BoundingBox(pts)), 155f, 0.4f);
            Assert.AreEqual(4, v.Count);
        }

        [Test]
        public void AngleAt_RightAngle()
        {
            Assert.AreEqual(90f, StrokeMath.AngleAt(new Vector2(1, 0), Vector2.zero, new Vector2(0, 1)), 1e-3f);
            Assert.AreEqual(180f, StrokeMath.AngleAt(new Vector2(-1, 0), Vector2.zero, new Vector2(1, 0)), 1e-3f);
        }

        [Test]
        public void SignedArea_CounterClockwiseIsPositive()
        {
            var ccw = new List<Vector2> { new Vector2(0, 0), new Vector2(2, 0), new Vector2(2, 2), new Vector2(0, 2) };
            Assert.AreEqual(4f, StrokeMath.SignedArea(ccw), 1e-5f);
            ccw.Reverse();
            Assert.AreEqual(-4f, StrokeMath.SignedArea(ccw), 1e-5f);
        }

        [Test]
        public void DistanceToPolyline()
        {
            var line = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0) };
            Assert.AreEqual(3f, StrokeMath.DistanceToPolyline(new Vector2(5, 3), line, false), 1e-5f);
            Assert.AreEqual(5f, StrokeMath.DistanceToPolyline(new Vector2(-3, 4), line, false), 1e-5f);
        }
    }

    public class HoldDetectorTests
    {
        [Test]
        public void FiresAfterDuration_AndReportsStartIndex()
        {
            var h = new HoldDetector(0.25f, 1f);
            // đang di chuyển
            for (int i = 0; i < 10; i++) Assert.IsFalse(h.Update(new Vector2(i * 0.5f, 0), i + 1, 0.1f));
            // đứng yên (rung nhẹ) tại x = 4.5 từ điểm thứ 10
            bool fired = false;
            for (int i = 0; i < 12; i++)
                fired |= h.Update(new Vector2(4.5f + (i % 2) * 0.1f, 0.05f), 10 + i, 0.1f);
            Assert.IsTrue(fired);
            Assert.AreEqual(9, h.HoldStartIndex);
        }

        [Test]
        public void MovingResetsTimer()
        {
            var h = new HoldDetector(0.25f, 1f);
            for (int i = 0; i < 30; i++) Assert.IsFalse(h.Update(new Vector2(i * 0.3f, 0), i + 1, 0.1f));
        }
    }
}
