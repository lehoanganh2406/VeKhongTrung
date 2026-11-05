"""Kiểm thử rasterizer: tính chất cơ bản + trùng khớp file golden (cùng file dùng cho test C#)."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from quickdraw_ml import golden, rasterizer  # noqa: E402


def test_empty_is_blank():
    assert rasterizer.rasterize([]).sum() == 0


def test_translation_and_scale_invariant():
    a = rasterizer.rasterize([([0, 10, 10], [0, 0, 20])])
    b = rasterizer.rasterize([([100, 150, 150], [40, 40, 140])])
    assert np.allclose(a, b, atol=1e-9)


def test_aspect_ratio_preserved_and_centered():
    img = rasterizer.rasterize([([0, 100], [50, 50])])   # đường ngang
    rows = np.where(img.max(axis=1) > 0)[0]
    cols = np.where(img.max(axis=0) > 0)[0]
    assert rows.max() - rows.min() <= 3          # mảnh theo chiều dọc
    assert cols.min() <= 2 and cols.max() >= 25  # kéo dài gần hết bề ngang
    assert abs((rows.min() + rows.max()) / 2 - 13.5) <= 1


def test_values_in_range():
    img = rasterizer.rasterize([([0, 255, 128, 0], [200, 200, 150, 200])])
    assert img.min() >= 0 and img.max() <= 1 and img.max() == 1


def test_truncate():
    s = [([0], [0])] * 10
    assert len(rasterizer.truncate(s, 0.3)) == 3
    assert len(rasterizer.truncate(s, 0.01)) == 1


def test_golden_matches():
    items = golden.read()
    assert len(items) >= 7
    for it in items:
        img = rasterizer.rasterize(it["strokes"]).reshape(-1)
        assert np.abs(img - np.array(it["pixels"])).max() < 1e-5, it["name"]
