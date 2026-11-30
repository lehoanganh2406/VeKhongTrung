"""Unit test cho gesture_logic (chạy: python -m unittest test_gesture_logic.py)."""
import math
import unittest

from gesture_logic import GestureStabilizer, build_packet, classify, hand_ids, remap_active_area


def make_pinch(others=False):
    """Chụm: ngón trỏ cong ra trước, đầu ngón cái chạm đầu ngón trỏ; others = 3 ngón còn lại duỗi (dấu OK)."""
    lm = make_hand(False, False, others, others, others)
    lm[6], lm[7], lm[8] = (0.44, 0.60), (0.42, 0.54), (0.41, 0.56)
    lm[3], lm[4] = (0.38, 0.68), (0.40, 0.58)
    return lm


def make_hand(thumb, index, middle, ring, pinky):
    """
    Sinh 21 landmark giả cho bàn tay dựng đứng (cổ tay ở dưới, y ảnh tăng xuống dưới).
    Ngón duỗi: các khớp thẳng lên. Ngón gập: đầu ngón quặp về gần lòng bàn tay.
    """
    lm = [(0.5, 0.9)] * 21
    lm = list(lm)
    lm[0] = (0.5, 0.9)                      # cổ tay
    bases = {1: 0.40, 5: 0.45, 9: 0.50, 13: 0.55, 17: 0.60}
    # ngón cái: đi ngang sang trái
    lm[1], lm[2] = (0.45, 0.85), (0.40, 0.80)
    if thumb:
        lm[3], lm[4] = (0.33, 0.75), (0.26, 0.70)
    else:
        lm[3], lm[4] = (0.45, 0.76), (0.55, 0.74)
    for (start, ext) in ((5, index), (9, middle), (13, ring), (17, pinky)):
        x = bases[start]
        lm[start] = (x, 0.70)                 # MCP
        lm[start + 1] = (x, 0.60)             # PIP
        if ext:
            lm[start + 2], lm[start + 3] = (x, 0.52), (x, 0.45)
        else:
            lm[start + 2], lm[start + 3] = (x, 0.66), (x, 0.74)
    return lm


class ClassifyTests(unittest.TestCase):
    def test_draw_is_pinch(self):
        self.assertEqual(classify(make_pinch()), "draw")
        self.assertEqual(classify(make_pinch(others=True)), "draw")   # dấu OK cũng vẽ

    def test_pinch_with_closed_hand(self):
        # Bàn tay khép (các ngón khác nắm), ngón trỏ cong nhiều nhưng vẫn chụm với ngón cái → vẫn vẽ
        lm = make_pinch()
        lm[6], lm[7], lm[8] = (0.45, 0.63), (0.44, 0.61), (0.43, 0.63)
        lm[3], lm[4] = (0.40, 0.70), (0.42, 0.62)
        self.assertEqual(classify(lm), "draw")
        # Nắm chặt (ngón cái gập ngang, xa đầu ngón trỏ) → không vẽ
        self.assertEqual(classify(make_hand(False, False, False, False, False)), "fist")

    def test_pinch_hysteresis(self):
        # Hé ngón cái ra một chút (0.4 cỡ tay): chưa vẽ thì không bắt đầu, đang vẽ thì không đứt nét
        lm = make_pinch()
        lm[4] = (0.33, 0.56)
        self.assertNotEqual(classify(lm), "draw")
        self.assertEqual(classify(lm, "draw"), "draw")

    def test_pointing_only_moves(self):
        # Chỉ giơ ngón trỏ (cử chỉ vẽ cũ) giờ là di chuyển — tránh vẽ nhầm
        self.assertEqual(classify(make_hand(False, True, False, False, False)), "hover")
        self.assertEqual(classify(make_hand(True, True, False, False, False)), "hover")

    def test_hover(self):
        self.assertEqual(classify(make_hand(False, True, True, False, False)), "hover")

    def test_palm(self):
        self.assertEqual(classify(make_hand(True, True, True, True, True)), "palm")

    def test_fist(self):
        self.assertEqual(classify(make_hand(False, False, False, False, False)), "fist")

    def test_none(self):
        self.assertEqual(classify(make_hand(False, True, False, False, True)), "none")
        self.assertEqual(classify(None), "none")

    def test_rotation_invariant(self):
        # Xoay bàn tay 70 độ quanh cổ tay: kết quả không đổi
        lm = make_pinch()
        a = math.radians(70)
        cx, cy = lm[0]
        rot = [(cx + (x - cx) * math.cos(a) - (y - cy) * math.sin(a),
                cy + (x - cx) * math.sin(a) + (y - cy) * math.cos(a)) for x, y in lm]
        self.assertEqual(classify(rot), "draw")


class StabilizerTests(unittest.TestCase):
    def test_requires_four_frames(self):
        s = GestureStabilizer(required=4)
        outs = [s.update("draw") for _ in range(4)]
        self.assertEqual(outs, ["none", "none", "none", "draw"])

    def test_draw_enters_fast_exits_slow(self):
        s = GestureStabilizer(required=4, draw_enter=2, draw_exit=6)
        self.assertEqual([s.update("draw") for _ in range(2)], ["none", "draw"])
        # 5 khung mất cử chỉ vẽ vẫn giữ "draw", khung thứ 6 mới thôi
        self.assertEqual([s.update("hover") for _ in range(6)], ["draw"] * 5 + ["hover"])

    def test_flicker_ignored(self):
        s = GestureStabilizer(required=4, initial="draw")
        seq = ["hover", "draw", "hover", "hover", "draw", "draw"]
        self.assertTrue(all(s.update(g) == "draw" for g in seq))


class MiscTests(unittest.TestCase):
    def test_remap(self):
        self.assertAlmostEqual(remap_active_area(0.1, 0.1), 0.0)
        self.assertAlmostEqual(remap_active_area(0.5, 0.1), 0.5)
        self.assertAlmostEqual(remap_active_area(0.95, 0.1), 1.0)

    def test_packet(self):
        p = build_packet(True, 0.123456, 0.5, "weird", 29.97, 1700000000000)
        self.assertEqual(p["gesture"], "none")
        self.assertEqual(p["x"], 0.1235)
        self.assertEqual(set(p), {"detected", "x", "y", "gesture", "fps", "ts"})

    def test_packet_two_hands(self):
        p = build_packet(True, 0.5, 0.4, "draw", 30, 1, [(1, 0.5, 0.4, "draw"), (0, 0.2, 0.3, "bad")])
        self.assertEqual([h["id"] for h in p["hands"]], [1, 0])
        self.assertEqual(p["hands"][1]["gesture"], "none")
        self.assertEqual(p["hands"][0]["x"], p["x"])

    def test_hand_ids(self):
        self.assertEqual(hand_ids(["Right", "Left"]), [1, 0])
        self.assertEqual(hand_ids(["Left", "Left"]), [0, 2])   # nhận nhầm cùng tay → mã khác nhau
        self.assertEqual(hand_ids(["", "Right"]), [2, 1])


if __name__ == "__main__":
    unittest.main()
