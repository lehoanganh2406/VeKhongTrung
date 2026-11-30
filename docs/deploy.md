# Triển khai: AWS EC2 (backend) + build Android / iOS

## A. Chuẩn bị model (trên máy dev)
```bash
cd ml && python3.11 -m venv .venv
.venv/bin/pip install torch --index-url https://download.pytorch.org/whl/cpu && .venv/bin/pip install -r requirements.txt
.venv/bin/python -m quickdraw_ml all --per-class 4000 --epochs 12
bash scripts/copy_to_targets.sh
```

## B. Backend chạy local (kiểm thử)
```bash
cd server
cp .env.example .env          # sửa mật khẩu
make up                       # docker compose up -d --build
docker compose ps             # postgres healthy, nakama healthy, ai-service, caddy
curl http://127.0.0.1:8000/health
make test-ai                  # pytest ai-service (Python + requirements trên máy host)
make test-sim                 # 2 client Node mô phỏng: người vs người, người vs bot, thoát giữa trận
make test-nakama              # unit test module Nakama (trận + tài khoản)
make test-accounts            # đăng ký → đăng nhập → đồng bộ → quên mật khẩu → xóa tài khoản
```
Nakama console: http://127.0.0.1:7351 (admin / mật khẩu trong .env). Hộp thư dev (Mailpit): http://localhost:8025 —
email mã quên mật khẩu hiện ở đây (`COMPOSE_PROFILES=dev`).

## B2. Chơi nhiều máy cùng mạng Wi-Fi (miễn phí, không cần cloud)

Laptop chạy máy chủ, điện thoại / laptop khác vào CÙNG Wi-Fi.
1. `cd server && make up` (macOS hỏi cho Docker nhận kết nối mạng → Cho phép).
2. `make lan-config` → ghi IP Wi-Fi hiện tại của laptop vào `Assets/Resources/ServerConfig.json` và thử gọi máy chủ.
   (IP đổi khi đổi mạng → chạy lại lệnh này rồi build lại. `make local-config` để về 127.0.0.1.)
3. Build app (mục D) và cài lên các máy. Bản Development / Editor còn đổi được trong Cài đặt → Máy chủ (bản thử) mà không cần build lại.
4. Thử từ điện thoại: trình duyệt mở `http://<IP laptop>:7350/healthcheck` → thấy `{}` là thông mạng.
5. Mỗi máy đăng nhập TÀI KHOẢN KHÁC NHAU → Thách đấu → Tìm trận cùng lúc → hai người được ghép (không có ai tới mốc ngẫu nhiên 10–20 s → bot).
   Hai bản app trên CÙNG một máy tính mà cùng bấm "Chơi ngay" sẽ là cùng một tài khoản khách (cùng mã thiết bị) → một bên đăng nhập email.

Wi-Fi trường học / quán cà phê thường chặn các máy nói chuyện với nhau → dùng điểm phát Wi-Fi từ điện thoại, hoặc Tailscale
(miễn phí: cài trên laptop + điện thoại, dùng IP Tailscale của laptop thay cho IP Wi-Fi), hoặc deploy cloud (mục C).

