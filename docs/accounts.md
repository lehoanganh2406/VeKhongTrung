# Hệ thống tài khoản

Tài khoản chạy trên **Nakama** (module TypeScript `server/nakama/src/account.ts`, `progress.ts`), email gửi qua
**ai-service** (`/internal/mail` → SMTP; dev dùng **Mailpit**). Mật khẩu chỉ lưu dạng bcrypt trong bảng `users` của Nakama.

## 1. Phương thức đăng nhập

| Cách | API phía client | Ghi chú |
|---|---|---|
| Khách | `AuthenticateDevice(deviceId, create)` | Chơi ngay. Server tạo tên "Bé Mèo 42", avatar ngẫu nhiên, hồ sơ `guest = true` |
| Email | `AuthenticateEmail(email, pass, create=true, vars)` | Đăng ký: `vars.display_name`, `vars.avatar`, `vars.parent_ok = "true"` (cổng phụ huynh) |
| Nâng cấp khách | `LinkEmail(session, email, pass, vars{parent_ok})` | Cùng user id → **giữ nguyên tiến độ**, hồ sơ `guest = false` |
| Google / Apple | `LinkGoogle/AuthenticateGoogle`, `LinkApple/AuthenticateApple` | Client bọc `#if GOOGLE_SIGNIN` / `#if APPLE_SIGNIN` (README mục cấu hình) |

Phiên: token 7 ngày + refresh token 30 ngày (`server/nakama/local.yml`). Client chỉ lưu token (mã hóa), không lưu mật khẩu.

## 2. Hook kiểm tra (server)

| Hook | Kiểm tra |
|---|---|
| `beforeAuthenticateEmail` | Email hợp lệ (chuẩn hóa chữ thường). **Đăng ký**: mật khẩu ≥ 8, tên 3–20 ký tự (chữ có dấu, số, khoảng trắng `_ - .`), lọc từ ngữ không phù hợp (có dấu / không dấu / lách bằng dấu chấm), tên không trùng (không phân biệt hoa thường), avatar thuộc bộ có sẵn, `parent_ok`. **Đăng nhập**: giới hạn tần suất theo IP + email |
| `afterAuthenticateEmail` / `afterAuthenticateDevice` | Tạo tài khoản → đặt tên/avatar, tạo hồ sơ |
| `beforeLinkEmail` / `afterLinkEmail` | Email, mật khẩu, `parent_ok`; hồ sơ hết là khách |
| `beforeUpdateAccount` | Đổi tên/avatar qua API chuẩn cũng phải hợp lệ + không trùng; không cho tự đổi username |

Lỗi trả về `message = "KEY: mô tả"` (vd. `NAME_TAKEN: Tên đã có người dùng`); app đổi `KEY` thành câu tiếng Việt thân thiện.

## 3. RPC

| RPC | Cần đăng nhập | Mô tả |
|---|---|---|
| `get_profile` | ✓ | Tên, avatar, email, khách?, XP, cấp, điểm hạng, thống kê trận, ngày tạo |
| `update_profile {display_name?, avatar?}` | ✓ | Kiểm tra như đăng ký |
| `change_password {old_password, new_password}` | ✓ | Xác minh mật khẩu cũ |
| `password_reset_request {email}` | HTTP key | Mã 6 số, hết hạn 15 phút, gửi email. Luôn trả ok (không lộ email có tồn tại) |
| `password_reset_confirm {email, code, new_password}` | HTTP key | Sai tối đa 5 lần → phải xin mã mới; mã dùng một lần |
| `progress_sync {version, stars, stickers, collection, drawings, knownDrawingIds}` | ✓ | Gộp tiến độ (mục 5) |
| `progress_get` | ✓ | Bản trên server |
| `delete_account {confirm: "XOA"}` | ✓ | Xóa hồ sơ, tiến độ, bức vẽ, lịch sử trận, mã đặt lại, điểm hạng, ảnh S3 (`users/{id}/`), rồi xóa user |
| `app_config` | HTTP key | `min_version`, `latest_version`, link store, danh sách avatar |

## 4. Hồ sơ

Storage `profile/main` (chỉ chủ đọc, **chỉ server ghi**): `displayName, avatar, xp, level, rankPoints, stats{played, won,
lost, draw, vsBot}, guest, createdAt`. Sau mỗi trận (`match.ts → recordMatchResult`): thắng +30 XP, hòa +15, thua +10.
Cấp = ⌊√(XP/50)⌋ + 1.

## 5. Đồng bộ tiến độ (offline-first)

App lưu cục bộ (`progress.json`, `collection.json`) rồi gọi `progress_sync` khi có mạng. Server gộp:
- **sao từng màn**: lấy giá trị cao nhất; màn mở = suy ra từ sao (màn i mở khi màn i−1 ≥ 1 sao);
- **sticker**: hợp hai tập;
- **bộ sưu tập**: theo `id`, bản có `updatedAt` mới hơn thắng; xóa = bia mộ `deleted: true` (cũng theo `updatedAt`);
  giữ tối đa 100 bức; nét vẽ lưu riêng `drawings/{id}`, server trả nét các bức client chưa có;
- `version = max(server, client) + 1`.

## 6. Bảo mật

