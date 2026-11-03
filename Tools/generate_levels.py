#!/usr/bin/env python3
"""
Sinh các file chủ đề / màn chơi JSON cho Unity: Assets/Resources/Levels/*.json
(định dạng xem Assets/Scripts/Levels/LevelData.cs).

Chạy:  python3 Tools/generate_levels.py
Muốn thêm màn: sửa danh sách bên dưới rồi chạy lại (hoặc sửa trực tiếp file JSON).

Quy ước đoạn hình:
  poly(x0, y0, x1, y1, ...)                 đường gấp khúc
  arc(cx, cy, rx, ry, start, end)           cung ellipse (độ; end < start = theo chiều kim đồng hồ)
  circle(cx, cy, r, start=90, ccw=True)     hình tròn trọn vòng bắt đầu ở góc start
  bez(x0, y0, x1, y1, x2, y2[, x3, y3])     Bézier bậc 2 / bậc 3
Mỗi nét = stroke("gợi ý", đoạn1, đoạn2, ...) — các đoạn nối liền nhau thành MỘT nét.
"""
import json
import math
import os

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Levels")


def r2(v):
    return round(float(v), 3)


def poly(*xy):
    return {"type": "polyline", "points": [r2(v) for v in xy]}


def arc(cx, cy, rx, ry, start, end):
    return {"type": "arc", "cx": r2(cx), "cy": r2(cy), "rx": r2(rx), "ry": r2(ry), "start": r2(start), "end": r2(end)}


def circle(cx, cy, r, start=90, ccw=True):
    return arc(cx, cy, r, r, start, start + (360 if ccw else -360))


def ellipse(cx, cy, rx, ry, start=90, ccw=True):
    return arc(cx, cy, rx, ry, start, start + (360 if ccw else -360))


def bez(*xy):
    assert len(xy) in (6, 8)
    return {"type": "bezier", "points": [r2(v) for v in xy]}


def stroke(hint, *segments):
    return {"hint": hint, "segments": list(segments)}


def spiral(cx, cy, r0, r1, turns, n=60):
    """Đường xoắn ốc từ ngoài (r0) vào trong (r1), ngược chiều kim đồng hồ."""
    pts = []
    for i in range(n + 1):
        t = i / n
        a = math.pi / 2 + t * turns * 2 * math.pi
        r = r0 + (r1 - r0) * t
        pts += [cx + r * math.cos(a), cy + r * math.sin(a)]
    return poly(*pts)


def flower_outline(cx, cy, r, amp, petals, n=120):
    """Viền bông hoa: r(θ) = r + amp·cos(petals·θ), bắt đầu ở trên cùng."""
    pts = []
    for i in range(n + 1):
        a = math.pi / 2 + i / n * 2 * math.pi
        rr = r + amp * math.cos(petals * (a - math.pi / 2))
        pts += [cx + rr * math.cos(a), cy + rr * math.sin(a)]
    return poly(*pts)


def level(id_, name, strokes=None, source=None, type_="trace", target=None, difficulty=1, hint=None):
    d = {"id": id_, "name": name, "type": type_, "difficulty": difficulty}
    if source:
        d["source"] = source
    if target:
        d["target"] = target
    if hint:
        d["hint"] = hint
    if strokes:
        d["strokes"] = strokes
    return d


def theme(id_, name, color, icon, order, levels, sticker=None):
    t = {"id": id_, "name": name, "color": color, "icon": icon, "order": order, "levels": levels}
    if sticker:
        t["sticker"] = sticker
    return t


# ---------------------------------------------------------------- 1. Chữ cái in hoa

def upper_theme():
    levels = []
    for i, c in enumerate("ABCDEFGHIJKLMNOPQRSTUVWXYZ"):
        diff = 1 if c in "ILTHEFVXZ" else (3 if c in "BGKMQRSW" else 2)
        levels.append(level(f"upper_{c}", f"Chữ {c}", source=f"glyph:U:{c}", difficulty=diff,
                            hint=f"Tô theo từng nét để viết chữ {c}"))
    for c in "ABEHM":
        levels.append(level(f"upper_free_{c}", f"Tự viết chữ {c}", type_="free", target=f"U:{c}", difficulty=3,
                            hint=f"Không có nét mẫu — bé tự viết chữ {c} nhé!"))
    return theme("upper", "Chữ cái in hoa", "#FF5A6E", "glyph:U:A", 1, levels, sticker="cat")


# ---------------------------------------------------------------- 2. Chữ cái tiếng Việt

