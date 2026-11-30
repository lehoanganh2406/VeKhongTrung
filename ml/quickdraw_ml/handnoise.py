"""
GIẢ LẬP nét vẽ bằng bàn tay trên không (camera + AI bàn tay) từ nét Quick, Draw! (khung 0..255):
- lấy mẫu dày (như con trỏ 30 khung/giây), rung tần số cao (σ ~ 0.6–1.6% khung) + lệch chậm (bước ngẫu nhiên làm mượt),
- "móc" đầu/cuối nét (lúc chụm / thả ngón, đầu ngón trượt đi 3–8% khung theo hướng ngẫu nhiên),
- thả ngón trễ: nét kéo dài một đoạn về phía nét kế tiếp,
- đứt nét (camera mất tay) và chấm lạc.
Dùng cho augmentation khi train và để đo độ chính xác (evaluate_hand). Tất cả theo seed (random.Random).
"""
import math


def _dense(xs, ys, step):
    out = [(xs[0], ys[0])]
    for i in range(1, len(xs)):
        ax, ay, bx, by = xs[i - 1], ys[i - 1], xs[i], ys[i]
        n = max(1, int(math.hypot(bx - ax, by - ay) / step))
        for k in range(1, n + 1):
            t = k / n
            out.append((ax + t * (bx - ax), ay + t * (by - ay)))
    return out


def _drift(n, amp, rnd):
    """Lệch chậm: bước ngẫu nhiên làm mượt (2 lần trung bình trượt), biên độ ~amp."""
    vx = vy = 0.0
    raw = []
    for _ in range(n):
        vx = 0.9 * vx + rnd.gauss(0, 1)
        vy = 0.9 * vy + rnd.gauss(0, 1)
        raw.append((vx, vy))
    m = max(1e-9, max(math.hypot(x, y) for x, y in raw))
    return [(x / m * amp, y / m * amp) for x, y in raw]


def _hook(p, size, rnd):
    a = rnd.uniform(0, 2 * math.pi)
    L = size * rnd.uniform(0.03, 0.08)
    k = rnd.randint(2, 4)
    return [(p[0] + math.cos(a) * L * (j / k), p[1] + math.sin(a) * L * (j / k)) for j in range(k, 0, -1)]


def simulate(strokes, rnd, strength=1.0):
    """strokes [(xs, ys)] → nét "vẽ bằng tay" [(xs, ys)]. strength 0..1.5 nhân biên độ nhiễu."""
    strokes = [(list(map(float, xs)), list(map(float, ys))) for xs, ys in strokes if len(xs) > 0]
    if not strokes:
        return strokes
    xs_all = [x for s in strokes for x in s[0]]
    ys_all = [y for s in strokes for y in s[1]]
    size = max(1.0, max(max(xs_all) - min(xs_all), max(ys_all) - min(ys_all)))
    jitter = size * rnd.uniform(0.006, 0.016) * strength
    drift = size * rnd.uniform(0.005, 0.02) * strength
    out = []
    for si, (xs, ys) in enumerate(strokes):
        pts = _dense(xs, ys, size * rnd.uniform(0.012, 0.03))
        d = _drift(len(pts), drift, rnd)
        pts = [(x + dx + rnd.gauss(0, jitter), y + dy + rnd.gauss(0, jitter)) for (x, y), (dx, dy) in zip(pts, d)]
        if len(pts) > 1 and rnd.random() < 0.5 * strength:
            pts = _hook(pts[0], size, rnd) + pts
        if len(pts) > 1 and rnd.random() < 0.5 * strength:
            pts = pts + _hook(pts[-1], size, rnd)[::-1]
        # thả ngón trễ: kéo về phía đầu nét sau
        if si + 1 < len(strokes) and rnd.random() < 0.15 * strength:
            nx, ny = strokes[si + 1][0][0], strokes[si + 1][1][0]
            e = pts[-1]
            f = rnd.uniform(0.1, 0.3)
            pts.append((e[0] + (nx - e[0]) * f, e[1] + (ny - e[1]) * f))
        # đứt nét
        if len(pts) > 12 and rnd.random() < 0.2 * strength:
            c = rnd.randint(4, len(pts) - 5)
            out.append(([p[0] for p in pts[:c]], [p[1] for p in pts[:c]]))
            pts = pts[c + 1:]
        out.append(([p[0] for p in pts], [p[1] for p in pts]))
    if rnd.random() < 0.15 * strength:   # chấm lạc
        x, y = rnd.uniform(min(xs_all), max(xs_all)), rnd.uniform(min(ys_all), max(ys_all))
        out.append(([x, x + size * 0.005], [y, y]))
    return out
