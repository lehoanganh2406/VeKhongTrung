# Báo cáo dọn dẹp (v5 — Phase 4)

Mục tiêu: sau khi thêm hệ thống tài khoản, bỏ code/cấu hình bị thay thế, gộp các lớp làm cùng một việc, chặn file rác lọt vào git.
Cách rà: với mỗi kiểu / hàm / trường công khai → tìm tên trong mọi `.cs` khác (bỏ qua chính nó); asset → tìm GUID trong
`.prefab/.unity/.asset`. Điểm vào gọi gián tiếp (menu Editor, `RuntimeInitializeOnLoad`, `-executeMethod`, test) được giữ.

**Giữ nguyên theo yêu cầu**: model AI + categories, `StreamingAssets/`, Settings URP/XR, `Packages/`, `ml/` (chỉ bỏ qua `ml/data`
khỏi git — vốn đã bị ignore), `server/`, `docs/` (cập nhật), `PythonTracker/`. `ml/output/train.log` được giữ (bằng chứng huấn luyện
cho báo cáo) dù đuôi `.log` nay bị ignore.

## 1. Đã xóa

| Mục | Lý do |
|---|---|
| `Assets/Scripts/UI/TextEntry.cs` (+ `.meta`) | Ô nhập "tự vẽ" bằng Text + bắt phím từ thời chưa có tài khoản. Đổi tên nay qua màn **Hồ sơ** (server kiểm tra tên); dòng "Máy chủ (bản thử)" trong Cài đặt dùng `InputField` của `FormWidgets` (có bàn phím mobile, Enter, chọn chữ) |
| `DuelLobbyUI`: trường `_entry`, nhánh đổi tên tại chỗ khi không có tài khoản | Luồng app luôn có phiên (khách hoặc email) → nút "Đổi tên" luôn mở Hồ sơ |
| `DwellButton`: nhánh `Update` không dùng EventSystem (`IsTopAt` hình chữ nhật), cờ `SuppressRelease` | Mọi scene (Main, test, đường dự phòng dựng bằng code) đều có EventSystem; cú bấm chuột/chạm đi qua `IPointerClick`, dwell bàn tay qua `UIRaycast.TopButton`. Cờ chỉ phục vụ nhánh cũ |
| `UIFactory.AddBackground` | Thay bằng `AddBackdrop` / `FullScreenRect` (phủ cả tai thỏ); 0 lời gọi |
| `UIHitTest.Unregister` | 0 lời gọi (vùng chặn tự hết hiệu lực khi object bị hủy/ẩn) |
| `LevelRepository.FindLevel` | 0 lời gọi (màn chơi tra qua `ThemeData`/`LevelDefinition.Next`) |
| `GameConfig.NakamaServerKey`, `NetworkTimeoutSeconds` | Cấu hình máy chủ định nghĩa **2 nơi** → nay chỉ một nguồn: `Assets/Resources/ServerConfig.json` (`ServerConfig`: scheme, host, port, serverKey, httpKey, timeout) |
| `GameConfig.PaletteNames` | Bảng màu hiển thị bằng ô màu, không còn nhãn chữ |
| `SmokeTest`: `Shot()` + chụp ảnh theo tham số | Trùng chức năng `ScreenshotRunner` (chụp nhiều độ phân giải, giả lập safe area) |

## 2. Đã gộp

| Trước | Sau | Lý do |
|---|---|---|
| 5 lớp tự đọc/ghi JSON trong `persistentDataPath` (mỗi lớp tự `File.Exists` / `ReadAllText` / try-catch / ghi đè trực tiếp): `GameSettings`, `ProgressData`, `CollectionStore`, `CustomTemplateStore`, bộ nhớ đệm hồ sơ trong `AccountService` | `Core/LocalStore` (`PathOf`, `Exists`, `Load<T>(name, fallback)`, `Save<T>(name, data)`, `Delete`) | Một chỗ xử lý lỗi; ghi file **tạm rồi đổi tên** → tắt app giữa chừng không làm hỏng tiến độ; dễ xóa dữ liệu cục bộ khi đăng xuất |
| Cờ onboarding trong `PlayerPrefs` (`airdraw_onboarding_done`), cài đặt trong `settings.json` | `GameSettings.onboardingDone` | Mọi thiết lập người dùng ở một file |
| Địa chỉ máy chủ: mặc định trong `GameSettings` (`127.0.0.1:7350`) + `GameConfig` + `ServerConfig.json` | `ServerConfig.json`; `GameSettings.serverHost/Port/Scheme` để trống = không ghi đè (chỉ bản Dev/Editor mới đổi được trong Cài đặt) | Bản Release đọc đúng file cấu hình build |

Các nhóm đã xem nhưng **không gộp** (có lý do):
- `RenderUtil` / `IconFactory` / `UIFactory`: tách theo vai trò (sprite cơ bản / biểu tượng từ nét / dựng UI), không trùng hàm.
- `ProgressData` (sao, sticker) và `CollectionStore` (bức vẽ + nét): dữ liệu và luật gộp khác nhau; nay cùng dùng `LocalStore`.
- `NameGenerator`: vẫn dùng cho tên bot/đối thủ ở Thách đấu.
- `#if NAKAMA_SDK`, `AR_FOUNDATION`, `MEDIAPIPE_PLUGIN`, `GOOGLE_SIGNIN`, `APPLE_SIGNIN`, `SENTIS`: đều có hiệu lực (thiếu package/plugin
  thì project vẫn biên dịch) → giữ.

## 3. File rác & .gitignore

- Không có file build/log/cache/`.env` nào bị commit (rà `git ls-files`). Không có thư mục rỗng.
- `.gitignore` gốc thêm: `*.apk *.aab *.ipa *.app/`, thư mục `Build*/`, `node_modules/`, `.env` (trừ `.env.example`), `*.log`,
  `.pytest_cache/`, `ml/data/`, `server/ai-service/wheels/*.whl` (bổ sung cho `server/.gitignore`, `ml/.gitignore` đã có).

## 4. Kiểm chứng sau dọn

| Bộ | Kết quả |
|---|---|
| Biên dịch Roslyn ngoài Editor (mọi assembly + player) | 0 lỗi |
| Unity batchmode: Regenerate Scenes & Prefabs | OK |
| Unity EditMode / PlayMode (batchmode) | 147/147 · 9/9 |
| Nakama `npm test` | 17/17 |
| ai-service `pytest` | 15/15 |
| `simulate_accounts.mjs` | 30/30 bước |
| `simulate_match.mjs` | người–người, người–bot, thoát giữa trận: OK |

Tổng thay đổi code: 19 file, −260 / +69 dòng (chưa tính prefab sinh lại).
