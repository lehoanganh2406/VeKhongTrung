"""Đánh giá trên tập test: top-1/top-3 (đủ nét và dang dở), độ chính xác từng lớp, ma trận nhầm lẫn PNG."""
import json
import os

import numpy as np
import torch


def predict(model, x, batch=2048):
    model.eval()
    probs = []
    with torch.no_grad():
        for i in range(0, len(x), batch):
            xb = torch.from_numpy(x[i:i + batch]).float().div_(255.0).unsqueeze(1)
            probs.append(torch.softmax(model(xb), dim=1).numpy())
    return np.concatenate(probs) if probs else np.zeros((0, 0))


def topk_acc(probs, y, k):
    top = np.argsort(-probs, axis=1)[:, :k]
    return float((top == y[:, None]).any(axis=1).mean())


def evaluate(model, arrays, categories, out_dir, params=None, log=print):
    p = predict(model, arrays["x_test"])
    pp = predict(model, arrays["x_test_partial"])
    y, yp = arrays["y_test"], arrays["y_test_partial"]
    n = len(categories)
    conf = np.zeros((n, n), dtype=np.int64)
    for t, q in zip(y, p.argmax(1)):
        conf[t, q] += 1
    per_class = {categories[i]["id"]: float(conf[i, i] / max(1, conf[i].sum())) for i in range(n)}
    metrics = {
        "num_classes": n, "params": params,
        "test_samples": int(len(y)),
        "top1": topk_acc(p, y, 1), "top3": topk_acc(p, y, 3),
        "partial_top1": topk_acc(pp, yp, 1), "partial_top3": topk_acc(pp, yp, 3),
        "per_class_top1": per_class,
        "most_confused": _most_confused(conf, categories),
    }
    with open(os.path.join(out_dir, "metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, ensure_ascii=False, indent=1)
    _plot(conf, categories, os.path.join(out_dir, "confusion_matrix.png"))
    log(f"[evaluate] top1={metrics['top1']:.3f} top3={metrics['top3']:.3f} "
        f"dang dở: top1={metrics['partial_top1']:.3f} top3={metrics['partial_top3']:.3f}")
    return metrics


def _most_confused(conf, cats, k=10):
    pairs = []
    for i in range(len(cats)):
        for j in range(len(cats)):
            if i != j and conf[i, j] > 0:
                pairs.append((int(conf[i, j]), cats[i]["en"], cats[j]["en"]))
    pairs.sort(reverse=True)
    return [{"true": a, "pred": b, "count": c} for c, a, b in pairs[:k]]


def _plot(conf, cats, path):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    norm = conf / np.maximum(1, conf.sum(axis=1, keepdims=True))
    fig, ax = plt.subplots(figsize=(13, 11))
    im = ax.imshow(norm, cmap="Blues", vmin=0, vmax=1)
    labels = [c["en"] for c in cats]
    ax.set_xticks(range(len(cats)))
    ax.set_yticks(range(len(cats)))
    ax.set_xticklabels(labels, rotation=90, fontsize=8)
    ax.set_yticklabels(labels, fontsize=8)
    ax.set_xlabel("Dự đoán")
    ax.set_ylabel("Thực tế")
    ax.set_title("Ma trận nhầm lẫn (chuẩn hóa theo hàng) — tập test")
    fig.colorbar(im, ax=ax, fraction=0.046)
    fig.tight_layout()
    fig.savefig(path, dpi=110)
    plt.close(fig)
