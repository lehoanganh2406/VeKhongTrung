"""Huấn luyện SketchCNN (Adam + cosine LR), lưu checkpoint tốt nhất theo val accuracy và lịch sử train."""
import json
import os
import time

import numpy as np
import torch
from torch import nn
from torch.utils.data import DataLoader, TensorDataset

from .model import SketchCNN


def pick_device():
    if torch.cuda.is_available():
        return torch.device("cuda")
    if getattr(torch.backends, "mps", None) and torch.backends.mps.is_available():
        return torch.device("mps")
    return torch.device("cpu")


def _loader(x, y, batch, shuffle):
    xt = torch.from_numpy(x).float().div_(255.0).unsqueeze(1)
    yt = torch.from_numpy(y)
    return DataLoader(TensorDataset(xt, yt), batch_size=batch, shuffle=shuffle)


def accuracy(model, loader, device, topk=(1, 3)):
    model.eval()
    correct = {k: 0 for k in topk}
    total = 0
    with torch.no_grad():
        for xb, yb in loader:
            out = model(xb.to(device))
            top = out.topk(max(topk), dim=1).indices.cpu()
            for k in topk:
                correct[k] += (top[:, :k] == yb.unsqueeze(1)).any(dim=1).sum().item()
            total += yb.numel()
    return {k: correct[k] / max(1, total) for k in topk}


def train(arrays, num_classes, out_dir, epochs=10, batch=256, lr=2e-3, log=print):
    device = pick_device()
    log(f"[train] thiết bị: {device}, train={len(arrays['y_train'])}, val={len(arrays['y_val'])}")
    torch.manual_seed(0)
    model = SketchCNN(num_classes).to(device)
    params = sum(p.numel() for p in model.parameters())
    tr = _loader(arrays["x_train"], arrays["y_train"], batch, True)
    va = _loader(arrays["x_val"], arrays["y_val"], 1024, False)
    vp = _loader(arrays["x_val_partial"], arrays["y_val_partial"], 1024, False)
    opt = torch.optim.Adam(model.parameters(), lr=lr, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=lr, total_steps=epochs * len(tr))
    loss_fn = nn.CrossEntropyLoss(label_smoothing=0.05)
    history, best = [], -1.0
    os.makedirs(out_dir, exist_ok=True)
    for ep in range(1, epochs + 1):
        model.train()
        t0, run, n = time.time(), 0.0, 0
        for xb, yb in tr:
            xb, yb = xb.to(device), yb.to(device)
            opt.zero_grad()
            loss = loss_fn(model(xb), yb)
            loss.backward()
            opt.step()
            sched.step()
            run += loss.item() * yb.numel()
            n += yb.numel()
        acc, accp = accuracy(model, va, device), accuracy(model, vp, device)
        rec = {"epoch": ep, "loss": run / n, "val_top1": acc[1], "val_top3": acc[3],
               "val_partial_top1": accp[1], "seconds": round(time.time() - t0, 1)}
        history.append(rec)
        log(f"[train] epoch {ep}/{epochs} loss={rec['loss']:.3f} val_top1={acc[1]:.3f} top3={acc[3]:.3f} "
            f"partial_top1={accp[1]:.3f} ({rec['seconds']}s)")
        if acc[1] > best:
            best = acc[1]
            torch.save(model.state_dict(), os.path.join(out_dir, "model.pt"))
    with open(os.path.join(out_dir, "history.json"), "w") as f:
        json.dump({"params": params, "device": str(device), "epochs": history}, f, indent=1)
    model.load_state_dict(torch.load(os.path.join(out_dir, "model.pt"), map_location=device))
    return model.cpu(), params
