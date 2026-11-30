"""
Logic nhận dạng cử chỉ tay — tách riêng, KHÔNG phụ thuộc OpenCV/MediaPipe để dễ unit test.

Đầu vào là 21 landmark của MediaPipe Hands (mỗi điểm có x, y [, z] chuẩn hóa).
Chỉ số landmark:
    0 = cổ tay
    1-4  = ngón cái (CMC, MCP, IP, TIP)
    5-8  = ngón trỏ (MCP, PIP, DIP, TIP)
    9-12 = ngón giữa, 13-16 = ngón áp út, 17-20 = ngón út
"""
import math

WRIST = 0
THUMB_MCP, THUMB_IP, THUMB_TIP = 2, 3, 4
INDEX_MCP, INDEX_TIP, MIDDLE_MCP = 5, 8, 9
PINKY_MCP = 17
# Chụm (vẽ): khoảng cách đầu ngón cái – đầu ngón trỏ, chia cho cỡ bàn tay (cổ tay → gốc ngón giữa) để không phụ thuộc
# xa/gần camera. Ngưỡng trễ: bắt đầu chụm < 0.33, đang vẽ thì chỉ nhả khi > 0.45 → nét không đứt vì rung tay.
PINCH_ON, PINCH_OFF = 0.33, 0.45
# Ngón trỏ không quặp sát gốc (đầu ngón cách gốc ngón trỏ > 0.2 cỡ bàn tay) — vẫn nhận chụm khi các ngón khác nắm lại
# (bàn tay khép); nắm chặt hẳn thì đầu ngón cái thường cách đầu ngón trỏ > 0.33 nên không vẽ nhầm.
INDEX_REACH = 0.2
# (đầu ngón, khớp PIP) cho 4 ngón: trỏ, giữa, áp út, út
FINGERS = [(8, 6), (12, 10), (16, 14), (20, 18)]

GESTURES = ("draw", "hover", "palm", "fist", "none")


def _xy(p):
    """Lấy (x, y) từ landmark: hỗ trợ object MediaPipe (.x, .y) hoặc tuple/list."""
    if hasattr(p, "x"):
        return p.x, p.y
    return p[0], p[1]


def dist(a, b):
    ax, ay = _xy(a)
    bx, by = _xy(b)
    return math.hypot(ax - bx, ay - by)


def finger_extended(lm, tip, pip, ratio=1.1):
    """
    Ngón duỗi nếu đầu ngón xa cổ tay hơn khớp PIP một tỉ lệ `ratio`.
    So sánh khoảng cách tới cổ tay (không so sánh tọa độ y) nên vẫn đúng
    khi bàn tay nghiêng/xoay.
    """
    return dist(lm[tip], lm[WRIST]) > dist(lm[pip], lm[WRIST]) * ratio


def thumb_extended(lm, ratio=1.2):
    """
    Ngón cái duỗi nếu đầu ngón cái ở xa gốc ngón út (landmark 17).
    Khi nắm, đầu ngón cái gập vào lòng bàn tay nên gần landmark 17.
    Cách này không phụ thuộc tay trái/phải.
    """
    return dist(lm[THUMB_TIP], lm[PINKY_MCP]) > dist(lm[THUMB_MCP], lm[PINKY_MCP]) * ratio


def finger_states(lm):
    """Trả về (cái, trỏ, giữa, áp út, út) dạng bool."""
    fingers = [finger_extended(lm, t, p) for t, p in FINGERS]
    return (thumb_extended(lm), *fingers)


def hand_size(lm):
    """Cỡ bàn tay = cổ tay → gốc ngón giữa (ổn định khi ngón co duỗi)."""
    return max(1e-6, dist(lm[WRIST], lm[MIDDLE_MCP]))


def is_pinching(lm, prev=None):
    """
    Chụm ngón cái + ngón trỏ: |đầu cái − đầu trỏ| / cỡ tay < PINCH_ON (đang vẽ thì < PINCH_OFF — ngưỡng trễ)
    VÀ ngón trỏ vươn ra (không phải nắm tay).
    """
    size = hand_size(lm)
    limit = PINCH_OFF if prev == "draw" else PINCH_ON
    return (dist(lm[THUMB_TIP], lm[INDEX_TIP]) / size < limit
            and dist(lm[INDEX_TIP], lm[INDEX_MCP]) / size > INDEX_REACH)


