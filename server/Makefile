# Lệnh tiện dụng cho backend (chạy trong thư mục server/)
COMPOSE = docker compose

.PHONY: up down logs ps build test test-ai test-nakama test-sim test-accounts test-full clean-sim lan-config local-config mail models typecheck clean

up: models          ## Khởi động toàn bộ stack (build nếu cần)
	@[ -f .env ] || cp .env.example .env
	$(COMPOSE) up -d --build

down:               ## Dừng stack (giữ dữ liệu)
	$(COMPOSE) down

logs:               ## Xem log
	$(COMPOSE) logs -f --tail=200

ps:
	$(COMPOSE) ps

build:
	$(COMPOSE) build

models:             ## Kiểm tra model đã được chép vào ai-service/models
	@[ -f ai-service/models/model.onnx ] || (echo "Thiếu model — chạy: bash ../ml/scripts/copy_to_targets.sh" && exit 1)

typecheck:          ## Kiểm tra TypeScript module Nakama
	cd nakama && npm install --silent && npx tsc --noEmit

test: test-ai test-nakama test-sim test-accounts test-full

test-nakama:        ## Unit test module Nakama (logic trận + tài khoản, không cần server)
	cd nakama && npm install --silent && npm test

test-accounts:      ## Mô phỏng tài khoản: đăng ký → đăng nhập → đồng bộ → quên mật khẩu (Mailpit) → xóa (stack đang chạy)
	cd sim && npm install --silent && node simulate_accounts.mjs

test-full:          ## Mô phỏng đầy đủ: 2 tài khoản email đấu nhau → hạng/XP/thống kê; khách đấu bot (stack đang chạy)
	cd sim && npm install --silent && node simulate_full.mjs

clean-sim:          ## Liệt kê tài khoản do mô phỏng/test tạo (không đụng tài khoản thật từ app); CONFIRM=1 để xóa
	cd sim && node cleanup_sim_accounts.mjs $(if $(CONFIRM),--yes,)

lan-config:         ## Cấu hình app kết nối tới máy này qua Wi-Fi/LAN (chơi nhiều máy cùng mạng) — build lại app sau đó
	./scripts/set_app_server.sh

local-config:       ## Cấu hình app về 127.0.0.1 (chỉ chơi trên chính máy này)
	./scripts/set_app_server.sh localhost

mail:               ## Mở hộp thư Mailpit (dev) để xem email mã đặt lại mật khẩu
	@echo "http://localhost:8025"

test-ai:            ## pytest cho ai-service (chạy trên máy host, cần Python + requirements)
	cd ai-service && python -m pytest -q tests

test-sim:           ## Mô phỏng 2 client chơi một trận đầy đủ (stack phải đang chạy)
	cd sim && npm install --silent && node simulate_match.mjs

wheels:             ## (Mạng chậm) tải sẵn wheel Linux cho ai-service rồi build dùng --find-links
	python3 -m pip download --dest ai-service/wheels --only-binary=:all: --python-version 3.11 \
	  --platform manylinux2014_$(shell uname -m | sed 's/arm64/aarch64/') --platform manylinux_2_28_$(shell uname -m | sed 's/arm64/aarch64/') \
	  --default-timeout 300 --retries 10 -r ai-service/requirements.txt

clean:              ## Dừng và XÓA dữ liệu (volume)
	$(COMPOSE) down -v
