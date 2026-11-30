"""
Sinh file golden cho rasterizer: vài bức vẽ mẫu + ảnh 28x28 kết quả (6 chữ số thập phân).
Bản C# (DrawingRasterizer) và ai-service phải tái tạo đúng các ảnh này (sai số ≤ 1e-5).
Định dạng văn bản đơn giản (để C# đọc không cần thư viện JSON):
  drawing <tên>
  stroke x0 y0 x1 y1 ...        (một dòng mỗi nét, tọa độ ảnh: y hướng xuống)
  pixels v0 v1 ... v783          (hàng 0 = trên cùng)
  end
"""
import os

from . import data, rasterizer

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GOLDEN = os.path.join(HERE, "golden", "rasterizer_golden.txt")


def samples(data_dir=None):
    s = [
        ("dot", [([10], [10])]),
        ("hline", [([0, 100], [50, 50])]),
        ("tall_vline", [([5, 5], [0, 300])]),
        ("square", [([0, 100, 100, 0, 0], [0, 0, 100, 100, 0])]),
        ("plus_two_strokes", [([50, 50], [0, 100]), ([0, 100], [50, 50])]),
        ("negative_floats", [([-3.5, 2.25, 7.75], [-10.0, 4.5, -1.25]), ([0.0], [0.0])]),
        ("triangle_wide", [([0, 255, 128, 0], [200, 200, 150, 200])]),
    ]
    if data_dir and os.path.exists(data.raw_path(data_dir, "cat")):
        for cid in ("cat", "house", "sun"):
            d = data.read_drawings(data_dir, cid, 1)[0]
            s.append((f"quickdraw_{cid}", [(st[0], st[1]) for st in d]))
    return s


def write(data_dir=None, path=GOLDEN, log=print):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w") as f:
        f.write(f"# AirDraw rasterizer golden: size={rasterizer.SIZE} pad={rasterizer.PAD} width={rasterizer.LINE_WIDTH}\n")
        for name, strokes in samples(data_dir):
            img = rasterizer.rasterize(strokes)
            f.write(f"drawing {name}\n")
            for xs, ys in strokes:
                f.write("stroke " + " ".join(f"{x!r} {y!r}" for x, y in zip(map(float, xs), map(float, ys))) + "\n")
            f.write("pixels " + " ".join(f"{v:.6f}" for v in img.reshape(-1)) + "\n")
            f.write("end\n")
    log(f"[golden] {path}")


def read(path=GOLDEN):
    out, cur = [], None
    with open(path) as f:
        for line in f:
            parts = line.split()
            if not parts or parts[0].startswith("#"):
                continue
            if parts[0] == "drawing":
                cur = {"name": parts[1], "strokes": [], "pixels": None}
            elif parts[0] == "stroke":
                v = list(map(float, parts[1:]))
                cur["strokes"].append((v[0::2], v[1::2]))
            elif parts[0] == "pixels":
                cur["pixels"] = list(map(float, parts[1:]))
            elif parts[0] == "end":
                out.append(cur)
    return out


REFERENCE = os.path.join(HERE, "golden", "model_reference.txt")


def write_model_reference(out_dir, path=REFERENCE, log=print):
    """Xác suất onnxruntime (OnnxScorer: làm sạch nét → raster) cho các bức vẽ golden — test Unity so kết quả Inference Engine với file này."""
    import json

    from .scoring import OnnxScorer
    labels = json.load(open(os.path.join(out_dir, "model_info.json")))["labels"]
    scorer = OnnxScorer(os.path.join(out_dir, "model.onnx"), labels)
    with open(path, "w") as f:
        f.write("# Xác suất (onnxruntime) cho từng bức vẽ trong rasterizer_golden.txt; thứ tự nhãn: "
                + " ".join(labels) + "\n")
        for it in read():
            p = scorer.probs(it["strokes"])
            f.write(f"probs {it['name']} " + " ".join(f"{v:.6f}" for v in p) + "\n")
    log(f"[golden] {path}")


CLEANING = os.path.join(HERE, "golden", "cleaning_golden.txt")


def cleaning_samples(data_dir=None):
    """Mẫu cho golden làm sạch nét: nét gốc + nét giả lập vẽ tay (handnoise, seed cố định) + vài ca đặc biệt."""
    import random
    from . import handnoise
    s = [
        ("hook_line", [([5, 0, 50, 100, 96], [6, 0, 0, 0, -5])]),
        ("broken_line", [([0, 40], [0, 0]), ([41, 100], [0, 0])]),
        ("stray_dot", [([0, 100, 100], [0, 0, 100]), ([50.0, 50.4], [50.0, 50.0])]),
        ("single_point", [([10], [10])]),
    ]
    base = [x for x in samples(data_dir) if x[0].startswith("quickdraw_")]
    for name, strokes in base:
        s.append((name, strokes))
        for k in range(2):
            s.append((f"{name}_hand{k}", handnoise.simulate(strokes, random.Random(100 + k))))
    return s


def write_cleaning(data_dir=None, path=CLEANING, log=print):
    from . import cleaning
    with open(path, "w") as f:
        f.write("# AirDraw cleaning golden: drawing / stroke (vào) / clean (ra) / end\n")
        for name, strokes in cleaning_samples(data_dir):
            f.write(f"drawing {name}\n")
            for xs, ys in strokes:
                f.write("stroke " + " ".join(f"{x!r} {y!r}" for x, y in zip(map(float, xs), map(float, ys))) + "\n")
            for xs, ys in cleaning.clean(strokes):
                f.write("clean " + " ".join(f"{x!r} {y!r}" for x, y in zip(xs, ys)) + "\n")
            f.write("end\n")
    log(f"[golden] {path}")
