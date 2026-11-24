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
PINKY_MCP = 17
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


def classify(lm):
    """
    Phân loại cử chỉ thô từ 21 landmark:
      - palm : cả 5 ngón duỗi (xòe tay)
      - fist : 4 ngón (trỏ..út) đều gập (nắm tay), ngón cái tùy ý
      - draw : chỉ ngón trỏ duỗi (ngón cái tùy ý cho tự nhiên)
      - hover: ngón trỏ + ngón giữa duỗi, áp út + út gập
      - none : các trường hợp khác
    """
    if lm is None or len(lm) < 21:
        return "none"
    thumb, index, middle, ring, pinky = finger_states(lm)
    if thumb and index and middle and ring and pinky:
        return "palm"
    if not (index or middle or ring or pinky):
        return "fist"
    if index and not middle and not ring and not pinky:
        return "draw"
    if index and middle and not ring and not pinky:
        return "hover"
    return "none"


class GestureStabilizer:
    """
    Chống nhấp nháy cử chỉ: cử chỉ đầu ra chỉ đổi khi cử chỉ mới
    xuất hiện liên tiếp `required` frame (mặc định 4).
    """

    def __init__(self, required=4, initial="none"):
        self.required = required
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
        if self._count >= self.required:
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
