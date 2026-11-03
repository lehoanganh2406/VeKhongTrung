using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Tests
{
    public class PlacementTests
    {
        [Test]
        public void ApplyAndInverse_RoundTrip()
        {
            var p = new Placement(new Vector2(1, 2), 1.5f, new Vector2(-3, 0.5f));
            var w = p.Apply(new Vector2(4, -1));
            Assert.AreEqual(new Vector2(-3 + 3 * 1.5f, 0.5f - 3 * 1.5f), w);
            var back = p.Inverse(w);
            Assert.AreEqual(4f, back.x, 1e-5f);
            Assert.AreEqual(-1f, back.y, 1e-5f);
        }

        [Test]
        public void DesignCenterMapsToWorldCenter()
        {
            var p = new Placement(new Vector2(5, 5), 0.3f, new Vector2(2, -1));
            Assert.AreEqual(new Vector2(2, -1), p.Apply(new Vector2(5, 5)));
        }
    }
}
