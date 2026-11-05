using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.AI;

namespace VeCuChiTay.Tests
{
    public class AiUtilsTests
    {
        [Test]
        public void StrokeSpace_RoundTrip_AndYDown()
        {
            var area = new Rect(-8, -4, 16, 8);
            var net = StrokeSpace.ToNet(new Vector2(-8, 4), area);      // góc trên-trái
            Assert.AreEqual(0f, net.x, 1e-4f);
            Assert.AreEqual(0f, net.y, 1e-4f);
            var bottomRight = StrokeSpace.ToNet(new Vector2(8, -4), area);
            Assert.AreEqual(1000f, bottomRight.x, 1e-3f);
            Assert.AreEqual(500f, bottomRight.y, 1e-3f, "co đều theo cạnh lớn nhất → không méo");
            var back = StrokeSpace.FromNet(StrokeSpace.ToNet(new Vector2(1.5f, -2f), area), area);
            Assert.AreEqual(1.5f, back.x, 1e-4f);
            Assert.AreEqual(-2f, back.y, 1e-4f);
        }

        [Test]
        public void NetStrokes_RasterizeSameAsWorld()
        {
            var area = new Rect(-8, -4, 16, 8);
            var world = new List<List<Vector2>> { new List<Vector2> { new Vector2(-2, -1), new Vector2(3, 2), new Vector2(0, 3) } };
            var a = DrawingRasterizer.Rasterize(DrawingRasterizer.FromWorld(world));
            var b = DrawingRasterizer.Rasterize(StrokeSpace.NetToImage(StrokeSpace.ToNet(world, area)));
            for (int i = 0; i < a.Length; i++) Assert.AreEqual(a[i], b[i], 1e-4f);
        }

        [Test]
        public void TopK_SortsDescending()
        {
            var r = DrawingClassifier.TopK(new[] { 0.1f, 0.5f, 0.05f, 0.35f }, 3);
            Assert.AreEqual(3, r.Length);
            Assert.AreEqual(1, r[0].Index);
            Assert.AreEqual(3, r[1].Index);
            Assert.AreEqual(0, r[2].Index);
        }
    }
}
