#!/usr/bin/env bash
# Đồng bộ code backend + model lên EC2 rồi chạy docker compose.
#   bash server/deploy/deploy.sh ubuntu@<IP> [~/.ssh/key.pem]
# Yêu cầu: đã chạy ec2_setup.sh trên máy chủ, đã có server/.env (sửa mật khẩu, SITE_ADDRESS).
set -euo pipefail
TARGET="${1:?Cách dùng: deploy.sh ubuntu@IP [key.pem]}"
KEY="${2:-}"
SSH_OPTS=(-o StrictHostKeyChecking=accept-new)
[ -n "$KEY" ] && SSH_OPTS+=(-i "$KEY")
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
[ -f "$ROOT/server/.env" ] || { echo "Thiếu server/.env (cp server/.env.example server/.env và sửa)"; exit 1; }
[ -f "$ROOT/server/ai-service/models/model.onnx" ] || { echo "Thiếu model — chạy ml/scripts/copy_to_targets.sh"; exit 1; }
echo "→ Đồng bộ lên $TARGET:~/airdraw"
rsync -az --delete -e "ssh ${SSH_OPTS[*]}" \
  --exclude 'node_modules' --exclude 'build' --exclude '__pycache__' --exclude '.pytest_cache' \
  --relative "$ROOT/./server" "$ROOT/./ml/quickdraw_ml" "$TARGET:~/airdraw/"
echo "→ docker compose up -d --build"
ssh "${SSH_OPTS[@]}" "$TARGET" 'cd ~/airdraw/server && docker compose up -d --build && docker compose ps'
echo "Xong. Kiểm tra: curl http://<IP>/healthcheck  (qua Caddy → Nakama)"
