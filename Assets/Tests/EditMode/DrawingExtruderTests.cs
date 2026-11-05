using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.ThreeD;

namespace VeCuChiTay.Tests
{
    public class DrawingExtruderTests
    {
        [Test]
        public void Tube_IsNormalizedAndCentered()
        {
            var strokes = new List<List<Vector2>> { new List<Vector2> { new Vector2(100, 500), new Vector2(900, 500) } };
            var d = DrawingExtruder.Build(strokes, true, height: 2f, radius: 0.05f);
            Vector3 min = Vector3.one * 1e9f, max = -min;
            foreach (var v in d.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
            Assert.AreEqual(2f, max.x - min.x, 0.01f, "bề ngang = height (nắp phẳng tại hai đầu)");
            Assert.AreEqual(0f, (max.x + min.x) / 2f, 1e-3f, "căn giữa");
        }

        [Test]
        public void AllTrianglesFaceOutward()
        {
            var strokes = new List<List<Vector2>> { new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0.3f), new Vector2(2, 0) } };
            var d = DrawingExtruder.Build(strokes, false, 1f, 0.05f, 8, 0.05f);
            int bad = 0;
            for (int i = 0; i < d.Triangles.Count; i += 3)
            {
                Vector3 a = d.Vertices[d.Triangles[i]], b = d.Vertices[d.Triangles[i + 1]], c = d.Vertices[d.Triangles[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 avgNormal = d.Normals[d.Triangles[i]] + d.Normals[d.Triangles[i + 1]] + d.Normals[d.Triangles[i + 2]];
                if (Vector3.Dot(n, avgNormal) < 0) bad++;
            }
            Assert.AreEqual(0, bad, "tam giác quay vào trong sẽ bị cull");
        }

        [Test]
        public void Counts_MatchRingsAndCaps()
        {
            var strokes = new List<List<Vector2>> { new List<Vector2> { Vector2.zero, Vector2.right }, new List<Vector2> { Vector2.up } };
            var d = DrawingExtruder.Build(strokes, false, 1f, 0.05f, 6, 0.5f);
            Assert.AreEqual(d.Vertices.Count, d.Normals.Count);
            Assert.AreEqual(d.Vertices.Count, d.Colors.Count);
            Assert.AreEqual(0, d.Triangles.Count % 3);
            foreach (var t in d.Triangles) Assert.Less(t, d.Vertices.Count);
        }
    }
}