VN = ["a", "ă", "â", "b", "c", "d", "đ", "e", "ê", "g", "h", "i", "k", "l", "m", "n",
      "o", "ô", "ơ", "p", "q", "r", "s", "t", "u", "ư", "v", "x", "y"]


def vietnamese_theme():
    levels = []
    for c in VN:
        diff = 1 if c in "ilcoxv" else (3 if c in "ăâđêôơưgmkqy" else 2)
        levels.append(level(f"vn_{c}", f"Chữ {c}", source=f"glyph:L:{c}", difficulty=diff,
                            hint=f"Tô theo từng nét để viết chữ {c}"))
    for c in ["ă", "â", "đ", "ô", "ư"]:
        levels.append(level(f"vn_free_{c}", f"Tự viết chữ {c}", type_="free", target=f"L:{c}", difficulty=3,
                            hint=f"Bé tự viết chữ {c} (nhớ viết cả dấu) nhé!"))
    return theme("vietnamese", "Chữ cái tiếng Việt", "#FF9A2E", "glyph:L:ă", 2, levels, sticker="chick")


# ---------------------------------------------------------------- 3. Chữ số

def digits_theme():
    levels = []
    for d in "0123456789":
        diff = 1 if d in "017" else (3 if d in "2358" else 2)
        levels.append(level(f"digit_{d}", f"Số {d}", source=f"glyph:D:{d}", difficulty=diff,
                            hint=f"Tô theo từng nét để viết số {d}"))
    for d in "258":
        levels.append(level(f"digit_free_{d}", f"Tự viết số {d}", type_="free", target=f"D:{d}", difficulty=3,
                            hint=f"Bé tự viết số {d} nhé!"))
    return theme("digits", "Chữ số", "#FFC928", "glyph:D:5", 3, levels, sticker="rabbit")


# ---------------------------------------------------------------- 4. Hình học

def shapes_theme():
    items = [("line", "Đường thẳng", 1), ("circle", "Hình tròn", 1), ("square", "Hình vuông", 1),
             ("triangle", "Tam giác", 1), ("rectangle", "Hình chữ nhật", 2), ("diamond", "Hình thoi", 2),
             ("star", "Ngôi sao", 3), ("heart", "Trái tim", 2), ("hexagon", "Lục giác", 2),
             ("crescent", "Trăng khuyết", 3)]
    levels = [level(f"shape_{k}", n, source=f"shape:S:{k}", difficulty=d, hint=f"Tô theo nét để vẽ {n.lower()}")
              for k, n, d in items]
    return theme("shapes", "Hình học", "#5BD96A", "shape:S:star", 4, levels, sticker="turtle")


# ---------------------------------------------------------------- 5. Con vật

