"""
Sinh thời gian vẽ hợp lý cho nét (dữ liệu "simplified" không có thời gian):
- Bắt đầu sau 300–800 ms (suy nghĩ).
- Trong một nét: tốc độ bút v ∈ [220, 420] đơn vị/giây (tọa độ 0..255), t tăng theo độ dài đoạn.
- Giữa hai nét: nhấc bút 150–450 ms.
Trả về mảng t (ms) cho từng điểm, cùng cấu trúc với nét.
"""
import math
import random


def synth_times(strokes, seed=0):
    rnd = random.Random(seed)
    t = rnd.uniform(300, 800)
    speed = rnd.uniform(220, 420)
    out = []
    for xs, ys in strokes:
        ts = []
        for i in range(len(xs)):
            if i > 0:
                t += 1000.0 * math.hypot(xs[i] - xs[i - 1], ys[i] - ys[i - 1]) / (speed * rnd.uniform(0.8, 1.2))
            ts.append(int(round(t)))
        out.append(ts)
        t += rnd.uniform(150, 450)
    return out
