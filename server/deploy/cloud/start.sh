#!/bin/sh
# Khởi động ai-service (nội bộ) rồi Nakama. Bí mật đọc từ biến môi trường của dịch vụ cloud.
set -e
# Khóa server/http: mặc định lấy từ ServerConfig.json của app (đóng gói trong image)
cfg() { python3 -c "import json;print(json.load(open('/app/ServerConfig.json'))['$1'])"; }
[ -n "$NAKAMA_SERVER_KEY" ] || NAKAMA_SERVER_KEY=$(cfg serverKey)
[ -n "$NAKAMA_HTTP_KEY" ] || NAKAMA_HTTP_KEY=$(cfg httpKey)
: "${DATABASE_URL:?Thiếu biến DATABASE_URL (chuỗi kết nối Postgres của Neon)}"
: "${NAKAMA_SERVER_KEY:?Thiếu biến NAKAMA_SERVER_KEY}"
: "${NAKAMA_HTTP_KEY:?Thiếu biến NAKAMA_HTTP_KEY}"
: "${INTERNAL_TOKEN:?Thiếu biến INTERNAL_TOKEN}"

# Nakama nhận địa chỉ dạng user:pass@host:port/db?... (không có tiền tố postgresql://).
# Bỏ channel_binding (pgx không hỗ trợ) và dùng endpoint trực tiếp thay vì -pooler (PgBouncer không hợp prepared statement).
DB=$(printf '%s' "$DATABASE_URL" | sed -E 's#^postgres(ql)?://##; s#-pooler\.#.#; s#[&?]channel_binding=[^&]*##')
case "$DB" in *sslmode=*) ;; *\?*) DB="$DB&sslmode=require" ;; *) DB="$DB?sslmode=require" ;; esac

(cd /app && exec uvicorn app.main:app --host 127.0.0.1 --port 8000) &

cd /nakama   # Nakama tìm data/ (modules, local.yml) theo thư mục hiện tại

/nakama/nakama migrate up --database.address "$DB"
exec /nakama/nakama --config /nakama/data/local.yml \
  --database.address "$DB" \
  --socket.server_key "$NAKAMA_SERVER_KEY" \
  --console.username "${NAKAMA_CONSOLE_USER:-admin}" \
  --console.password "${NAKAMA_CONSOLE_PASSWORD:-$NAKAMA_HTTP_KEY}" \
  --console.signing_key "${NAKAMA_CONSOLE_SIGNING_KEY:-$NAKAMA_HTTP_KEY-console}" \
  --session.encryption_key "${NAKAMA_SESSION_KEY:-$NAKAMA_HTTP_KEY-session}" \
  --session.refresh_encryption_key "${NAKAMA_REFRESH_KEY:-$NAKAMA_HTTP_KEY-refresh}" \
  --runtime.http_key "$NAKAMA_HTTP_KEY" \
  --runtime.env AI_SERVICE_URL=http://127.0.0.1:8000 \
  --runtime.env AI_TIMEOUT_MS="${AI_TIMEOUT_MS:-15000}" \
  --runtime.env INTERNAL_TOKEN="$INTERNAL_TOKEN" \
  --runtime.env ARCHIVE_WINNERS=false \
  --runtime.env RATE_LIMIT_SCALE="${RATE_LIMIT_SCALE:-1}" \
  --runtime.env APP_MIN_VERSION="${APP_MIN_VERSION:-1.0.0}" \
  --runtime.env APP_LATEST_VERSION="${APP_LATEST_VERSION:-1.0.0}"
