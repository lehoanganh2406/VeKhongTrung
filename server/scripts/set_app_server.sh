#!/bin/bash
# Ghi địa chỉ máy chủ vào cấu hình app (Assets/Resources/ServerConfig.json) — build lại app sau khi đổi.
#   ./scripts/set_app_server.sh            → IP Wi-Fi/LAN hiện tại của máy này (chơi nhiều máy cùng mạng)
#   ./scripts/set_app_server.sh localhost  → 127.0.0.1 (chỉ chơi trên chính máy này)
#   ./scripts/set_app_server.sh game.tenmien.vn https 443   → máy chủ cloud có HTTPS
set -e
cd "$(dirname "$0")/.."
CFG=../Assets/Resources/ServerConfig.json
HOST="$1"; SCHEME="${2:-http}"; PORT="${3:-7350}"
if [ -z "$HOST" ]; then
  HOST=$(ipconfig getifaddr en0 2>/dev/null || ipconfig getifaddr en1 2>/dev/null || hostname -I 2>/dev/null | awk '{print $1}')
  [ -z "$HOST" ] && { echo "Không tìm thấy IP mạng LAN — máy đã kết nối Wi-Fi chưa?"; exit 1; }
fi
[ "$HOST" = "localhost" ] && HOST=127.0.0.1
python3 - "$CFG" "$HOST" "$SCHEME" "$PORT" <<'PY'
import json, sys
p, host, scheme, port = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4])
c = json.load(open(p))
c.update(host=host, scheme=scheme, port=port)
open(p, "w").write(json.dumps(c, indent=4, ensure_ascii=False) + "\n")
PY
echo "App sẽ kết nối: $SCHEME://$HOST:$PORT"
code=$(curl -s -m 5 -o /dev/null -w "%{http_code}" "$SCHEME://$HOST:$PORT/healthcheck" || true)
[ "$code" = "200" ] && echo "Máy chủ trả lời OK." || echo "CHÚ Ý: chưa gọi được $SCHEME://$HOST:$PORT/healthcheck (mã $code) — máy chủ đã bật chưa (make up)?"
echo "→ Build lại app (File > Build Profiles) để bản cài trên máy khác dùng địa chỉ mới."
