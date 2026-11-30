"""Kiểm thử làm sạch nét (cleaning.py) + giả lập vẽ tay (handnoise.py)."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from quickdraw_ml import cleaning, golden, handnoise  # noqa: E402


def test_hook_removed():
    out = cleaning.clean([([5, 0, 50, 100, 96], [6, 0, 0, 0, -5])])
    xs, ys = out[0]
    assert abs(ys[0]) < 1.5 and abs(ys[-1]) < 1.5


def test_broken_merged_and_stray_dropped():
    assert len(cleaning.clean([([0, 40], [0, 0]), ([41, 100], [0, 0])])) == 1
    assert len(cleaning.clean([([0, 100, 100], [0, 0, 100]), ([50, 50.4], [50, 50])])) == 1
    assert len(cleaning.clean([([50, 50], [0, 100]), ([0, 100], [50, 50])])) == 2


def test_clean_is_close_to_original_shape():
    sq = [([0, 100, 100, 0, 0], [0, 0, 100, 100, 0])]
    xs, ys = cleaning.clean(sq)[0]
    for x, y in zip(xs, ys):   # mọi điểm vẫn nằm sát cạnh hình vuông
        assert min(abs(x), abs(x - 100), abs(y), abs(y - 100)) < 2.5


def test_handnoise_deterministic():
    s = [([0, 100, 100], [0, 0, 100])]
    a = handnoise.simulate(s, random.Random(3))
    b = handnoise.simulate(s, random.Random(3))
    assert a == b and len(a) >= 1


def test_golden_file_matches():
    path = golden.CLEANING
    items, cur = [], None
    for line in open(path):
        p = line.split()
        if not p or p[0].startswith("#"):
            continue
        if p[0] == "drawing":
            cur = {"in": [], "out": []}
        elif p[0] in ("stroke", "clean"):
            v = list(map(float, p[1:]))
            cur["in" if p[0] == "stroke" else "out"].append((v[0::2], v[1::2]))
        elif p[0] == "end":
            items.append(cur)
    assert len(items) >= 10
    for it in items:
        got = cleaning.clean(it["in"])
        assert len(got) == len(it["out"])
        for (gx, gy), (ex, ey) in zip(got, it["out"]):
            assert len(gx) == len(ex)
            assert all(math.isclose(a, b, abs_tol=1e-9) for a, b in zip(gx + gy, ex + ey))
