using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Tests
{
    public class CameraCoordsTests
    {
        static void Near(Vector2 expected, Vector2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f);
            Assert.AreEqual(expected.y, actual.y, 1e-4f);
        }

        [Test]
        public void TopLeftOrigin_IsFlippedToBottomLeft()
        {
            Near(new Vector2(0.2f, 0.9f), CameraCoords.ToViewport(new Vector2(0.2f, 0.1f), 0, false, 0f));
        }

        [Test]
        public void Mirror_FlipsX()
        {
            Near(new Vector2(0.8f, 0.9f), CameraCoords.ToViewport(new Vector2(0.2f, 0.1f), 0, true, 0f));
        }

        [Test]
        public void Rotation180_FlipsBoth()
        {
            Near(new Vector2(0.8f, 0.1f), CameraCoords.ToViewport(new Vector2(0.2f, 0.1f), 180, false, 0f));
        }

        [Test]
        public void Rotations_AreInverseOfEachOther()
        {
            var p = new Vector2(0.3f, 0.7f);
            var a = CameraCoords.ToViewport(p, 90, false, 0f);
            var b = CameraCoords.ToViewport(p, 270, false, 0f);
            Near(new Vector2(1f - a.x, 1f - a.y), b);
        }

        [Test]
        public void Margin_MapsActiveArea()
        {
            Near(new Vector2(0f, 1f), CameraCoords.ToViewport(new Vector2(0.1f, 0.1f), 0, false, 0.1f));
            Near(new Vector2(0.5f, 0.5f), CameraCoords.ToViewport(new Vector2(0.5f, 0.5f), 0, false, 0.1f));
        }
    }
}