def classify(lm, prev=None):
    """
    Phân loại cử chỉ thô từ 21 landmark (prev = cử chỉ đang giữ, cho ngưỡng trễ của "chụm"):
      - draw : CHỤM đầu ngón cái và đầu ngón trỏ (các ngón khác tùy ý) — vẽ chỉ khi chụm → giơ tay/ra hiệu không vẽ nhầm
      - palm : cả 5 ngón duỗi (xòe tay)
      - fist : 4 ngón (trỏ..út) đều gập (nắm tay), ngón cái tùy ý
      - hover: ngón trỏ duỗi (một mình hoặc cùng ngón giữa), áp út + út gập — di chuyển con trỏ, không vẽ
      - none : các trường hợp khác
    """
    if lm is None or len(lm) < 21:
        return "none"
    if is_pinching(lm, prev):
        return "draw"
    thumb, index, middle, ring, pinky = finger_states(lm)
    if thumb and index and middle and ring and pinky:
        return "palm"
    if not (index or middle or ring or pinky):
        return "fist"
    if index and not ring and not pinky:
        return "hover"
    return "none"


class GestureStabilizer:
    """
    Chống nhấp nháy cử chỉ: cử chỉ đầu ra chỉ đổi khi cử chỉ mới
    xuất hiện liên tiếp `required` frame (mặc định 4). Riêng cử chỉ vẽ: vào sau `draw_enter` frame, thôi vẽ sau
    `draw_exit` frame (vào nhanh, ra chậm → nét không đứt vì nhấp nháy). Giống GestureStabilizer bản C#.
    """

    def __init__(self, required=4, initial="none", draw_enter=None, draw_exit=None):
        self.required = required
        self.draw_enter = draw_enter or required
        self.draw_exit = draw_exit or required
        self.current = initial
        self._candidate = initial
        self._count = 0

    def update(self, raw):
        if raw == self.current:
            self._candidate = raw
            self._count = 0
            return self.current
        if raw == self._candidate:
            self._count += 1
        else:
            self._candidate = raw
            self._count = 1
        need = self.draw_enter if raw == "draw" else self.draw_exit if self.current == "draw" else self.required
        if self._count >= need:
            self.current = raw
            self._count = 0
        return self.current

    def reset(self, value="none"):
        self.current = value
        self._candidate = value
        self._count = 0


def remap_active_area(v, margin):
    """
    Ánh xạ vùng hoạt động [margin, 1-margin] của khung hình ra [0, 1]
    để người dùng chạm được mép màn hình mà không phải đưa tay ra khỏi camera.
    """
    if margin <= 0:
        return min(1.0, max(0.0, v))
    v = (v - margin) / (1.0 - 2.0 * margin)
    return min(1.0, max(0.0, v))


def build_packet(detected, x, y, gesture, fps, ts_ms, hands=None):
    """
    Tạo dict gói tin gửi sang Unity (khớp HandPacket.cs).
    hands (tùy chọn): danh sách (id, x, y, gesture) của MỌI tay thấy được — x/y/gesture chính = tay đầu tiên.
    """
    packet = {
        "detected": bool(detected),
        "x": round(float(x), 4),
        "y": round(float(y), 4),
        "gesture": gesture if gesture in GESTURES else "none",
        "fps": round(float(fps), 1),
        "ts": int(ts_ms),
    }
    if hands:
        packet["hands"] = [
            {"id": int(i), "x": round(float(hx), 4), "y": round(float(hy), 4),
             "gesture": g if g in GESTURES else "none"}
            for (i, hx, hy, g) in hands
        ]
    return packet


def hand_ids(labels):
    """
    Mã ổn định cho từng tay từ nhãn handedness của MediaPipe ("Left" → 0, "Right" → 1): thứ tự tay trong kết quả
    MediaPipe đổi giữa các frame nên không dùng chỉ số. Hai tay cùng nhãn (nhận nhầm) → tay sau lấy mã 2, 3...
    """
    ids, used = [], set()
    for k, lab in enumerate(labels):
        i = {"Left": 0, "Right": 1}.get(lab, 2 + k)
        while i in used:
            i += 2
        used.add(i)
        ids.append(i)
    return ids
