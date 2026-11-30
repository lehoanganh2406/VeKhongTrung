using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Tests
{
    /// <summary>Cùng bộ dữ liệu với PythonTracker/test_gesture_logic.py để bảo đảm C# và Python cho kết quả như nhau.</summary>
    public class GestureClassifierTests
    {
        /// <summary>21 landmark giả, bàn tay dựng đứng (y ảnh tăng xuống dưới) — giống make_hand() bản Python.</summary>
        static List<Vector2> MakeHand(bool thumb, bool index, bool middle, bool ring, bool pinky)
        {
            var lm = new Vector2[21];
            for (int i = 0; i < 21; i++) lm[i] = new Vector2(0.5f, 0.9f);
            lm[0] = new Vector2(0.5f, 0.9f);
            lm[1] = new Vector2(0.45f, 0.85f);
            lm[2] = new Vector2(0.40f, 0.80f);
            if (thumb) { lm[3] = new Vector2(0.33f, 0.75f); lm[4] = new Vector2(0.26f, 0.70f); }
            else { lm[3] = new Vector2(0.45f, 0.76f); lm[4] = new Vector2(0.55f, 0.74f); }
            var bases = new Dictionary<int, float> { { 5, 0.45f }, { 9, 0.50f }, { 13, 0.55f }, { 17, 0.60f } };
            var ext = new[] { (5, index), (9, middle), (13, ring), (17, pinky) };
            foreach (var (start, e) in ext)
            {
                float x = bases[start];
                lm[start] = new Vector2(x, 0.70f);
                lm[start + 1] = new Vector2(x, 0.60f);
                if (e) { lm[start + 2] = new Vector2(x, 0.52f); lm[start + 3] = new Vector2(x, 0.45f); }
                else { lm[start + 2] = new Vector2(x, 0.66f); lm[start + 3] = new Vector2(x, 0.74f); }
            }
            return new List<Vector2>(lm);
        }

        /// <summary>Chụm: ngón trỏ cong ra trước, đầu ngón cái chạm đầu ngón trỏ (giống make_pinch() bản Python).</summary>
        static List<Vector2> MakePinch(bool others = false)
        {
            var lm = MakeHand(false, false, others, others, others);
            lm[6] = new Vector2(0.44f, 0.60f); lm[7] = new Vector2(0.42f, 0.54f); lm[8] = new Vector2(0.41f, 0.56f);
            lm[3] = new Vector2(0.38f, 0.68f); lm[4] = new Vector2(0.40f, 0.58f);
            return lm;
        }

        [Test]
        public void Pinch_WithClosedHand_StillDraws()
        {
            var lm = MakePinch();
            lm[6] = new Vector2(0.45f, 0.63f); lm[7] = new Vector2(0.44f, 0.61f); lm[8] = new Vector2(0.43f, 0.63f);
            lm[3] = new Vector2(0.40f, 0.70f); lm[4] = new Vector2(0.42f, 0.62f);
            Assert.AreEqual(GestureType.Draw, GestureClassifier.Classify(lm));
            Assert.AreEqual(GestureType.Fist, GestureClassifier.Classify(MakeHand(false, false, false, false, false)));
        }

        [Test]
        public void Pinch_IsDraw_WithHysteresis()
        {
            Assert.AreEqual(GestureType.Draw, GestureClassifier.Classify(MakePinch()));
            Assert.AreEqual(GestureType.Draw, GestureClassifier.Classify(MakePinch(true)));
            var lm = MakePinch();
            lm[4] = new Vector2(0.33f, 0.56f);   // hé ngón cái 0.4 cỡ tay
            Assert.AreNotEqual(GestureType.Draw, GestureClassifier.Classify(lm));
            Assert.AreEqual(GestureType.Draw, GestureClassifier.Classify(lm, GestureType.Draw));
        }

        [Test]
        public void Classify_MatchesPython()
        {
            // Chỉ giơ ngón trỏ (cử chỉ vẽ cũ) giờ là di chuyển
            Assert.AreEqual(GestureType.Hover, GestureClassifier.Classify(MakeHand(false, true, false, false, false)));
            Assert.AreEqual(GestureType.Hover, GestureClassifier.Classify(MakeHand(true, true, false, false, false)));
            Assert.AreEqual(GestureType.Hover, GestureClassifier.Classify(MakeHand(false, true, true, false, false)));
            Assert.AreEqual(GestureType.Palm, GestureClassifier.Classify(MakeHand(true, true, true, true, true)));
            Assert.AreEqual(GestureType.Fist, GestureClassifier.Classify(MakeHand(false, false, false, false, false)));
            Assert.AreEqual(GestureType.None, GestureClassifier.Classify(MakeHand(false, true, false, false, true)));
            Assert.AreEqual(GestureType.None, GestureClassifier.Classify(null));
        }

        [Test]
        public void Classify_IsRotationInvariant()
        {
            var lm = MakePinch();
            float a = 70f * Mathf.Deg2Rad;
            Vector2 c = lm[0];
            for (int i = 0; i < lm.Count; i++)
            {
                Vector2 d = lm[i] - c;
                lm[i] = c + new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
            }
            Assert.AreEqual(GestureType.Draw, GestureClassifier.Classify(lm));
        }

        [Test]
        public void Stabilizer_RequiresFourFrames()
        {
            var s = new GestureStabilizer(4);
            var outs = new List<GestureType>();
            for (int i = 0; i < 4; i++) outs.Add(s.Update(GestureType.Draw));
            CollectionAssert.AreEqual(new[] { GestureType.None, GestureType.None, GestureType.None, GestureType.Draw }, outs);
        }

        [Test]
        public void Stabilizer_DrawEntersFast_ExitsSlow()
        {
            var s = new GestureStabilizer(4, 2, 6);
            Assert.AreEqual(GestureType.None, s.Update(GestureType.Draw));
            Assert.AreEqual(GestureType.Draw, s.Update(GestureType.Draw));
            for (int i = 0; i < 5; i++) Assert.AreEqual(GestureType.Draw, s.Update(GestureType.Hover), "khung " + i);
            Assert.AreEqual(GestureType.Hover, s.Update(GestureType.Hover));
        }

        [Test]
        public void Stabilizer_IgnoresFlicker()
        {
            var s = new GestureStabilizer(4, GestureType.Draw);
            foreach (var g in new[] { GestureType.Hover, GestureType.Draw, GestureType.Hover, GestureType.Hover, GestureType.Draw, GestureType.Draw })
                Assert.AreEqual(GestureType.Draw, s.Update(g));
        }

        [Test]
        public void RemapActiveArea()
        {
            Assert.AreEqual(0f, GestureClassifier.RemapActiveArea(0.1f, 0.1f), 1e-5f);
            Assert.AreEqual(0.5f, GestureClassifier.RemapActiveArea(0.5f, 0.1f), 1e-5f);
            Assert.AreEqual(1f, GestureClassifier.RemapActiveArea(0.95f, 0.1f), 1e-5f);
        }
    }
}
