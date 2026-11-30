"""
Dựng tập dữ liệu ảnh 28x28 từ nét vẽ (rasterize song song nhiều tiến trình, lưu cache .npz).

- Mỗi category: per_class bức vẽ đầu tiên → chia train/val/test = 80/10/10 theo bức vẽ (không rò rỉ).
- Train: mỗi bức vẽ sinh 4 mẫu: (1) đủ nét + augmentation, (2) DANG DỞ (giữ 30–100% số nét) + augmentation
  (để model đoán được ngay khi bé đang vẽ), (3)(4) như (1)(2) nhưng thêm nhiễu "vẽ bằng tay trên không"
  (handnoise.simulate: rung, móc đầu/cuối nét, đứt nét, chấm lạc). Mọi mẫu train qua cleaning.clean — app cũng
  làm sạch nét (StrokeCleaner) trước khi đưa vào CNN.
- Augmentation nhẹ trên nét (trước khi rasterize): xoay ±12°, co giãn từng trục 0.85–1.15, nghiêng ±0.15.
- Val/Test: bản đủ nét và bản dang dở (tỉ lệ cố định theo seed) để báo cáo riêng.
"""
import math
import os
import random
from multiprocessing import Pool

import numpy as np

from . import cleaning, data, handnoise, rasterizer


def augment(strokes, rnd):
    a = math.radians(rnd.uniform(-12, 12))
    sx, sy = rnd.uniform(0.85, 1.15), rnd.uniform(0.85, 1.15)
    sh = rnd.uniform(-0.15, 0.15)
    ca, sa = math.cos(a), math.sin(a)
    out = []
    for xs, ys in strokes:
        nx, ny = [], []
        for x, y in zip(xs, ys):
            x2, y2 = x * sx + sh * y, y * sy
            nx.append(x2 * ca - y2 * sa)
            ny.append(x2 * sa + y2 * ca)
        out.append((nx, ny))
    return out


def _to_u8(strokes):
    return (rasterizer.rasterize(strokes) * 255.0 + 0.5).astype(np.uint8)


def _job(args):
    drawing, label, seed, mode = args
    rnd = random.Random(seed)
    strokes = [(s[0], s[1]) for s in drawing]
    if mode == "train_full":
        s = cleaning.clean(augment(strokes, rnd))
    elif mode == "train_partial":
        s = cleaning.clean(augment(rasterizer.truncate(strokes, rnd.uniform(0.3, 1.0)), rnd))
    elif mode == "train_hand":
        s = cleaning.clean(handnoise.simulate(augment(strokes, rnd), rnd, rnd.uniform(0.5, 1.4)))
    elif mode == "train_hand_partial":
        s = cleaning.clean(handnoise.simulate(augment(rasterizer.truncate(strokes, rnd.uniform(0.3, 1.0)), rnd), rnd))
    elif mode == "eval_partial":
        s = rasterizer.truncate(strokes, rnd.uniform(0.3, 0.8))
    else:
        s = strokes
    return _to_u8(s), label


def build(data_dir, per_class, out_path, categories=None, workers=None, log=print):
    cats = categories or data.load_categories()
    jobs = {"train": [], "val": [], "test": [], "val_partial": [], "test_partial": []}
    for ci, c in enumerate(cats):
        drawings = data.read_drawings(data_dir, c["id"], per_class)
        n = len(drawings)
        n_tr, n_va = int(n * 0.8), int(n * 0.1)
        for i, d in enumerate(drawings):
            seed = ci * 1_000_003 + i
            if i < n_tr:
                jobs["train"] += [(d, ci, seed, "train_full"), (d, ci, seed + 7, "train_partial"),
                                  (d, ci, seed + 13, "train_hand"), (d, ci, seed + 19, "train_hand_partial")]
            elif i < n_tr + n_va:
                jobs["val"].append((d, ci, seed, "eval_full"))
                jobs["val_partial"].append((d, ci, seed, "eval_partial"))
            else:
                jobs["test"].append((d, ci, seed, "eval_full"))
                jobs["test_partial"].append((d, ci, seed, "eval_partial"))
    arrays = {}
    with Pool(workers or os.cpu_count()) as pool:
        for split, js in jobs.items():
            res = pool.map(_job, js, chunksize=256)
            arrays[f"x_{split}"] = np.stack([r[0] for r in res]) if res else np.zeros((0, 28, 28), np.uint8)
            arrays[f"y_{split}"] = np.array([r[1] for r in res], dtype=np.int64)
            log(f"[dataset] {split}: {len(res)} ảnh")
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    np.savez_compressed(out_path, **arrays)
    return arrays