def animals_theme():
    L = []
    L.append(level("animal_fish", "Con cá", [
        stroke("Vẽ thân cá", bez(3, 0, 0.5, 2.6, -1.8, 0), bez(-1.8, 0, 0.5, -2.6, 3, 0)),
        stroke("Vẽ đuôi cá", poly(-1.8, 0, -3.4, 1.4, -3.4, -1.4, -1.8, 0)),
        stroke("Vẽ mắt cá", circle(1.7, 0.45, 0.3)),
    ], difficulty=1))
    L.append(level("animal_cat", "Con mèo", [
        stroke("Vẽ đầu mèo", circle(0, 0, 2.0)),
        stroke("Vẽ tai trái", poly(-1.75, 0.95, -1.5, 2.9, -0.55, 1.9)),
        stroke("Vẽ tai phải", poly(0.55, 1.9, 1.5, 2.9, 1.75, 0.95)),
        stroke("Vẽ mắt trái", circle(-0.75, 0.4, 0.25)),
        stroke("Vẽ mắt phải", circle(0.75, 0.4, 0.25)),
        stroke("Vẽ mũi và miệng", poly(-0.6, -0.55, -0.3, -0.85, 0, -0.55, 0.3, -0.85, 0.6, -0.55)),
    ], difficulty=2))
    L.append(level("animal_chick", "Gà con", [
        stroke("Vẽ thân gà", circle(-0.3, -0.7, 1.9)),
        stroke("Vẽ đầu gà", circle(1.2, 1.5, 1.0)),
        stroke("Vẽ mỏ", poly(2.15, 1.75, 2.85, 1.45, 2.15, 1.15)),
        stroke("Vẽ mắt", circle(1.45, 1.75, 0.16)),
        stroke("Vẽ chân trái", poly(-0.9, -2.55, -0.9, -3.3, -1.3, -3.5)),
        stroke("Vẽ chân phải", poly(0.3, -2.55, 0.3, -3.3, -0.1, -3.5)),
    ], difficulty=2))
    L.append(level("animal_rabbit", "Con thỏ", [
        stroke("Vẽ đầu thỏ", circle(0, -0.6, 1.7)),
        stroke("Vẽ tai trái", ellipse(-0.7, 2.0, 0.42, 1.25)),
        stroke("Vẽ tai phải", ellipse(0.7, 2.0, 0.42, 1.25)),
        stroke("Vẽ mắt trái", circle(-0.6, -0.3, 0.2)),
        stroke("Vẽ mắt phải", circle(0.6, -0.3, 0.2)),
        stroke("Vẽ mũi", circle(0, -1.0, 0.18)),
    ], difficulty=2))
    L.append(level("animal_turtle", "Con rùa", [
        stroke("Vẽ mai rùa", arc(0, -0.5, 2.6, 2.1, 180, 0), poly(2.6, -0.5, -2.6, -0.5)),
        stroke("Vẽ đầu rùa", circle(3.3, -0.1, 0.7)),
        stroke("Vẽ chân trước", poly(0.9, -0.5, 1.0, -1.5, 1.8, -1.5, 1.7, -0.5)),
        stroke("Vẽ chân sau", poly(-1.7, -0.5, -1.8, -1.5, -1.0, -1.5, -0.9, -0.5)),
        stroke("Vẽ đuôi", poly(-2.6, -0.3, -3.3, -0.7)),
    ], difficulty=2))
    L.append(level("animal_snail", "Ốc sên", [
        stroke("Vẽ vỏ ốc (xoắn ốc)", spiral(-0.4, 0.4, 2.0, 0.3, 2.0)),
        stroke("Vẽ thân ốc", poly(-3.0, -1.7, 2.6, -1.7, 3.1, -0.4, 2.4, -0.2, 1.6, -1.2)),
        stroke("Vẽ râu", poly(2.7, -0.3, 2.9, 1.0, 3.3, 1.2)),
    ], difficulty=3))
    L.append(level("animal_butterfly", "Con bướm", [
        stroke("Vẽ thân bướm", ellipse(0, 0, 0.28, 1.7)),
        stroke("Vẽ cánh trái trên", bez(-0.2, 0.4, -1.2, 3.2, -3.6, 2.6, -2.8, 0.6), bez(-2.8, 0.6, -2.2, 0.1, -1.0, 0.0, -0.2, 0.4)),
        stroke("Vẽ cánh phải trên", bez(0.2, 0.4, 1.2, 3.2, 3.6, 2.6, 2.8, 0.6), bez(2.8, 0.6, 2.2, 0.1, 1.0, 0.0, 0.2, 0.4)),
        stroke("Vẽ cánh trái dưới", bez(-0.2, -0.3, -1.0, -0.3, -2.6, -0.8, -2.0, -2.0), bez(-2.0, -2.0, -1.4, -2.8, -0.5, -1.8, -0.2, -0.3)),
        stroke("Vẽ cánh phải dưới", bez(0.2, -0.3, 1.0, -0.3, 2.6, -0.8, 2.0, -2.0), bez(2.0, -2.0, 1.4, -2.8, 0.5, -1.8, 0.2, -0.3)),
        stroke("Vẽ râu", poly(-0.7, 2.8, 0, 1.6, 0.7, 2.8)),
    ], difficulty=3))
    L.append(level("animal_bird", "Con chim", [
        stroke("Vẽ thân chim", bez(1.5, 0.6, 0, 1.4, -2.2, 0.6, -2.6, -0.2), bez(-2.6, -0.2, -1.0, -1.6, 1.0, -1.2, 1.5, 0.6)),
        stroke("Vẽ đầu chim", circle(2.0, 1.1, 0.75)),
        stroke("Vẽ mỏ", poly(2.7, 1.35, 3.4, 1.05, 2.7, 0.85)),
        stroke("Vẽ cánh", bez(-1.2, 0.3, -0.6, 2.2, 0.6, 1.6, 0.6, 0.1)),
        stroke("Vẽ đuôi", poly(-2.5, -0.1, -3.4, 0.7, -3.2, -0.9, -2.5, -0.3)),
    ], difficulty=2))
    L.append(level("animal_crab", "Con cua", [
        stroke("Vẽ mai cua", ellipse(0, -0.5, 2.1, 1.3)),
        stroke("Vẽ càng trái", poly(-1.7, 0.3, -2.6, 1.4), arc(-2.8, 1.9, 0.55, 0.55, 300, 30)),
        stroke("Vẽ càng phải", poly(1.7, 0.3, 2.6, 1.4), arc(2.8, 1.9, 0.55, 0.55, 240, 150)),
        stroke("Vẽ chân trái", poly(-1.9, -0.8, -3.0, -1.2, -1.8, -1.2, -2.8, -1.9, -1.4, -1.6, -2.1, -2.5)),
        stroke("Vẽ chân phải", poly(1.9, -0.8, 3.0, -1.2, 1.8, -1.2, 2.8, -1.9, 1.4, -1.6, 2.1, -2.5)),
        stroke("Vẽ mắt trái", poly(-0.6, 0.75, -0.6, 1.4), circle(-0.6, 1.65, 0.25, start=270)),
        stroke("Vẽ mắt phải", poly(0.6, 0.75, 0.6, 1.4), circle(0.6, 1.65, 0.25, start=270)),
    ], difficulty=3))
    L.append(level("animal_caterpillar", "Con sâu", [
        stroke("Vẽ đầu sâu", circle(2.6, 0.4, 0.9)),
        stroke("Vẽ đốt thân 1", circle(1.1, -0.3, 0.8)),
        stroke("Vẽ đốt thân 2", circle(-0.4, -0.5, 0.8)),
        stroke("Vẽ đốt thân 3", circle(-1.9, -0.3, 0.8)),
        stroke("Vẽ râu", poly(2.2, 1.2, 1.9, 2.1), poly(1.9, 2.1, 2.6, 1.6, 3.0, 1.3, 3.4, 2.1)),
    ], difficulty=1))
    return theme("animals", "Con vật", "#4FB3FF", "level:animal_fish", 5, L, sticker="butterfly")


