"""
LÀM SẠCH NÉT trước khi nhận dạng (port 1:1 sang C#: Assets/Scripts/Shapes/StrokeCleaner.cs; golden ml/golden/cleaning_golden.txt).

Nét vẽ bằng bàn tay trên không khác nét chuột của Quick, Draw!: rung, có "móc" ở đầu/cuối nét (lúc chụm/thả ngón),
bị đứt khi camera mất tay một lúc, có chấm lạc. Các bước (tham số tính theo cạnh lớn nhất E của khung bao cả bức):
1) Nối nét đứt: nét sau bắt đầu cách điểm cuối nét trước < MERGE·E → ghép làm một.
2) Bỏ chấm lạc: nét dài < STRAY·E (chỉ khi còn nét khác).
3) Lấy mẫu đều (bước SPACING·E) rồi làm mượt trung bình trượt (cửa sổ ±SMOOTH điểm, giữ hai đầu).
4) Cắt móc: trong đoạn HOOK·(độ dài nét) ở mỗi đầu (tối đa HOOK_MAX·E), chỗ đổi hướng > HOOK_ANGLE độ → cắt bỏ phần móc.
5) Rút gọn Ramer–Douglas–Peucker ε = RDP·E (giống dữ liệu "simplified" của Quick, Draw!: ε = 2 trên khung 256).
Tọa độ bất kỳ (không phụ thuộc chiều trục y). Tính bằng float64.
"""
import math

MERGE = 0.04
STRAY = 0.015
SPACING = 0.01
SMOOTH = 2
HOOK = 0.15
HOOK_MAX = 0.08
HOOK_ANGLE = 95.0
HOOK_SPAN = 4        # góc đo giữa điểm i−4, i, i+4 (≈ 4% khung) — đủ rộng để vượt qua phần đã làm mượt
RDP = 2.0 / 256.0


def _extent(strokes):
    xs = [x for s in strokes for x in s[0]]
    ys = [y for s in strokes for y in s[1]]
    if not xs:
        return 0.0
    return max(max(xs) - min(xs), max(ys) - min(ys))


def _length(pts):
    return sum(math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(len(pts) - 1))


def _resample(pts, step):
    if len(pts) < 2 or step <= 0:
        return list(pts)
    out = [pts[0]]
    acc = 0.0
    prev = pts[0]
    i = 1
    while i < len(pts):
        cur = pts[i]
        d = math.hypot(cur[0] - prev[0], cur[1] - prev[1])
        if d > 0 and acc + d >= step:
            t = (step - acc) / d
            q = (prev[0] + t * (cur[0] - prev[0]), prev[1] + t * (cur[1] - prev[1]))
            out.append(q)
            prev = q
            acc = 0.0
            continue
        acc += d
        prev = cur
        i += 1
    last = pts[-1]
    if math.hypot(last[0] - out[-1][0], last[1] - out[-1][1]) > 1e-9:
        out.append(last)
    return out


def _smooth(pts, w):
    n = len(pts)
    if n < 3 or w <= 0:
        return list(pts)
    out = []
    for i in range(n):
        k = min(w, i, n - 1 - i)   # cửa sổ đối xứng, co lại sát hai đầu → giữ nguyên điểm đầu/cuối
        sx = sy = 0.0
        for j in range(i - k, i + k + 1):
            sx += pts[j][0]
            sy += pts[j][1]
        out.append((sx / (2 * k + 1), sy / (2 * k + 1)))
    return out


def _turn(a, b, c):
    """Góc đổi hướng (độ) tại b: 0 = đi thẳng, 180 = quay ngược."""
    ux, uy = b[0] - a[0], b[1] - a[1]
    vx, vy = c[0] - b[0], c[1] - b[1]
    nu, nv = math.hypot(ux, uy), math.hypot(vx, vy)
    if nu < 1e-12 or nv < 1e-12:
        return 0.0
    cos = max(-1.0, min(1.0, (ux * vx + uy * vy) / (nu * nv)))
    return math.degrees(math.acos(cos))


def _dehook(pts, extent):
    n = len(pts)
    if n < 5:
        return pts
    total = _length(pts)
    limit = min(HOOK * total, HOOK_MAX * extent)
    # Đầu nét: chỗ gập mạnh nhất trong đoạn đầu
    start, best, acc = 0, HOOK_ANGLE, 0.0
    for i in range(1, n - 1):
        acc += math.hypot(pts[i][0] - pts[i - 1][0], pts[i][1] - pts[i - 1][1])
        if acc > limit:
            break
        a = _turn(pts[max(0, i - HOOK_SPAN)], pts[i], pts[min(n - 1, i + HOOK_SPAN)])
        if a > best:
            best, start = a, i
    end, best, acc = n - 1, HOOK_ANGLE, 0.0
    for i in range(n - 2, 0, -1):
        acc += math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1])
        if acc > limit:
            break
        a = _turn(pts[max(0, i - HOOK_SPAN)], pts[i], pts[min(n - 1, i + HOOK_SPAN)])
        if a > best:
            best, end = a, i
    if end - start < 2:
        return pts
    return pts[start:end + 1]


def _rdp(pts, eps):
    if len(pts) < 3:
        return list(pts)
    keep = [False] * len(pts)
    keep[0] = keep[-1] = True
    stack = [(0, len(pts) - 1)]
    while stack:
        a, b = stack.pop()
        ax, ay = pts[a]
        bx, by = pts[b]
        dx, dy = bx - ax, by - ay
        L = math.hypot(dx, dy)
        idx, dmax = -1, eps
        for i in range(a + 1, b):
            px, py = pts[i]
            d = math.hypot(px - ax, py - ay) if L < 1e-12 else abs(dy * (px - ax) - dx * (py - ay)) / L
            if d > dmax:
                idx, dmax = i, d
        if idx >= 0:
            keep[idx] = True
            stack.append((a, idx))
            stack.append((idx, b))
    return [p for p, k in zip(pts, keep) if k]


def clean(strokes):
    """strokes: [(xs, ys), ...] → danh sách nét đã làm sạch cùng định dạng."""
    pts = [list(zip(map(float, xs), map(float, ys))) for xs, ys in strokes if len(xs) > 0]
    E = _extent([(list(map(float, xs)), list(map(float, ys))) for xs, ys in strokes if len(xs) > 0])
    if not pts or E < 1e-9:
        return [(list(map(float, xs)), list(map(float, ys))) for xs, ys in strokes if len(xs) > 0]
    # 1) nối nét đứt
    merged = [pts[0]]
    for s in pts[1:]:
        e = merged[-1][-1]
        if math.hypot(s[0][0] - e[0], s[0][1] - e[1]) < MERGE * E:
            merged[-1] = merged[-1] + s
        else:
            merged.append(s)
    # 2) bỏ chấm lạc
    kept = [s for s in merged if _length(s) >= STRAY * E]
    if not kept:
        kept = [max(merged, key=_length)]
    out = []
    for s in kept:
        s = _smooth(_resample(s, SPACING * E), SMOOTH)   # 3)
        s = _dehook(s, E)                                # 4)
        s = _rdp(s, RDP * E)                             # 5)
        out.append(([p[0] for p in s], [p[1] for p in s]))
    return out
