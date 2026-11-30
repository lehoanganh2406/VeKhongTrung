"""
hand_tracker.py — Theo dõi bàn tay bằng MediaPipe Hands và gửi sang Unity qua UDP.

Mỗi frame gửi một gói JSON tới 127.0.0.1:5052:
  {"detected": true, "x": 0.52, "y": 0.31, "gesture": "draw", "fps": 28.5, "ts": <unix ms>,
   "hands": [{"id": 1, "x": 0.52, "y": 0.31, "gesture": "draw"}, {"id": 0, ...}]}
  - x, y: đầu ngón trỏ (landmark 8) chuẩn hóa 0..1, ảnh đã lật gương, y đã lật (0 = dưới) — của tay đầu tiên.
  - hands: mọi tay (tối đa --hands, mặc định 2), id 0 = tay trái / 1 = tay phải (handedness MediaPipe).
    Unity dùng tay thứ hai để vẽ bằng HAI TAY ở chế độ Tự do.
  - gesture: draw (chụm ngón cái + trỏ) | hover (giơ ngón trỏ) | palm | fist | none (chỉ đổi khi ổn định 4 frame).
  - ts: thời điểm chụp frame (unix ms) để Unity đo độ trễ.

Chạy:  python hand_tracker.py [--camera 0] [--port 5052] [--margin 0.1] [--hands 2] [--no-window]
Cửa sổ debug: nhấn Q (hoặc ESC) để thoát.
"""
import argparse
import json
import socket
import time

import cv2
import mediapipe as mp

from gesture_logic import GestureStabilizer, build_packet, classify, hand_ids, remap_active_area

# Màu BGR để hiển thị cử chỉ trên cửa sổ debug
GESTURE_COLORS = {
    "draw": (80, 220, 80),
    "hover": (255, 200, 0),
    "palm": (0, 220, 255),
    "fist": (160, 160, 160),
    "none": (90, 90, 90),
}


def parse_args():
    ap = argparse.ArgumentParser(description="Hand tracker -> Unity (UDP)")
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5052)
    ap.add_argument("--camera", type=int, default=0, help="chỉ số webcam")
    ap.add_argument("--width", type=int, default=1280)
    ap.add_argument("--height", type=int, default=720)
    ap.add_argument("--margin", type=float, default=0.1,
                    help="lề vùng hoạt động (0..0.3) được ánh xạ ra toàn màn hình")
    ap.add_argument("--stable", type=int, default=4, help="số frame để xác nhận cử chỉ mới")
    ap.add_argument("--complexity", type=int, default=1, choices=(0, 1),
                    help="0 = nhanh hơn, 1 = chính xác hơn")
    ap.add_argument("--hands", type=int, default=2, choices=(1, 2),
                    help="số bàn tay tối đa (2 = vẽ hai tay ở chế độ Tự do)")
    ap.add_argument("--no-window", action="store_true", help="không hiện cửa sổ debug")
    return ap.parse_args()


def open_camera(index, width, height):
    cap = cv2.VideoCapture(index)
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
    if not cap.isOpened():
        raise SystemExit(f"Không mở được webcam {index}. Thử --camera 1 hoặc kiểm tra quyền Camera.")
    return cap


def draw_debug(frame, all_landmarks, gesture, raw_gesture, fps, margin, tips, sent):
    """Vẽ khung xương các tay, vùng hoạt động, cử chỉ, FPS lên frame. tips = [(điểm px, cử chỉ)]."""
    h, w = frame.shape[:2]
    for hand_landmarks in all_landmarks:
        mp.solutions.drawing_utils.draw_landmarks(
            frame, hand_landmarks, mp.solutions.hands.HAND_CONNECTIONS,
            mp.solutions.drawing_styles.get_default_hand_landmarks_style(),
            mp.solutions.drawing_styles.get_default_hand_connections_style())
    # Vùng hoạt động (được ánh xạ ra toàn màn hình game)
    if margin > 0:
        x0, y0 = int(w * margin), int(h * margin)
        cv2.rectangle(frame, (x0, y0), (w - x0, h - y0), (120, 120, 120), 1)
    color = GESTURE_COLORS.get(gesture, (255, 255, 255))
    for tip_px, g in tips:
        c = GESTURE_COLORS.get(g, (255, 255, 255))
        cv2.circle(frame, tip_px, 12, c, -1 if g == "draw" else 2)
    cv2.rectangle(frame, (0, 0), (w, 70), (30, 30, 30), -1)
    cv2.putText(frame, f"Gesture: {gesture}  (raw: {raw_gesture})", (12, 28),
                cv2.FONT_HERSHEY_SIMPLEX, 0.8, color, 2)
    cv2.putText(frame, f"FPS: {fps:5.1f}   UDP packets: {sent}   [Q] quit", (12, 58),
                cv2.FONT_HERSHEY_SIMPLEX, 0.6, (230, 230, 230), 1)


