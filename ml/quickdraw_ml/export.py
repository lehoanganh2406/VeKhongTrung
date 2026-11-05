"""Xuất ONNX (opset 15, đầu vào cố định [1,1,28,28] "input", đầu ra xác suất [1,C] "probs") + kiểm tra onnxruntime."""
import json
import os

import numpy as np
import torch

from . import rasterizer
from .model import SketchCNN, WithSoftmax

OPSET = 15


def export(model, categories, out_dir, log=print):
    wrapped = WithSoftmax(model).eval()
    dummy = torch.zeros(1, 1, rasterizer.SIZE, rasterizer.SIZE)
    path = os.path.join(out_dir, "model.onnx")
    torch.onnx.export(wrapped, dummy, path, input_names=["input"], output_names=["probs"],
                      opset_version=OPSET, do_constant_folding=True, dynamo=False)
    import onnx
    import onnxruntime as ort
    onnx.checker.check_model(onnx.load(path))
    sess = ort.InferenceSession(path, providers=["CPUExecutionProvider"])
    x = np.random.RandomState(0).rand(1, 1, 28, 28).astype(np.float32)
    ref = wrapped(torch.from_numpy(x)).detach().numpy()
    got = sess.run(["probs"], {"input": x})[0]
    diff = float(np.abs(ref - got).max())
    info = {"input": "input", "output": "probs", "shape": [1, 1, rasterizer.SIZE, rasterizer.SIZE],
            "opset": OPSET, "size": rasterizer.SIZE, "pad": rasterizer.PAD, "line_width": rasterizer.LINE_WIDTH,
            "pixel_range": "0..1 (1 = nét)", "labels": [c["id"] for c in categories],
            "max_abs_diff_torch_vs_onnxruntime": diff, "bytes": os.path.getsize(path)}
    with open(os.path.join(out_dir, "model_info.json"), "w") as f:
        json.dump(info, f, indent=1)
    log(f"[export] {path} ({info['bytes'] // 1024} KB), sai khác torch↔onnxruntime = {diff:.2e}")
    return path


def load_model(out_dir, num_classes):
    m = SketchCNN(num_classes)
    m.load_state_dict(torch.load(os.path.join(out_dir, "model.pt"), map_location="cpu"))
    return m.eval()