# ---------------------------------------------------------------- 6. Đồ vật & thiên nhiên

def objects_theme():
    L = []
    L.append(level("obj_house", "Ngôi nhà", [
        stroke("Vẽ thân nhà", poly(-2.2, 0.6, -2.2, -2.6, 2.2, -2.6, 2.2, 0.6)),
        stroke("Vẽ mái nhà", poly(-2.8, 0.6, 0, 3.0, 2.8, 0.6, -2.8, 0.6)),
        stroke("Vẽ cửa ra vào", poly(-0.6, -2.6, -0.6, -0.9, 0.6, -0.9, 0.6, -2.6)),
        stroke("Vẽ cửa sổ", poly(1.0, -0.2, 1.8, -0.2, 1.8, -0.9, 1.0, -0.9, 1.0, -0.2)),
    ], difficulty=1))
    L.append(level("obj_tree", "Cái cây", [
        stroke("Vẽ thân cây", poly(-0.45, -3.0, -0.45, -0.6), poly(-0.45, -0.6, 0.45, -0.6, 0.45, -3.0)),
        stroke("Vẽ tán lá", arc(-1.3, 0.4, 1.1, 1.1, 250, 100), arc(0, 1.6, 1.2, 1.2, 160, 20),
               arc(1.3, 0.4, 1.1, 1.1, 80, -70), poly(1.68, -0.63, -1.68, -0.63)),
    ], difficulty=2))
    L.append(level("obj_sun", "Mặt trời", [
        stroke("Vẽ mặt trời", circle(0, 0, 1.6)),
        stroke("Vẽ tia nắng trên", poly(0, 2.1, 0, 3.0)),
        stroke("Vẽ tia nắng phải", poly(2.1, 0, 3.0, 0)),
        stroke("Vẽ tia nắng dưới", poly(0, -2.1, 0, -3.0)),
        stroke("Vẽ tia nắng trái", poly(-2.1, 0, -3.0, 0)),
    ], difficulty=1))
    L.append(level("obj_car", "Ô tô", [
        stroke("Vẽ thân xe", poly(-3.2, -1.0, -3.2, 0.2, -1.8, 0.4, -1.0, 1.6, 1.2, 1.6, 2.0, 0.4, 3.2, 0.2, 3.2, -1.0, -3.2, -1.0)),
        stroke("Vẽ bánh trước", circle(1.9, -1.1, 0.7)),
        stroke("Vẽ bánh sau", circle(-1.9, -1.1, 0.7)),
        stroke("Vẽ cửa sổ", poly(-0.8, 0.5, -0.4, 1.2, 0.9, 1.2, 1.3, 0.5, -0.8, 0.5)),
    ], difficulty=2))
    L.append(level("obj_boat", "Con thuyền", [
        stroke("Vẽ thân thuyền", poly(-3.0, -0.8, 3.0, -0.8, 2.0, -2.2, -2.0, -2.2, -3.0, -0.8)),
        stroke("Vẽ cột buồm", poly(0, -0.8, 0, 3.0)),
        stroke("Vẽ cánh buồm", poly(0.2, 2.8, 2.4, -0.4, 0.2, -0.4)),
    ], difficulty=1))
    L.append(level("obj_flower", "Bông hoa", [
        stroke("Vẽ nhụy hoa", circle(0, 1.0, 0.55)),
        stroke("Vẽ cánh hoa", flower_outline(0, 1.0, 1.35, 0.45, 5)),
        stroke("Vẽ cuống hoa", poly(0, 0.1, 0, -3.2)),
        stroke("Vẽ lá", bez(0, -2.2, 0.8, -1.4, 1.8, -1.6, 1.9, -1.9), bez(1.9, -1.9, 1.4, -2.4, 0.6, -2.5, 0, -2.2)),
    ], difficulty=2))
    L.append(level("obj_apple", "Quả táo", [
        stroke("Vẽ quả táo", bez(0, 1.2, -1.0, 2.0, -2.6, 1.4, -2.2, -0.6), bez(-2.2, -0.6, -1.8, -2.6, -0.6, -2.6, 0, -2.0),
               bez(0, -2.0, 0.6, -2.6, 1.8, -2.6, 2.2, -0.6), bez(2.2, -0.6, 2.6, 1.4, 1.0, 2.0, 0, 1.2)),
        stroke("Vẽ cuống", poly(0, 1.2, 0.3, 2.4)),
        stroke("Vẽ lá", bez(0.35, 2.0, 0.9, 2.8, 1.6, 2.6, 1.8, 2.2), bez(1.8, 2.2, 1.2, 1.8, 0.7, 1.8, 0.35, 2.0)),
    ], difficulty=2))
    L.append(level("obj_umbrella", "Cái ô", [
        stroke("Vẽ tán ô", arc(0, 0, 3.0, 2.4, 180, 0), arc(2.0, 0, 1.0, 0.5, 0, -180),
               arc(0, 0, 1.0, 0.5, 0, -180), arc(-2.0, 0, 1.0, 0.5, 0, -180)),
        stroke("Vẽ cán ô", poly(0, 0, 0, -2.4), arc(-0.45, -2.4, 0.45, 0.45, 0, -180)),
    ], difficulty=2))
    L.append(level("obj_night", "Ngôi sao trên trời", [
        stroke("Vẽ ngôi sao", poly(*[v for i in range(11) for v in (
            -1.2 + (1.7 if i % 2 == 0 else 0.7) * math.cos(math.pi / 2 - i * math.pi / 5),
            0.3 + (1.7 if i % 2 == 0 else 0.7) * math.sin(math.pi / 2 - i * math.pi / 5))])),
        stroke("Vẽ trăng khuyết", arc(2.3, 0.6, 1.4, 1.4, 60, 300), arc(3.28, 0.6, 1.23, 1.23, 257, 103)),
        stroke("Vẽ ngôi sao nhỏ", poly(*[v for i in range(11) for v in (
            1.6 + (0.75 if i % 2 == 0 else 0.3) * math.cos(math.pi / 2 - i * math.pi / 5),
            -2.0 + (0.75 if i % 2 == 0 else 0.3) * math.sin(math.pi / 2 - i * math.pi / 5))])),
    ], difficulty=3))
    L.append(level("obj_rainbow", "Cầu vồng", [
        stroke("Vẽ vòng ngoài", arc(0, -1.5, 3.4, 3.4, 180, 0)),
        stroke("Vẽ vòng giữa", arc(0, -1.5, 2.6, 2.6, 180, 0)),
        stroke("Vẽ vòng trong", arc(0, -1.5, 1.8, 1.8, 180, 0)),
    ], difficulty=1))
    return theme("objects", "Đồ vật & thiên nhiên", "#A77BFF", "level:obj_house", 6, L, sticker="fish")


def main():
    os.makedirs(OUT, exist_ok=True)
    themes = [upper_theme(), vietnamese_theme(), digits_theme(), shapes_theme(), animals_theme(), objects_theme()]
    ids = set()
    total = 0
    for i, t in enumerate(themes, 1):
        for lv in t["levels"]:
            assert lv["id"] not in ids, lv["id"]
            ids.add(lv["id"])
        total += len(t["levels"])
        path = os.path.join(OUT, f"{i:02d}_{t['id']}.json")
        with open(path, "w", encoding="utf-8") as f:
            json.dump(t, f, ensure_ascii=False, indent=1)
        print(f"{path}: {len(t['levels'])} màn")
    print(f"Tổng: {len(themes)} chủ đề, {total} màn")


if __name__ == "__main__":
    main()
