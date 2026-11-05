"""
Xuất bot_strokes/<category>.json: ~200 bức vẽ NGƯỜI THẬT (không nằm trong tập train) cho mỗi đề, kèm
confidence của model và thời gian vẽ tự sinh — để BOT "vẽ dần" trong chế độ Thách đấu và chọn độ khó:
  easy = bức vẽ model ít chắc chắn, hard = bức vẽ model nhận ra nhanh, chắc chắn.
Định dạng gọn: strokes = [[xs], [ys], [ts]] (số nguyên, tọa độ 0..255, thời gian ms).
"""
import json
import os

from . import data
from .scoring import OnnxScorer
from .timing import synth_times


def export_bot_strokes(data_dir, per_class, out_dir, count=200, log=print):
    cats = data.load_categories()
    scorer = OnnxScorer(os.path.join(out_dir, "model.onnx"), [c["id"] for c in cats])
    dst = os.path.join(out_dir, "bot_strokes")
    os.makedirs(dst, exist_ok=True)
    for ci, c in enumerate(cats):
        all_d = data.read_drawings(data_dir, c["id"])
        pool = all_d[per_class:per_class + count] or all_d[-count:]
        items = []
        for k, d in enumerate(pool):
            strokes = [(s[0], s[1]) for s in d]
            times = synth_times(strokes, seed=ci * 10007 + k)
            r = scorer.score_timeline(c["id"], strokes, times, step_ms=500)
            items.append({"confidence": round(r["final_prob"], 4), "first_recognized_ms": r["first_recognized_ms"],
                          "duration_ms": times[-1][-1] if times and times[-1] else 0,
                          "strokes": [[list(map(int, xs)), list(map(int, ys)), ts] for (xs, ys), ts in zip(strokes, times)]})
        items.sort(key=lambda it: it["confidence"])
        with open(os.path.join(dst, f"{c['id']}.json"), "w", encoding="utf-8") as f:
            json.dump({"category": c["id"], "en": c["en"], "vi": c["vi"], "drawings": items}, f, ensure_ascii=False,
                      separators=(",", ":"))
        rec = sum(1 for it in items if it["first_recognized_ms"] is not None)
        log(f"[bot] {c['en']}: {len(items)} bức vẽ, AI nhận ra {rec}/{len(items)}")