## C. AWS EC2
1. Tạo EC2 **Ubuntu 24.04**, `t3.small` (2 GB RAM) trở lên, ổ 20 GB.
2. **Security group** (inbound):
   | Cổng | Nguồn | Mục đích |
   |---|---|---|
   | 22/tcp | IP của bạn | SSH |
   | 80/tcp | 0.0.0.0/0 | Caddy (HTTP, xin chứng chỉ Let's Encrypt) |
   | 443/tcp | 0.0.0.0/0 | Caddy HTTPS (khi có tên miền) |
   | 7350/tcp | 0.0.0.0/0 | Nakama API + WebSocket (khi chưa dùng tên miền/HTTPS) |
   Không mở 7351 (console) và 8000 (ai-service): dùng `ssh -L 7351:localhost:7351 ubuntu@IP`.
3. Cài Docker: `scp server/deploy/ec2_setup.sh ubuntu@IP:~ && ssh ubuntu@IP bash ec2_setup.sh` (đăng nhập lại sau đó).
4. Trên máy dev: `cp server/.env.example server/.env`, đổi **mọi** khóa/mật khẩu (`openssl rand -hex 24`): `POSTGRES_PASSWORD`,
   `NAKAMA_SERVER_KEY` (đồng thời sửa `Assets/Resources/ServerConfig.json` trong app), `NAKAMA_HTTP_KEY`, `NAKAMA_SESSION_KEY`,
   `NAKAMA_REFRESH_KEY`, `NAKAMA_CONSOLE_*`, `INTERNAL_TOKEN`. Có tên miền trỏ về EC2 thì `SITE_ADDRESS=game.example.com`
   (chỉ HTTPS; đóng cổng 7350 với Internet).
   **Email thật** (quên mật khẩu): bỏ `dev` khỏi `COMPOSE_PROFILES` (không chạy Mailpit) và điền SMTP, ví dụ Amazon SES:
   `SMTP_HOST=email-smtp.ap-southeast-1.amazonaws.com`, `SMTP_PORT=587`, `SMTP_TLS=starttls`, `SMTP_USER/SMTP_PASSWORD` =
   SMTP credentials của SES, `SMTP_FROM="AirDraw <no-reply@ten-mien-da-xac-minh>"` (Gmail: `smtp.gmail.com:587` + App Password).
   `APP_MIN_VERSION` = phiên bản app thấp nhất còn cho chơi (app cũ hơn hiện màn "Cần cập nhật").
5. Triển khai: `bash server/deploy/deploy.sh ubuntu@IP ~/.ssh/key.pem` (rsync + `docker compose up -d --build`).
6. Kiểm tra: `curl http://IP:7350/healthcheck` (hoặc `https://game.example.com/healthcheck`).
7. (Tùy chọn) Lưu ảnh bức vẽ thắng lên S3: tạo bucket, gán IAM role cho EC2 (quyền `s3:PutObject`, `s3:ListBucket`,
   `s3:DeleteObject` — xóa ảnh khi người dùng xóa tài khoản),
   đặt `ARCHIVE_WINNERS=true`, `ARCHIVE_S3_BUCKET=<tên bucket>` trong `.env` rồi `docker compose up -d`.

## D. Build Android
1. Unity Hub → Unity 6.3 → Add modules: **Android Build Support** (OpenJDK, SDK & NDK).
2. Mở project, chờ Unity tải package (Inference Engine, Nakama (git), AR Foundation/ARCore/ARKit).
3. Menu **AirDraw → Configure Mobile Build** (tự gọi **AirDraw → Configure AR**): IL2CPP, ARM64, API 25+, quyền Camera +
   Internet, cho phép HTTP, ARCore optional, renderer AR.
4. Kiểm tra `Assets/StreamingAssets/AI/model.sentis` đã có (nếu chưa: **AirDraw → AI → Convert Model**).
5. Điện thoại: Tùy chọn nhà phát triển → Gỡ lỗi USB; cắm cáp.
6. File → **Build Profiles** → Android → Switch Platform → **Build And Run** (APK). Google Play: menu
   **AirDraw → Android: Build AAB** rồi Build.
7. Địa chỉ máy chủ nằm trong `Assets/Resources/ServerConfig.json` — đặt TRƯỚC khi build: `make lan-config` (cùng Wi-Fi),
   `./server/scripts/set_app_server.sh IP_EC2` (cloud, cổng 7350) hoặc `./server/scripts/set_app_server.sh game.example.com https 443`.
   Bản Development còn đổi được trong Cài đặt → Máy chủ (bản thử).

## E. Build iOS (cần máy Mac + Xcode)
1. Add module **iOS Build Support**; chạy **AirDraw → Configure Mobile Build** (mô tả quyền camera tiếng Việt, ARKit optional).
2. Build Profiles → iOS → Build → mở `Unity-iPhone.xcodeproj` bằng Xcode.
3. Signing & Capabilities → Team = Apple ID (Personal Team), đổi Bundle Identifier cho duy nhất.
4. Cắm iPhone → Run. Lần đầu: Cài đặt → Cài đặt chung → Quản lý VPN & Thiết bị → Tin cậy.
