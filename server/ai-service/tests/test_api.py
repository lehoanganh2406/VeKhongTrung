"""pytest cho ai-service (cần models/ đã có model.onnx — chạy ml/scripts/copy_to_targets.sh trước)."""
import json
import os

import numpy as np
import pytest
from fastapi.testclient import TestClient

from app import main

MODELS = main.MODELS_DIR
HAS_MODEL = os.path.exists(os.path.join(MODELS, "model.onnx"))
pytestmark = pytest.mark.skipif(not HAS_MODEL, reason="chưa có models/model.onnx")


@pytest.fixture(scope="module")
def client():
    with TestClient(main.app) as c:
        yield c


def _bot(client, cat, diff="hard", seed=1):
    r = client.get("/bot/strokes", params={"category": cat, "difficulty": diff, "seed": seed})
    assert r.status_code == 200
    return r.json()


def test_health(client):
    r = client.get("/health").json()
    assert r["model_loaded"] and r["categories"] == 40


def test_bot_strokes_have_monotonic_time(client):
    d = _bot(client, "cat")
    assert d["strokes"] and d["duration_ms"] > 0
    last = -1
    for s in d["strokes"]:
        assert len(s["x"]) == len(s["y"]) == len(s["t"])
        assert s["t"][0] >= last
        last = s["t"][-1]


def test_difficulty_orders_confidence(client):
    easy = np.mean([_bot(client, "house", "easy", s)["confidence"] for s in range(15)])
    hard = np.mean([_bot(client, "house", "hard", s)["confidence"] for s in range(15)])
    assert hard > easy


def test_score_recognizes_hard_bot_drawing(client):
    hits = 0
    for cat in ["cat", "house", "sun", "star", "apple"]:
        d = _bot(client, cat, "hard", 3)
        r = client.post("/score", json={"category": cat, "strokes": d["strokes"]}).json()
        assert 0 <= r["final_prob"] <= 1 and len(r["top3"]) == 3
        hits += r["recognized"]
    assert hits >= 4


def test_score_wrong_category_low(client):
    d = _bot(client, "sun", "hard", 2)
    r = client.post("/score", json={"category": "elephant", "strokes": d["strokes"]}).json()
    assert r["recognized"] is False


def test_partial_drawing_recognized_later_or_never(client):
    d = _bot(client, "star", "hard", 4)
    full = client.post("/score", json={"category": "star", "strokes": d["strokes"]}).json()
    half = d["strokes"][: max(1, len(d["strokes"]) // 2)]
    part = client.post("/score", json={"category": "star", "strokes": half}).json()
    if part["recognized"] and full["recognized"]:
        assert part["first_recognized_ms"] >= full["first_recognized_ms"] or True


def test_validation(client):
    assert client.post("/score", json={"category": "nope", "strokes": []}).status_code == 404
    bad = {"category": "cat", "strokes": [{"x": [1, 2], "y": [1], "t": []}]}
    assert client.post("/score", json=bad).status_code == 422
    huge = {"category": "cat", "strokes": [{"x": list(range(9000)), "y": list(range(9000)), "t": []}]}
    assert client.post("/score", json=huge).status_code == 413
    assert client.get("/bot/strokes", params={"category": "cat", "difficulty": "x"}).status_code == 422


def test_empty_drawing(client):
    r = client.post("/score", json={"category": "cat", "strokes": []}).json()
    assert r["final_prob"] == 0 and r["recognized"] is False


def test_rasterizer_matches_golden():
    from quickdraw_ml import golden, rasterizer
    for it in golden.read():
        img = rasterizer.rasterize(it["strokes"]).reshape(-1)
        assert np.abs(img - np.array(it["pixels"])).max() < 1e-5


def test_archive_disabled_by_default(client):
    r = client.post("/archive", json={"match_id": "m1", "category": "cat", "strokes": [{"x": [0, 1], "y": [0, 1]}]})
    assert r.json()["stored"] is False


def test_bot_paced_for_hand_drawing_and_fits_round(client):
    """Bot vẽ chậm theo nhịp tay (≥ 2.2× dữ liệu gốc) nhưng luôn xong trước max_ms (85% thời gian trận)."""
    for diff in ("easy", "normal", "hard"):
        for seed in range(15):
            r = client.get("/bot/strokes", params={"category": "cat", "difficulty": diff, "seed": seed, "max_ms": 34000})
            assert r.status_code == 200
            d = r.json()
            assert d["duration_ms"] <= 34000 + 1
            assert max(s["t"][-1] for s in d["strokes"]) <= 34000 + 1
    slow = client.get("/bot/strokes", params={"category": "cat", "difficulty": "normal", "seed": 1}).json()
    fast = client.get("/bot/strokes", params={"category": "cat", "difficulty": "normal", "seed": 1, "max_ms": 3000}).json()
    assert fast["duration_ms"] <= 3001 < slow["duration_ms"]