def main():
    args = parse_args()
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    target = (args.host, args.port)
    cap = open_camera(args.camera, args.width, args.height)

    hands = mp.solutions.hands.Hands(
        static_image_mode=False,
        max_num_hands=args.hands,
        model_complexity=args.complexity,
        min_detection_confidence=0.7,
        min_tracking_confidence=0.5)
    stabilizers = {}   # mã tay -> GestureStabilizer (mỗi tay chống nhấp nháy riêng)

    fps = 0.0
    last_time = time.perf_counter()
    sent = 0
    print(f"Đang gửi UDP tới {target[0]}:{target[1]} ... (Q để thoát)")

    try:
        while True:
            ok, frame = cap.read()
            if not ok:
                print("Không đọc được frame từ webcam.")
                break
            ts_ms = int(time.time() * 1000)          # thời điểm chụp, dùng đo độ trễ
            frame = cv2.flip(frame, 1)                # lật gương cho tự nhiên
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            rgb.flags.writeable = False
            result = hands.process(rgb)

            # FPS làm mượt theo trung bình động hàm mũ
            now = time.perf_counter()
            dt = max(1e-6, now - last_time)
            last_time = now
            fps = 1.0 / dt if fps == 0 else fps * 0.9 + (1.0 / dt) * 0.1

            all_lm = list(result.multi_hand_landmarks or [])
            raw_gesture = "none"
            gesture = "none"
            tips = []
            hands_out = []
            if all_lm:
                labels = [hd.classification[0].label for hd in (result.multi_handedness or [])]
                labels += [""] * (len(all_lm) - len(labels))
                ids = hand_ids(labels)
                h, w = frame.shape[:2]
                for k, (hand_lm, hid) in enumerate(zip(all_lm, ids)):
                    lm = hand_lm.landmark
                    stab = stabilizers.setdefault(hid, GestureStabilizer(required=args.stable, draw_enter=2, draw_exit=6))
                    raw = classify(lm, stab.current)   # ngưỡng trễ khi đang chụm vẽ
                    g = stab.update(raw)
                    tip = lm[8]
                    x = remap_active_area(tip.x, args.margin)
                    y = 1.0 - remap_active_area(tip.y, args.margin)   # lật y: 0 = dưới
                    tips.append(((int(tip.x * w), int(tip.y * h)), g))
                    hands_out.append((hid, x, y, g))
                    if k == 0:
                        raw_gesture, gesture = raw, g
                # Tay đã mất → quên bộ chống nhấp nháy
                for hid in [i for i in stabilizers if i not in ids]:
                    del stabilizers[hid]
                _, x0, y0, g0 = hands_out[0]
                packet = build_packet(True, x0, y0, g0, fps, ts_ms, hands_out)
            else:
                stabilizers.clear()
                packet = build_packet(False, 0.0, 0.0, "none", fps, ts_ms)

            try:
                sock.sendto(json.dumps(packet).encode("utf-8"), target)
                sent += 1
            except OSError as e:
                print("Lỗi gửi UDP:", e)

            if not args.no_window:
                draw_debug(frame, all_lm, gesture, raw_gesture, fps, args.margin, tips, sent)
                cv2.imshow("Hand Tracker (Q de thoat)", frame)
                key = cv2.waitKey(1) & 0xFF
                if key in (ord("q"), ord("Q"), 27):
                    break
    except KeyboardInterrupt:
        pass
    finally:
        cap.release()
        hands.close()
        sock.close()
        cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
