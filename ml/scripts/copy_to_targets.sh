#!/usr/bin/env bash
# Chép model + nhãn + bot_strokes sang Unity và server.
#   Unity:  Assets/StreamingAssets/AI/  (model.onnx, categories.json, model_info.json, bot_strokes/ rút gọn)
#           Assets/Resources/AI/model.onnx (Unity import thành ModelAsset: dự phòng + nguồn để chuyển sang model.sentis)
#   Server: server/ai-service/models/   (model.onnx, categories.json, bot_strokes/ đầy đủ)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/ml/output"
UNITY="$ROOT/Assets/StreamingAssets/AI"
SERVER="$ROOT/server/ai-service/models"
OFFLINE_BOT_COUNT="${OFFLINE_BOT_COUNT:-30}"

for f in model.onnx model_info.json metrics.json; do [ -f "$OUT/$f" ] || { echo "Thiếu $OUT/$f — chạy train/export trước"; exit 1; }; done
mkdir -p "$UNITY/bot_strokes" "$SERVER/bot_strokes" "$ROOT/Assets/Resources/AI"
cp "$OUT/model.onnx" "$OUT/model_info.json" "$ROOT/ml/categories.json" "$UNITY/"
cp "$OUT/model.onnx" "$ROOT/Assets/Resources/AI/model.onnx"
cp "$OUT/model.onnx" "$OUT/model_info.json" "$ROOT/ml/categories.json" "$SERVER/"
cp "$OUT"/bot_strokes/*.json "$SERVER/bot_strokes/"
# Bản rút gọn cho bot OFFLINE trong app: lấy đều OFFLINE_BOT_COUNT bức vẽ mỗi đề
python3 - "$OUT/bot_strokes" "$UNITY/bot_strokes" "$OFFLINE_BOT_COUNT" <<'PY'
import json, os, sys
src, dst, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
for name in sorted(os.listdir(src)):
    if not name.endswith(".json"): continue
    d = json.load(open(os.path.join(src, name), encoding="utf-8"))
    items = d["drawings"]
    step = max(1, len(items) // n)
    k = 1000.0 / 255.0   # 0..255 (Quick, Draw!) → 0..1000 (StrokeSpace của Unity)
    out = {"category": d["category"], "drawings": []}
    for it in items[::step][:n]:
        out["drawings"].append({
            "confidence": it["confidence"], "duration_ms": it["duration_ms"],
            # JsonUtility (Unity) không đọc được mảng lồng nhau → đổi sang {x, y, t}
            "strokes": [{"x": [round(v * k, 1) for v in s[0]], "y": [round(v * k, 1) for v in s[1]], "t": s[2]}
                        for s in it["strokes"]]})
    json.dump(out, open(os.path.join(dst, name), "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
print("offline bot:", len(os.listdir(dst)), "file")
PY
echo "Đã chép model sang Unity ($UNITY) và server ($SERVER)"
