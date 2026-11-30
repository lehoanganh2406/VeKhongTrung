"""
Đo độ chính xác CNN với nét "vẽ bằng tay" (handnoise.simulate) trên tập TEST (bức vẽ 90–100% của per_class mỗi đề):
  clean          nét gốc Quick, Draw!
  clean+cleaned  nét gốc qua cleaning.clean (bước làm sạch không được làm hỏng nét tốt)
  hand           nét giả lập bàn tay
  hand+cleaned   nét giả lập bàn tay qua cleaning.clean (như app làm)
Chạy: python -m quickdraw_ml.evaluate_hand [--per-test 100] [--out output]
"""
import argparse
import json
import os
import random

import numpy as np
import torch

from . import cleaning, data, handnoise, rasterizer
from .export import load_model

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def _img(strokes):
    return rasterizer.rasterize(strokes).astype(np.float32)


def run(out_dir, per_class=4000, per_test=100, log=print):
    cats = data.load_categories()
    model = load_model(out_dir, len(cats))
    conds = {"clean": [], "clean+cleaned": [], "hand": [], "hand+cleaned": []}
    ys = []
    for ci, c in enumerate(cats):
        ds = data.read_drawings(os.path.join(HERE, "data"), c["id"], per_class)
        test = ds[int(len(ds) * 0.9):][:per_test]
        for i, d in enumerate(test):
            rnd = random.Random(ci * 7919 + i)
            s = [(st[0], st[1]) for st in d]
            h = handnoise.simulate(s, rnd)
            conds["clean"].append(_img(s))
            conds["clean+cleaned"].append(_img(cleaning.clean(s)))
            conds["hand"].append(_img(h))
            conds["hand+cleaned"].append(_img(cleaning.clean(h)))
            ys.append(ci)
    y = np.array(ys)
    res = {}
    with torch.no_grad():
        for k, imgs in conds.items():
            x = torch.from_numpy(np.stack(imgs)).unsqueeze(1)
            p = torch.cat([model(x[i:i + 2048]) for i in range(0, len(x), 2048)])
            top = p.topk(3, dim=1).indices.numpy()
            res[k] = {"top1": float((top[:, 0] == y).mean()), "top3": float((top == y[:, None]).any(1).mean())}
            log(f"[hand-eval] {k:14s} top1={res[k]['top1']:.3f} top3={res[k]['top3']:.3f}")
    res["samples"] = int(len(y))
    with open(os.path.join(out_dir, "hand_metrics.json"), "w") as f:
        json.dump(res, f, indent=1)
    return res


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--per-test", type=int, default=100)
    ap.add_argument("--out", default=os.path.join(HERE, "output"))
    a = ap.parse_args()
    run(a.out, per_test=a.per_test)
