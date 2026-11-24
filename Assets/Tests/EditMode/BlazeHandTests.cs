using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Nhận diện bàn tay BlazeHand: toán C# (BlazeHandMath) so với pipeline tham chiếu Python (Tools/hand_reference.py,
    /// onnxruntime) qua file golden Assets/Tests/EditMode/Data/hand_golden.txt (ảnh mẫu hand_sample.jpg).
    /// Test chạy CẢ HAI mạng nơ-ron cần Unity (Inference Engine) → Category("UnityOnly").
    /// </summary>
    public class BlazeHandTests
    {
        const string DataDir = "Assets/Tests/EditMode/Data";

        class Golden
        {
            public int W, H, Index;
            public float Score, Presence;
            public float[] Box;
            public HandRoi Roi, Track;
            public readonly Vector2[] Lm = new Vector2[21];
            /// <summary>Khung 2 (bám theo vùng lấy từ 21 điểm khung 1) theo onnxruntime.</summary>
            public readonly Vector2[] Lm2 = new Vector2[21];
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        static Golden LoadGolden()
        {
            var g = new Golden();
            foreach (var line in File.ReadAllLines(Path.Combine(DataDir, "hand_golden.txt")))
            {
                if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                var p = line.Split(' ');
                switch (p[0])
                {
                    case "size": g.W = int.Parse(p[1]); g.H = int.Parse(p[2]); break;
                    case "detector": g.Index = int.Parse(p[1]); g.Score = F(p[2]); break;
                    case "box": g.Box = new float[18]; for (int i = 0; i < 18; i++) g.Box[i] = F(p[i + 1]); break;
                    case "roi": g.Roi = new HandRoi { Center = new Vector2(F(p[1]), F(p[2])), Size = F(p[3]), Rotation = F(p[4]) }; break;
                    case "presence": g.Presence = F(p[1]); break;
                    case "lm": g.Lm[int.Parse(p[1])] = new Vector2(F(p[2]), F(p[3])); break;
                    case "lm2": g.Lm2[int.Parse(p[1])] = new Vector2(F(p[2]), F(p[3])); break;
                    case "track": g.Track = new HandRoi { Center = new Vector2(F(p[1]), F(p[2])), Size = F(p[3]), Rotation = F(p[4]) }; break;
                }
            }
            return g;
        }

        static float[,] Anchors() => BlazeHandMath.LoadAnchors(File.ReadAllText("Assets/Resources/AI/Hand/hand_anchors.csv"));

        static void AssertRoi(HandRoi expected, HandRoi actual, float tol, string what)
        {
            Assert.AreEqual(expected.Center.x, actual.Center.x, tol, what + " tâm x");
            Assert.AreEqual(expected.Center.y, actual.Center.y, tol, what + " tâm y");
            Assert.AreEqual(expected.Size, actual.Size, tol, what + " cạnh");
            Assert.AreEqual(Mathf.DeltaAngle(expected.Rotation * Mathf.Rad2Deg, actual.Rotation * Mathf.Rad2Deg), 0f, 0.05f, what + " góc");
        }

        [Test]
        public void Affine_ComposeAndInverse()
        {
            var m = Affine2.Translate(new Vector2(3, -2)) * Affine2.Scale(2, -1.5f) * Affine2.Rotate(0.7f);
            var p = new Vector2(1.3f, -4.2f);
            var back = m.Inverse().Apply(m.Apply(p));
            Assert.AreEqual(p.x, back.x, 1e-4f);
            Assert.AreEqual(p.y, back.y, 1e-4f);
            // Thứ tự ghép: (T * S)(x) = T(S(x))
            var ts = (Affine2.Translate(new Vector2(10, 0)) * Affine2.Scale(2, 2)).Apply(new Vector2(1, 1));
            Assert.AreEqual(new Vector2(12, 2), ts);
        }

        [Test]
        public void Letterbox_MapsSquareTensorOntoPaddedImage()
        {
            // Ảnh dọc 640x960: hình vuông 960 → viền 160 px mỗi bên; tensor hàng 0 ở TRÊN (y texture lớn)
            var m = BlazeHandMath.LetterboxMatrix(640, 960);
            Assert.AreEqual(new Vector2(-160, 960), m.Apply(Vector2.zero));
            Assert.AreEqual(new Vector2(800, 0), m.Apply(new Vector2(192, 192)));
        }

        [Test]
        public void DecodePalm_MatchesPythonReference()
        {
            var g = LoadGolden();
            var boxes = new float[BlazeHandMath.NumAnchors * BlazeHandMath.BoxStride];
            System.Array.Copy(g.Box, 0, boxes, g.Index * BlazeHandMath.BoxStride, 18);
            AssertRoi(g.Roi, BlazeHandMath.DecodePalm(Anchors(), g.Index, boxes), 1e-3f, "vùng từ detector");
        }

        [Test]
        public void TrackingRoi_FromLandmarks_MatchesPythonReference()
        {
            var g = LoadGolden();
            var toTensor = BlazeHandMath.LetterboxMatrix(g.W, g.H).Inverse();
            var lt = new List<Vector2>();
            foreach (var p in g.Lm) lt.Add(toTensor.Apply(p));
            AssertRoi(g.Track, BlazeHandMath.RoiFromLandmarks(lt), 2e-3f, "vùng bám theo");
        }

        [Test]
        public void TrackingRoi_UprightHand_RotationPi_AndCoversHand()
        {
            // Bàn tay thẳng đứng trong không gian tensor (y XUỐNG): cổ tay ở dưới (y lớn), ngón ở trên.
            // Công thức BlazeHand rotation = π/2 − atan2(dy, dx) với dy < 0 → π; RoiMatrix lật trục y (Scale(s, −s)) nên
            // ảnh cắt ra vẫn thẳng đứng (đã kiểm chứng trên ảnh thật bằng Tools/hand_reference.py).
            var lm = new List<Vector2>();
            for (int i = 0; i < 21; i++) lm.Add(new Vector2(100 + (i % 5) * 4, 120 - i * 2));
            lm[0] = new Vector2(108, 130);
            lm[9] = new Vector2(108, 100);
            var roi = BlazeHandMath.RoiFromLandmarks(lm, 1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(180f, roi.Rotation * Mathf.Rad2Deg), 0.01f);
            Assert.GreaterOrEqual(roi.Size, 130 - 80 - 1e-3f);
        }

        [Test]
        public void Sample_InsideUsesPixelColour_OutsideIsBlack()
        {
            var px = new Color32[4 * 2];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 128, 0, 255);
            var dst = new float[3 * 3 * 3];
            // x = 2·cột (0, 2, 4), y = 0.5·hàng: mọi điểm nằm trong ảnh 4x2 (mép phải x = 4 vẫn tính là trong)
            BlazeHandMath.Sample(px, 4, 2, Affine2.Scale(2f, 0.5f), 3, dst);
            Assert.AreEqual(1f, dst[0], 1e-5f);
            Assert.AreEqual(128f / 255f, dst[1], 1e-5f);
            Assert.AreEqual(0f, dst[2], 1e-5f);
            Assert.AreEqual(1f, dst[(0 * 3 + 2) * 3], 1e-5f, "mép phải");
            var dst2 = new float[3];
            BlazeHandMath.Sample(px, 4, 2, Affine2.Translate(new Vector2(5, 0)), 1, dst2);
            Assert.AreEqual(0f, dst2[0], 0f, "ngoài ảnh phải là đen");
        }

        [Test]
        public void Normalize_FlipsToTopLeft_AndHandlesVerticalMirror()
        {
            Assert.AreEqual(new Vector2(0.25f, 0.75f), BlazeHandMath.ToNormalizedTopLeft(new Vector2(160, 240), 640, 960, false));
            Assert.AreEqual(new Vector2(0.25f, 0.25f), BlazeHandMath.ToNormalizedTopLeft(new Vector2(160, 240), 640, 960, true));
        }

        [Test]
        public void SelectPalms_PicksDistinctHands_SkipsDuplicatesAndTracked()
        {
            var anchors = Anchors();
            var boxes = new float[BlazeHandMath.NumAnchors * BlazeHandMath.BoxStride];
            var logits = new float[BlazeHandMath.NumAnchors];
            for (int i = 0; i < logits.Length; i++) logits[i] = -10f;
            var g = LoadGolden();
            // Tay A ở anchor của golden và anchor kề bên (cùng tay, điểm thấp hơn), tay B ở anchor xa
            int a = g.Index, a2 = g.Index + 1, b = g.Index > 1000 ? 100 : 1500;
            foreach (int i in new[] { a, a2, b })
            {
                System.Array.Copy(g.Box, 0, boxes, i * BlazeHandMath.BoxStride, 18);
                // giữ điểm tâm hộp cùng một chỗ trên ảnh: bù độ lệch anchor
                var shift = BlazeHandMath.DetectorSize * new Vector2(anchors[a, 0] - anchors[i, 0], anchors[a, 1] - anchors[i, 1]);
                if (i == b) shift = Vector2.zero;
                for (int k = 0; k < 18; k += 2)
                {
                    if (k == 2) continue;   // w, h không phải tọa độ
                    boxes[i * 18 + k] += shift.x;
                    boxes[i * 18 + k + 1] += shift.y;
                }
            }
            logits[a] = 3f;
            logits[a2] = 2f;
            logits[b] = 1f;

            var two = BlazeHandMath.SelectPalms(anchors, boxes, logits, 0.5f, 2);
            Assert.AreEqual(2, two.Count, "anchor kề bên cùng tay phải bị bỏ");
            AssertRoi(g.Roi, two[0], 1e-3f, "tay điểm cao nhất");
            Assert.IsFalse(BlazeHandMath.SameHand(two[0], two[1]));

            Assert.AreEqual(1, BlazeHandMath.SelectPalms(anchors, boxes, logits, 0.5f, 1).Count);
            // Tay A đang bám theo → detector chỉ thêm tay B
            var extra = BlazeHandMath.SelectPalms(anchors, boxes, logits, 0.5f, 1, new List<HandRoi> { g.Roi });
            Assert.AreEqual(1, extra.Count);
            Assert.IsFalse(BlazeHandMath.SameHand(extra[0], g.Roi));
            // Dưới ngưỡng → không có
            Assert.AreEqual(0, BlazeHandMath.SelectPalms(anchors, boxes, logits, 0.99f, 2).Count);
        }

        [Test]
        public void SameHand_NearCentersOnly()
        {
            var r = new HandRoi { Center = new Vector2(50, 50), Size = 60 };
            Assert.IsTrue(BlazeHandMath.SameHand(r, new HandRoi { Center = new Vector2(60, 55), Size = 64 }));
            Assert.IsFalse(BlazeHandMath.SameHand(r, new HandRoi { Center = new Vector2(110, 50), Size = 64 }));
        }

        /// <summary>Hai bàn tay trên ảnh mẫu: tracker (MaxHands = 2) khớp run_multi của onnxruntime, mã tay giữ nguyên khi bám theo.</summary>
        [Test, Category("UnityOnly")]
        public void Tracker_TwoHands_MatchesOnnxRuntime()
        {
            Assume.That(BlazeHandTracker.ModelsAvailable, "Thiếu mô hình Resources/AI/Hand");
            var expected = new List<Vector2[]>();
            foreach (var line in File.ReadAllLines(Path.Combine(DataDir, "hand_golden_multi.txt")))
            {
                var p = line.Split(' ');
                if (p[0] == "hand") expected.Add(new Vector2[21]);
                else if (p[0] == "hlm") expected[int.Parse(p[1])][int.Parse(p[2])] = new Vector2(F(p[3]), F(p[4]));
            }
            Assert.AreEqual(2, expected.Count, "golden phải có 2 tay");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(Path.Combine(DataDir, "hand_sample.jpg"))));
            var px = tex.GetPixels32();
            var lm = new[] { new Vector2[21], new Vector2[21] };
            var ids = new int[2];
            using (var tracker = new BlazeHandTracker(preferGpu: false) { MaxHands = 2 })
            {
                Assert.AreEqual(2, tracker.ProcessBlocking(px, tex.width, tex.height, lm, ids), "khung 1 phải thấy 2 tay");
                for (int k = 0; k < 2; k++)
                {
                    float worst = 0f;
                    for (int i = 0; i < 21; i++) worst = Mathf.Max(worst, Vector2.Distance(expected[k][i], lm[k][i]));
                    Assert.Less(worst, 4f, $"tay {k}: lệch tối đa {worst:0.0} px");
                }
                int id0 = ids[0], id1 = ids[1];
                Assert.AreNotEqual(id0, id1);
                Assert.AreEqual(2, tracker.ProcessBlocking(px, tex.width, tex.height, lm, ids), "khung 2 vẫn thấy 2 tay");
                Assert.IsFalse(tracker.UsedDetector, "đủ 2 tay → không chạy detector");
                Assert.AreEqual(id0, ids[0], "mã tay giữ nguyên khi bám theo");
                Assert.AreEqual(id1, ids[1]);
            }
            Object.DestroyImmediate(tex);
        }

        /// <summary>Chạy hai mạng thật (Inference Engine, CPU) trên ảnh mẫu: phải khớp onnxruntime; khung 2 (bám theo) vẫn thấy tay.</summary>
        [Test, Category("UnityOnly")]
        public void Tracker_OnSampleImage_MatchesOnnxRuntime()
        {
            Assume.That(BlazeHandTracker.ModelsAvailable, "Thiếu mô hình Resources/AI/Hand");
            var g = LoadGolden();
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(Path.Combine(DataDir, "hand_sample.jpg"))));
            Assert.AreEqual(g.W, tex.width);
            var px = tex.GetPixels32();
            var lm = new Vector2[21];
            using (var tracker = new BlazeHandTracker(preferGpu: false))
            {
                Assert.IsTrue(tracker.ProcessBlocking(px, tex.width, tex.height, lm), "khung 1 phải thấy tay");
                Assert.IsTrue(tracker.UsedDetector);
                Assert.AreEqual(g.Presence, tracker.LastPresence, 0.02f);
                float worst = 0f;
                for (int i = 0; i < 21; i++) worst = Mathf.Max(worst, Vector2.Distance(g.Lm[i], lm[i]));
                Assert.Less(worst, 4f, $"lệch tối đa {worst:0.0} px so với onnxruntime");

                Assert.IsTrue(tracker.ProcessBlocking(px, tex.width, tex.height, lm), "khung 2 (bám theo) phải thấy tay");
                Assert.IsFalse(tracker.UsedDetector, "khung 2 phải bám theo, không chạy lại detector");
                float worst2 = 0f;
                for (int i = 0; i < 21; i++) worst2 = Mathf.Max(worst2, Vector2.Distance(g.Lm2[i], lm[i]));
                Assert.Less(worst2, 4f, $"bám theo lệch tối đa {worst2:0.0} px so với khung 2 của onnxruntime");
            }
            Object.DestroyImmediate(tex);
        }
    }
}