- Bí mật trong `server/.env` (không commit): server key, HTTP key, khóa mã hóa phiên/refresh, console, `INTERNAL_TOKEN`,
  SMTP, mật khẩu Postgres. `.env.example` liệt kê đủ, giá trị mẫu phải đổi khi deploy.
- Deploy: chỉ HTTPS qua Caddy (`SITE_ADDRESS` = tên miền → chứng chỉ tự động), cổng 7350 có thể đóng với Internet,
  console 7351 chỉ bind 127.0.0.1.
- Không log mật khẩu, mã đặt lại, token, nội dung email.
- Giới hạn tần suất (`RATE_LIMITS` trong `config.ts`, nhân `RATE_LIMIT_SCALE`): đăng nhập 20/5 phút/IP + 8/5 phút/email,
  đăng ký 5/giờ/IP, xin mã 3/15 phút/email + IP, nhập mã 10/15 phút, đổi mật khẩu 5/15 phút.
- Trẻ em: không có chat tự do; tạo tài khoản email cần cổng phụ huynh; có trang Chính sách quyền riêng tư trong app;
  xóa tài khoản trong app.

## 7. Phía app (Unity)

| Thành phần | Vai trò |
|---|---|
| `Account/AccountService` (GameBootstrap) | Phiên: khôi phục từ `SessionStore` (AES-256, khóa từ định danh thiết bị), tự làm mới token, hết hạn hẳn → `SessionExpired` (về màn Đăng nhập kèm thông báo); khách / email / liên kết / Google / Apple; đổi & quên mật khẩu; hồ sơ; đăng xuất (xóa dữ liệu cục bộ); xóa tài khoản |
| `Account/ProgressSync` | Offline-first: lưu cục bộ ngay, có phiên thì `progress_sync` (gom 3 s, khi mở lại app, thử lại mỗi 60 s); trạng thái → huy hiệu ở menu |
| `Account/AccountFlow` | Splash → phiên hợp lệ: Menu; chưa: Chào mừng. ESC/Back Android lùi màn |
| `IAccountBackend` | `NakamaAccountBackend` (assembly Online; liên kết email gọi REST `/v2/account/link/email` vì SDK không gửi `vars`), `OfflineAccountBackend` (không có SDK), `FakeAccountBackend` (PlayMode test) |
| `Account/ServerConfig` | Release: `Assets/Resources/ServerConfig.json` (không có ô nhập); Development/Editor: đổi host:port trong Cài đặt |
| Màn (prefab, `AirDraw/UI/Show Screen/Account/…`) | Splash, Chào mừng, Đăng nhập, Đăng ký / Liên kết (chọn avatar, đánh dấu đã đọc chính sách, cổng phụ huynh), Quên mật khẩu (3 bước), Hồ sơ, Quyền riêng tư, hộp thoại nhập (cổng phụ huynh, gõ "XOA") |

Trải nghiệm: nút có trạng thái "Đang xử lý…" (không bấm 2 lần), lỗi tiếng Việt thân thiện (`AccountErrors`), ô nhập uGUI
(Enter chuyển ô, mật khẩu ẩn + nút con mắt, `KeyboardAvoider` đẩy bảng lên khi bàn phím che), không có chat.

## 8. Google / Apple Sign-In (tùy chọn)

Code đã viết sẵn trong `Account/SocialSignIn.cs`, bọc `#if GOOGLE_SIGNIN` / `#if APPLE_SIGNIN` (chưa cài plugin vẫn biên dịch;
nút tương ứng ẩn).
- **Google**: cài plugin *Google Sign-In for Unity* (github.com/googlesamples/google-signin-unity); tạo OAuth client
  (Android + Web) trong Google Cloud Console; ghi **Web client ID** vào `Assets/Resources/GoogleSignIn.txt`; thêm
  `GOOGLE_SIGNIN` vào Player Settings → Scripting Define Symbols; server: thêm `--google_auth.client_ids <web-client-id>`
  (hoặc `google_auth` trong `server/nakama/local.yml`).
- **Apple**: cài *Sign in with Apple Unity Plugin* (lupidan/apple-signin-unity); bật capability "Sign in with Apple" cho
  App ID; thêm `APPLE_SIGNIN`; server: `--social.apple.bundle_id <bundle id>`. Nút Apple chỉ hiện trên iOS.
- Khách bấm Google/Apple trong Hồ sơ → `Link…` (giữ tiến độ); ở màn Chào mừng → đăng nhập/tạo tài khoản.

## 9. Kiểm thử

- `cd server/nakama && npm test` — 17 test (12 tài khoản/đồng bộ + 5 trận) với `nk` giả.
- `cd server/ai-service && pytest` — 15 test (gồm email SMTP giả, xóa file).
- `cd server/sim && node simulate_accounts.mjs` — 30 bước đầu-cuối trên stack thật (đọc mã từ Mailpit API).
- Unity PlayMode (`Assets/Tests/PlayMode/AccountFlowTests`, máy chủ giả): khách → liên kết email giữ tiến độ; đăng nhập sai
  mật khẩu (lỗi thân thiện); đăng xuất về màn Chào mừng; mở lại app tự đăng nhập.
- Unity PlayMode `LiveServerTests` ([Explicit], cần `make up`): backend Nakama thật — khách, đồng bộ, liên kết, hồ sơ, lọc tên,
  xin mã, đăng xuất, sai mật khẩu 401, đăng nhập lại tải tiến độ, xóa tài khoản.
