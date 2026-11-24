using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode: vẽ HAI TAY ở chế độ Tự do bằng một nguồn camera giả (IMultiHandSource) — hai tay vẽ cùng lúc ra hai nét;
    /// nguồn đổi thứ tự tay giữa các khung thì mỗi nét vẫn chỉ đi theo đúng một tay; tắt hai tay thì chỉ tay chính vẽ.
    /// </summary>
    public class TwoHandDrawingTests
    {
        sealed class FakeHands : IMultiHandSource
        {
            public readonly List<HandSample> List = new List<HandSample>();
            public string Name => "Camera giả (test)";
            public bool IsAvailable => true;
            public bool HasData => true;
            public bool Detected => List.Count > 0;
            public Vector2 ViewportPos => List.Count > 0 ? List[0].ViewportPos : new Vector2(0.5f, 0.5f);
            public GestureType Gesture => List.Count > 0 ? List[0].Gesture : GestureType.None;
            public bool NeedsSmoothing => false;
            public bool SupportsDwell => false;
            public float Fps => 30f;
            public float LatencyMs => 0f;
            public IReadOnlyList<HandSample> Hands => List;
            public int RequestedHands { get; set; } = 1;
            public void Tick(Camera cam) { }
            public void Shutdown() { }
        }

        FakeHands _fake;
        HandInput _input;
        FreeDrawMode _free;
        DrawingManager _drawing;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();
            _input = HandInput.Instance;
            Assert.IsNotNull(_input, "Thiếu HandInput");
            var st = GameSettings.Current;
            st.inputMode = InputMode.Auto;
            st.twoHands = true;
            st.autoRecognize = false;   // không nắn hình giữa chừng
            st.aiGuess = false;
            _free = Object.FindAnyObjectByType<FreeDrawMode>();
            _drawing = _free.Drawing;
            GameScene.Instance.Flow.StartFreeDraw();
            _fake = new FakeHands();
            _input.AddSource(_fake);
            yield return null;
            Assert.IsTrue(_free.Active, "Chưa vào chế độ Tự do");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_input != null) _input.RemoveSource(_fake);
            HandInput.WantTwoHands = false;
            GameSettings.Current.autoRecognize = true;
            GameSettings.Current.aiGuess = true;
            GameScene.Instance?.Flow.ShowMainMenu();
            yield return null;
        }

        /// <summary>Đặt tay (viewport) cho khung kế tiếp rồi chờ một khung.</summary>
        IEnumerator Frame(params (int id, float x, float y, GestureType g)[] hands)
        {
            _fake.List.Clear();
            foreach (var h in hands) _fake.List.Add(new HandSample(h.id, new Vector2(h.x, h.y), h.g));
            yield return null;
        }

        float MidX => _input.ViewportToWorld(new Vector2(0.5f, 0.5f)).x;

        void AssertEachStrokeOnOneSide()
        {
            foreach (var s in _drawing.Strokes)
            {
                bool left = s.Points[0].x < MidX;
                foreach (var p in s.Points)
                    Assert.AreEqual(left, p.x < MidX, $"{s.Points.Count} điểm: nét bị nối sang tay kia");
            }
        }

        [UnityTest]
        public IEnumerator TwoHands_DrawTwoStrokesAtOnce_AndKeepEachHandsStroke()
        {
            const GestureType H = GestureType.Hover, D = GestureType.Draw;
            // Thả cử chỉ trước (vừa vào chế độ phải thả tay mới được vẽ)
            yield return Frame((0, 0.35f, 0.5f, H), (1, 0.65f, 0.5f, H));
            yield return Frame((0, 0.35f, 0.5f, H), (1, 0.65f, 0.5f, H));
            Assert.IsTrue(_input.TwoHandsActive, "Tự do phải bật hai tay");
            Assert.AreEqual(2, _fake.RequestedHands, "Nguồn camera phải được yêu cầu tìm 2 tay");
            Assert.AreEqual(2, _input.VisibleHandCount);

            for (int i = 0; i <= 12; i++)
                yield return Frame((0, 0.35f, 0.4f + 0.02f * i, D), (1, 0.65f, 0.6f - 0.02f * i, D));
            Assert.AreEqual(2, _drawing.Strokes.Count, "Hai tay phải vẽ ra hai nét cùng lúc");
            Assert.IsTrue(_drawing.IsActive(_drawing.Strokes[0]) && _drawing.IsActive(_drawing.Strokes[1]));
            Assert.Greater(_drawing.Strokes[0].Count, 5);
            Assert.Greater(_drawing.Strokes[1].Count, 5);
            AssertEachStrokeOnOneSide();

            // Nguồn KHÔNG có mã tay và đổi thứ tự tay mỗi khung → vẫn gán đúng tay theo vị trí
            yield return Frame((-1, 0.35f, 0.5f, H), (-1, 0.65f, 0.5f, H));
            for (int i = 0; i <= 12; i++)
            {
                var a = (-1, 0.33f, 0.4f + 0.02f * i, D);
                var b = (-1, 0.67f, 0.6f - 0.02f * i, D);
                if (i % 2 == 0) yield return Frame(a, b); else yield return Frame(b, a);
            }
            yield return Frame((-1, 0.35f, 0.5f, H), (-1, 0.65f, 0.5f, H));
            Assert.AreEqual(4, _drawing.Strokes.Count);
            Assert.IsFalse(_drawing.IsDrawing, "Thả cử chỉ vẽ → hết nét đang vẽ");
            AssertEachStrokeOnOneSide();

            // Một tay biến mất giữa nét → chỉ nét của tay đó kết thúc
            for (int i = 0; i <= 6; i++)
                yield return Frame((0, 0.35f, 0.4f + 0.02f * i, D), (1, 0.65f, 0.6f - 0.02f * i, D));
            var rightStroke = _drawing.Strokes[_drawing.Strokes.Count - 1].Points[0].x > MidX
                ? _drawing.Strokes[_drawing.Strokes.Count - 1] : _drawing.Strokes[_drawing.Strokes.Count - 2];
            yield return Frame((1, 0.65f, 0.45f, D));
            Assert.IsTrue(_drawing.IsActive(rightStroke), "Tay phải vẫn đang vẽ");
            Assert.AreEqual(1, _input.VisibleHandCount);
            yield return Frame((1, 0.65f, 0.45f, H));
        }

        [UnityTest]
        public IEnumerator TwoHandsOff_OnlyPrimaryHandDraws()
        {
            const GestureType H = GestureType.Hover, D = GestureType.Draw;
            _drawing.MultiHand = false;
            HandInput.WantTwoHands = false;
            yield return Frame((0, 0.35f, 0.5f, H), (1, 0.65f, 0.5f, H));
            yield return Frame((0, 0.35f, 0.5f, H), (1, 0.65f, 0.5f, H));
            Assert.AreEqual(1, _fake.RequestedHands, "Tắt hai tay → nguồn chỉ cần 1 tay");
            for (int i = 0; i <= 10; i++)
                yield return Frame((0, 0.35f, 0.4f + 0.02f * i, D), (1, 0.65f, 0.6f - 0.02f * i, D));
            Assert.AreEqual(1, _drawing.Strokes.Count, "Một tay: chỉ tay chính vẽ");
            Assert.Less(_drawing.Strokes[0].Points[0].x, MidX, "Tay chính = tay xuất hiện ở khe 0 (bên trái)");
            yield return Frame((0, 0.35f, 0.5f, H), (1, 0.65f, 0.5f, H));
        }
    }
}
