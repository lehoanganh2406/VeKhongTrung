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
```
Nakama console: http://127.0.0.1:7351 (admin / mật khẩu trong .env).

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
4. Trên máy dev: `cp server/.env.example server/.env`, đổi mật khẩu; nếu có tên miền trỏ về EC2 thì `SITE_ADDRESS=game.example.com`.
5. Triển khai: `bash server/deploy/deploy.sh ubuntu@IP ~/.ssh/key.pem` (rsync + `docker compose up -d --build`).
6. Kiểm tra: `curl http://IP:7350/healthcheck` (hoặc `https://game.example.com/healthcheck`).
7. (Tùy chọn) Lưu ảnh bức vẽ thắng lên S3: tạo bucket, gán IAM role cho EC2 (quyền `s3:PutObject`),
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
7. Trong app: Cài đặt → **Máy chủ Thách đấu** = `IP_EC2:7350` (hoặc tên miền:443 nếu dùng HTTPS — khi đó đổi scheme).

## E. Build iOS (cần máy Mac + Xcode)
1. Add module **iOS Build Support**; chạy **AirDraw → Configure Mobile Build** (mô tả quyền camera tiếng Việt, ARKit optional).
2. Build Profiles → iOS → Build → mở `Unity-iPhone.xcodeproj` bằng Xcode.
3. Signing & Capabilities → Team = Apple ID (Personal Team), đổi Bundle Identifier cho duy nhất.
4. Cắm iPhone → Run. Lần đầu: Cài đặt → Cài đặt chung → Quản lý VPN & Thiết bị → Tin cậy.
