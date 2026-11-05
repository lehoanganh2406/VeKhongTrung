"""
Bộ rasterizer DUY NHẤT của dự án: nét vẽ → ảnh 28x28 grayscale (0..1).
Được port Y HỆT sang C# (Assets/Scripts/AI/DrawingRasterizer.cs) và dùng chung trong ai-service.
Mọi thay đổi ở đây phải cập nhật bản C# và chạy lại golden test (python -m quickdraw_ml golden).

Quy ước:
- Tọa độ ẢNH: x sang phải, y XUỐNG dưới (như dữ liệu Quick, Draw!). Unity (y lên) phải đổi y → −y trước khi gọi.
- strokes: danh sách nét, mỗi nét là (xs, ys) — hai dãy số cùng độ dài (định dạng "simplified" của Quick, Draw!).

Thuật toán:
1) Khung bao của mọi điểm; extent = max(rộng, cao) (giữ tỉ lệ), nếu 0 thì = 1.
2) Co đều: scale = (SIZE − 2·PAD) / extent; căn giữa hình trong vùng [PAD, SIZE − PAD].
   Điểm (x, y) → pixel (PAD + offX + (x − minX)·scale, PAD + offY + (y − minY)·scale); pixel (i, j) phủ [i, i+1).
3) Vẽ từng đoạn thẳng với độ dày cố định LINE_WIDTH pixel, khử răng cưa tuyến tính:
   giá trị pixel = clamp(r + 0.5 − d, 0, 1), r = LINE_WIDTH/2, d = khoảng cách từ tâm pixel (i+0.5, j+0.5)
   tới đoạn thẳng. Chồng nét lấy max. Nét một điểm vẽ thành chấm tròn.
Tính bằng float64 (C# dùng double) để hai bản cho kết quả trùng nhau tới ~1e-9.
"""
import math

import numpy as np

SIZE = 28
PAD = 2
LINE_WIDTH = 1.6


def _bounds(strokes):
    minx = miny = math.inf
    maxx = maxy = -math.inf
    for xs, ys in strokes:
        for x, y in zip(xs, ys):
            if x < minx: minx = x
            if x > maxx: maxx = x
            if y < miny: miny = y
            if y > maxy: maxy = y
    return minx, miny, maxx, maxy


def to_pixels(strokes, size=SIZE, pad=PAD):
    """Chuẩn hóa khung bao → danh sách nét theo tọa độ pixel (float)."""
    strokes = [(list(map(float, xs)), list(map(float, ys))) for xs, ys in strokes if len(xs) > 0]
    if not strokes:
        return []
    minx, miny, maxx, maxy = _bounds(strokes)
    w, h = maxx - minx, maxy - miny
    extent = max(w, h)
    if extent < 1e-9:
        extent = 1.0
    inner = size - 2 * pad
    scale = inner / extent
    offx = pad + (inner - w * scale) / 2.0
    offy = pad + (inner - h * scale) / 2.0
    out = []
    for xs, ys in strokes:
        out.append(([offx + (x - minx) * scale for x in xs], [offy + (y - miny) * scale for y in ys]))
    return out


def rasterize(strokes, size=SIZE, pad=PAD, width=LINE_WIDTH):
    """Trả về mảng numpy float64 (size, size), hàng 0 = trên cùng."""
    img = np.zeros((size, size), dtype=np.float64)
    r = width / 2.0
    for xs, ys in to_pixels(strokes, size, pad):
        n = len(xs)
        segs = [(xs[0], ys[0], xs[0], ys[0])] if n == 1 else [(xs[i], ys[i], xs[i + 1], ys[i + 1]) for i in range(n - 1)]
        for ax, ay, bx, by in segs:
            x0 = max(0, int(math.floor(min(ax, bx) - r - 1)))
            x1 = min(size - 1, int(math.ceil(max(ax, bx) + r + 1)))
            y0 = max(0, int(math.floor(min(ay, by) - r - 1)))
            y1 = min(size - 1, int(math.ceil(max(ay, by) + r + 1)))
            if x0 > x1 or y0 > y1:
                continue
            cx = np.arange(x0, x1 + 1, dtype=np.float64) + 0.5
            cy = np.arange(y0, y1 + 1, dtype=np.float64) + 0.5
            px, py = np.meshgrid(cx, cy)            # py: hàng (y), px: cột (x)
            dx, dy = bx - ax, by - ay
            len2 = dx * dx + dy * dy
            if len2 < 1e-12:
                t = np.zeros_like(px)
            else:
                t = np.clip(((px - ax) * dx + (py - ay) * dy) / len2, 0.0, 1.0)
            qx = px - (ax + t * dx)
            qy = py - (ay + t * dy)
            d = np.sqrt(qx * qx + qy * qy)
            v = np.clip(r + 0.5 - d, 0.0, 1.0)
            region = img[y0:y1 + 1, x0:x1 + 1]
            np.maximum(region, v, out=region)
    return img


def truncate(strokes, fraction):
    """Nét vẽ dang dở: giữ ceil(fraction · số nét) nét đầu (tối thiểu 1)."""
    k = max(1, int(math.ceil(fraction * len(strokes))))
    return strokes[:k]
