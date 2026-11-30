using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Tests
{
    /// <summary>Gán bàn tay vào khe ổn định (vẽ hai tay): theo mã, theo vị trí gần nhất, tay mới vào khe trống.</summary>
    public class HandSlotAssignerTests
    {
        readonly bool[] _vis = new bool[2], _fresh = new bool[2];
        readonly Vector2[] _pos = new Vector2[2];
        readonly int[] _id = { -1, -1 }, _slot = new int[4];

        // NUnit (Unity) dùng CHUNG một instance cho mọi test của lớp → đặt lại trạng thái trước mỗi test
        [SetUp]
        public void ResetState()
        {
            for (int s = 0; s < 2; s++) Prev(s, false, 0.5f, 0.5f);
            System.Array.Clear(_fresh, 0, 2);
            System.Array.Clear(_slot, 0, _slot.Length);
        }

        void Prev(int s, bool visible, float x, float y, int id = -1)
        {
            _vis[s] = visible;
            _pos[s] = new Vector2(x, y);
            _id[s] = id;
        }

        static HandSample H(int id, float x, float y) => new HandSample(id, new Vector2(x, y), GestureType.Draw);

        void Assign(params HandSample[] hands) =>
            HandSlotAssigner.Assign(_vis, _pos, _id, new List<HandSample>(hands), _slot, _fresh);

        [Test]
        public void NewHands_FillSlotsInOrder_AndAreFresh()
        {
            Assign(H(-1, 0.3f, 0.5f), H(-1, 0.7f, 0.5f));
            Assert.AreEqual(0, _slot[0]);
            Assert.AreEqual(1, _slot[1]);
            Assert.IsTrue(_fresh[0] && _fresh[1]);
        }

        [Test]
        public void SwappedOrder_WithoutIds_FollowsNearestPosition()
        {
            Prev(0, true, 0.3f, 0.5f);
            Prev(1, true, 0.7f, 0.5f);
            Assign(H(-1, 0.71f, 0.52f), H(-1, 0.29f, 0.48f));
            Assert.AreEqual(1, _slot[0]);
            Assert.AreEqual(0, _slot[1]);
            Assert.IsFalse(_fresh[0] || _fresh[1]);
        }

        [Test]
        public void MatchingId_WinsOverDistance()
        {
            // Hai tay bắt chéo: theo vị trí thì đổi khe, nhưng mã của tracker giữ đúng tay
            Prev(0, true, 0.45f, 0.5f, id: 7);
            Prev(1, true, 0.55f, 0.5f, id: 9);
            Assign(H(7, 0.56f, 0.5f), H(9, 0.44f, 0.5f));
            Assert.AreEqual(0, _slot[0]);
            Assert.AreEqual(1, _slot[1]);
        }

        [Test]
        public void SecondHandAppears_GoesToFreeSlot_FirstHandKeepsSlot()
        {
            Prev(0, false, 0.5f, 0.5f);
            Prev(1, true, 0.6f, 0.4f);   // tay chính đang ở khe 1
            Assign(H(-1, 0.2f, 0.5f), H(-1, 0.61f, 0.41f));
            Assert.AreEqual(0, _slot[0]);
            Assert.AreEqual(1, _slot[1]);
            Assert.IsTrue(_fresh[0]);
            Assert.IsFalse(_fresh[1]);
        }

        [Test]
        public void BigJump_IsNotContinuedAsSameHand()
        {
            Prev(0, true, 0.1f, 0.5f);
            Prev(1, false, 0.5f, 0.5f);
            // Tay cũ biến mất, một tay khác xuất hiện ở xa cùng khung → khe trống, khe 0 không nối nét sang
            Assign(H(-1, 0.9f, 0.5f));
            Assert.AreEqual(1, _slot[0]);
            Assert.IsTrue(_fresh[1]);
        }

        [Test]
        public void ChangedId_AtSamePlace_ContinuesStroke()
        {
            Prev(0, true, 0.4f, 0.5f, id: 3);
            Assign(H(4, 0.41f, 0.5f));
            Assert.AreEqual(0, _slot[0]);
            Assert.IsFalse(_fresh[0], "Tracker bắt lại tay ở cùng chỗ (đổi mã) → vẫn nối nét, không đứt");
        }
    }
}
