# Lớp Vẽ Của Bé (mã dự án: VeCuChiTay / AirDraw)

App cho trẻ em **tập vẽ bằng ngón tay hoặc bút** trên điện thoại / máy tính bảng: tô theo mẫu, vẽ tự do, làm bài kiểm tra,
**AI chấm điểm và đoán hình**, thi vẽ cùng bạn bè hoặc bot. Ngoài chạm, vẫn vẽ được bằng **cử chỉ tay trước camera**
(desktop: webcam + Python MediaPipe gửi dữ liệu qua UDP; điện thoại: plugin MediaPipe). Unity lo vẽ, giao diện, logic game.

- **Tự do**: vẽ tự do; viết chữ hoặc vẽ hình rồi **giữ yên** ngón tay ở cuối nét → cả nhóm nét được nắn thành
  chữ / hình chuẩn kèm nhãn "Chữ A", "Số 5", "Ngôi sao"…
- **Bé tập vẽ** (nút "Vẽ theo mẫu"): chọn **chủ đề** → chọn **màn** → tự vẽ theo hình mẫu mờ → bấm ✓ để chấm → 1–3 sao, pháo giấy, sticker.
- **Kiểm tra**: ôn lại — 5 màn ngẫu nhiên trong các màn ĐÃ QUA (trộn chủ đề), chỉ có thẻ "Hình mẫu" nhỏ ở góc (không có nét mờ, không có Xem mẫu); bé vẽ lại từ trí nhớ ở đâu, to nhỏ thế nào cũng được → chấm từng câu → sao theo số câu đúng.

Không có camera? Dùng **chuột** (desktop) hoặc **chạm** (điện thoại) — game tự chuyển.

---

## 1. Cài đặt và chạy

### 1.1. Desktop — tracker Python (Python 3.10 – 3.12)

```bash
cd PythonTracker

# macOS / Linux
python3.11 -m venv .venv
source .venv/bin/activate

# Windows (PowerShell)
py -3.11 -m venv .venv
.venv\Scripts\Activate.ps1

pip install -r requirements.txt
python hand_tracker.py
```

> Lưu ý: gõ đúng `python3.11 -m venv .venv` (tên thư mục là `.venv`). Nếu dán cả dòng chú thích, `venv` sẽ tạo
> thêm nhiều thư mục lạ (`#`, `Python`, `bản`…) — có thể xóa chúng an toàn.

| Tham số | Mặc định | Ý nghĩa |
|---|---|---|
| `--camera` | `0` | Chỉ số webcam (thử `1` nếu có nhiều camera) |
| `--port` | `5052` | Cổng UDP gửi tới Unity |
| `--margin` | `0.1` | Lề vùng hoạt động: phần giữa khung hình được ánh xạ ra toàn màn hình game |
| `--stable` | `4` | Số frame liên tiếp để xác nhận cử chỉ mới |
| `--complexity` | `1` | `0` = nhanh hơn, `1` = chính xác hơn |
| `--hands` | `2` | Số bàn tay tối đa (`2` = vẽ hai tay ở chế độ Tự do; `1` = nhẹ máy hơn) |
| `--no-window` | | Không hiện cửa sổ debug |

Cửa sổ debug: khung xương bàn tay, cử chỉ, FPS; nhấn **Q** (hoặc ESC) để thoát.
macOS: cấp quyền Camera cho Terminal/IDE (System Settings → Privacy & Security → Camera).
`requirements.txt` ghim `mediapipe==0.10.14` (còn API `mp.solutions.hands`) và `numpy<2`.
Kiểm thử logic cử chỉ: `python -m unittest test_gesture_logic.py`.

### 1.2. Desktop — Unity 6.3 (6000.3.22f1)

1. Mở project bằng Unity Hub, mở scene **`Assets/Scenes/Boot.unity`** (hoặc `Main.unity` để vừa chỉnh vừa chạy).
2. Bấm **Play**. Boot khởi tạo dịch vụ (input, AI, âm thanh) rồi mở scene Main chứa toàn bộ giao diện.
   Chưa có scene? Chạy menu **AirDraw → Generate Scenes & Prefabs** (xem mục 1.12).

Chạy Python trước hay Unity trước đều được. Nhãn debug góc trên phải (F2) cho biết nguồn input, cử chỉ, FPS, độ trễ.
Project dùng **Active Input Handling = Both**; nếu Unity hỏi khởi động lại Editor thì chọn Yes.

### 1.3. Điện thoại — Android (iOS sau)

1. Unity Hub → Installs → Unity 6.3 → *Add modules*: **Android Build Support** (gồm OpenJDK, Android SDK & NDK).
2. Menu **AirDraw → Configure Mobile Build**: Android min API **25** (mức tối thiểu Unity 6.3 hỗ trợ — API 24 đã bị
   Unity đánh dấu Obsolete), IL2CPP, ARM64, chỉ xoay ngang, quyền camera (chèn vào AndroidManifest lúc build);
   iOS: mô tả quyền camera tiếng Việt. Menu này **không** tự build.
3. Điện thoại: bật *Tùy chọn nhà phát triển* → *Gỡ lỗi USB*, cắm cáp, chấp nhận máy tính.
4. File → **Build Profiles** → Android → *Switch Platform* → **Build And Run**.

Không có plugin MediaPipe, game chơi hoàn toàn bằng **chạm**: chạm giữ để vẽ, chạm (thả) để bấm nút, kéo để cuộn.
Giao diện tự co giãn mọi tỉ lệ (4:3, 16:9, 19.5:9), tránh tai thỏ (safe area), nút tối thiểu ~9 mm.

### 1.4. Vẽ bằng cử chỉ tay trên điện thoại (AI nhận diện bàn tay trong app)

Không cần Python hay plugin: hai mạng nơ-ron **BlazeHand** (Google MediaPipe, bản ONNX do Unity phát hành, Apache-2.0 —
`Assets/Resources/AI/Hand/`) chạy bằng **Unity Inference Engine** ngay trên máy (GPU Metal/Vulkan, không có thì CPU):
camera trước → mạng 1 tìm lòng bàn tay (192×192) → mạng 2 lấy **21 điểm khớp tay** (224×224, ảnh đã xoay theo bàn tay)
→ cùng bộ phân loại cử chỉ với bản Python (vẽ / di chuyển / xòe tay / nắm tay). Từ khung thứ hai chỉ chạy mạng 2
("bám theo" vùng tay của khung trước) → nhanh gấp ~2 lần; mất tay thì chạy lại mạng 1.
- **Điện thoại**: mở game → cho phép **Camera** → *Cài đặt → Điều khiển*: *Tự động* hoặc *Camera*. Đặt máy nằm ngang,
  camera trước hướng vào bé. *Chạm* = tắt camera.
- **Máy tính / Editor** (thử nhanh không cần Python): *Cài đặt → Điều khiển → Camera (bàn tay)* → dùng webcam.
  Chế độ *Tự động* trên máy tính vẫn dùng tracker Python qua UDP (nếu đang chạy).
- Từ chối quyền camera / máy yếu (FPS &lt; 20, `PerformanceGuard`) → game tự chuyển sang chạm.
- Kiểm chứng: `ml/.venv/bin/python Tools/hand_reference.py` (pipeline tham chiếu onnxruntime, sinh golden) ↔
  EditMode `BlazeHandTests` (toán C# khớp Python; test `UnityOnly` chạy hai mạng thật trên ảnh mẫu, lệch &lt; 4 px).
  `perf.csv` có cột `hand_ai_ms` (ms suy luận mỗi khung).
- **Hai tay** (chế độ Tự do, nút **2 tay**): mạng 1 chọn tối đa 2 lòng bàn tay khác nhau, mỗi tay được bám theo riêng
  (mạng 2 chạy cho từng tay → tốn ~gấp đôi khi thấy 2 tay; đang bám 1 tay thì mạng 1 chỉ chạy mỗi 6 khung để tìm tay
  thứ hai). Các chế độ khác chỉ tìm một tay. Test `Tracker_TwoHands_MatchesOnnxRuntime` (UnityOnly) so cả hai tay trên
  ảnh mẫu với `Tools/hand_reference.py` (`hand_golden_multi.txt`).
- (Tùy chọn) Vẫn dùng được plugin MediaPipeUnityPlugin: cài plugin + define `MEDIAPIPE_PLUGIN` → `Assets/Scripts/MediaPipe/`
  tự thay nguồn mặc định.

**iOS** (cần máy Mac): cài *iOS Build Support*, chạy *AirDraw → Configure Mobile Build*, Build Profiles → iOS →
Build → mở project trong **Xcode** → *Signing & Capabilities* → chọn *Team* là Apple ID của bạn (Personal Team),
đổi Bundle Identifier cho duy nhất → cắm iPhone → Run. Lần đầu: iPhone *Cài đặt → Cài đặt chung → Quản lý VPN &
thiết bị* → tin cậy nhà phát triển. Khi app hỏi quyền **Camera** và **Mạng cục bộ** → Cho phép.

---

## 1.5. AI nhận dạng bức vẽ — pipeline train (/ml)

CNN tự train trên **Google Quick, Draw!** (CC BY 4.0), 40 đề thân thiện trẻ em (`ml/categories.json`).
Kết quả test: **top-1 93.2%, top-3 98.4%**, nét vẽ dang dở top-1 83.9%; nét **vẽ bằng tay trên không** (giả lập: rung, móc, đứt nét) top-1 **91.3%** (model cũ 77.3%) — train thêm nét giả lập vẽ tay + làm sạch nét (`cleaning.py` = `StrokeCleaner.cs`) trước khi suy luận. Chi tiết `ml/notes/TRAINING_NOTES.md`.

```bash
cd ml
python3.11 -m venv .venv
.venv/bin/pip install torch --index-url https://download.pytorch.org/whl/cpu
.venv/bin/pip install -r requirements.txt
.venv/bin/python -m quickdraw_ml download --per-class 4000   # stream ~100 MB
.venv/bin/python -m quickdraw_ml train --epochs 12            # ~7 phút (GPU Apple) / ~30 phút CPU
.venv/bin/python -m quickdraw_ml evaluate                     # metrics.json, confusion_matrix.png
.venv/bin/python -m quickdraw_ml export                       # model.onnx, bot_strokes/, golden
bash scripts/copy_to_targets.sh                               # chép sang Unity + server
# Hoặc Docker:  docker compose -f docker-compose.ml.yml run --rm ml all
```

## 1.6. AI trên điện thoại (Unity Inference Engine)

- Package `com.unity.ai.inference` 2.6.1 (có sẵn trong `Packages/manifest.json`; nếu thiếu: Package Manager →
  Unity Registry → "Inference Engine").
- Sau `copy_to_targets.sh`, Unity import `Assets/Resources/AI/model.onnx` và **tự** sinh `StreamingAssets/AI/model.sentis`
  (hoặc menu **AirDraw → AI → Convert Model**). Trên Android file được đọc qua UnityWebRequest.
- Tự do: nhãn **"AI đoán: con mèo 87%"** cập nhật khi vẽ (nút "AI đoán" trên thanh công cụ để bật/tắt).
- Menu → **AI đoán hình**: đề ngẫu nhiên, 40 giây (vẽ bằng cử chỉ tay chậm hơn chuột), AI đoán trúng là thắng (≤ 12 s ★★★, ≤ 25 s ★★).
- F1 hiện thời gian suy luận trung bình (ms).

## 1.7. Backend Thách đấu (Docker, /server)

Nakama 3.42 (game server, match authoritative) + Postgres 16 + ai-service (FastAPI + onnxruntime, chấm bức vẽ phía
server, cấp nét cho BOT) + Caddy (HTTPS). Sơ đồ: `docs/architecture.md`; triển khai EC2: `docs/deploy.md`.

```bash
bash ml/scripts/copy_to_targets.sh      # model + bot_strokes → server/ai-service/models
cd server && cp .env.example .env       # sửa mật khẩu
make up                                 # docker compose up -d --build
make test-ai                            # pytest ai-service
cd nakama && npm test                   # test logic module Nakama
make test-sim                           # 2 client mô phỏng một trận đầy đủ
```
Cổng: 7350 (API/WebSocket), 7351 (console, chỉ localhost), 80/443 (Caddy). Mạng tới PyPI chậm: `make wheels` trước `make up`.

Kết quả `make test-sim` trên máy dev: trận người–người, người–BOT và thoát giữa trận đều tới RESULT đúng giờ
(đếm ngược 3 s, vẽ 40 s, chấm điểm ~70 ms). Server ghi log mỗi lần đổi pha kèm số tick và cảnh báo nếu một tick > 100 ms
(`make logs`). Mọi lời gọi ai-service có timeout 2,5 s; ai-service lỗi thì trận kết thúc hòa (`ai_unavailable`), không treo.

### Tài khoản (server)

Khách (chơi ngay) → nâng cấp email không mất tiến độ; đăng ký email có cổng phụ huynh; quên mật khẩu bằng mã 6 số qua
email (dev: xem ở Mailpit http://localhost:8025); hồ sơ (cấp độ, thống kê); đồng bộ tiến độ; xóa tài khoản.
Chi tiết API và bảo mật: [docs/accounts.md](docs/accounts.md). Test: `make test-nakama test-accounts test-full`
(`test-full`: 2 tài khoản email đăng ký → đấu nhau → kiểm tra hạng/XP/thống kê + bảng xếp hạng; 1 khách đấu bot).
Các mô phỏng tự xóa tài khoản chúng tạo (device `sim-…`, email `@sim.vecuchitay.test`). Dọn tài khoản mô phỏng còn sót:
`make clean-sim` (chỉ liệt kê) → `make clean-sim CONFIRM=1` (xóa); tài khoản tạo từ app không bị đụng tới.

**Trong app:** mở app → Splash (kiểm tra kết nối + phiên bản) → đã đăng nhập thì vào thẳng Menu, chưa thì màn Chào mừng
(Chơi ngay · Đăng nhập · Tạo tài khoản · Google · Apple). Nút avatar góc trên trái menu = Hồ sơ (đổi tên/avatar, cấp độ,
thống kê, Liên kết tài khoản cho khách, đổi mật khẩu, Đăng xuất, Xóa tài khoản xác nhận 2 bước). Chấm màu cạnh avatar =
trạng thái đồng bộ. Mất mạng vẫn chơi được chế độ đơn và bot offline. Địa chỉ máy chủ bản phát hành:
`Assets/Resources/ServerConfig.json` (server key + http key phải trùng `server/.env`). Google/Apple Sign-In: docs/accounts.md mục 8.

**Cảm giác app:** lần đầu có hướng dẫn 3 trang (bỏ qua được); máy chủ đặt `APP_MIN_VERSION` cao hơn bản app → màn "Cần
cập nhật"; Cài đặt có bật/tắt Âm thanh và Rung. Tên app, bundle id, icon (`Assets/Art/App/AppIcon.png`), splash, phiên bản:
menu **AirDraw → Configure App Identity** (Configure Mobile Build tự gọi); số build tự tăng mỗi lần build Android/iOS.

## 1.8. Chế độ Thách đấu

Menu → **Thách đấu** → (đổi tên) → **Tìm trận**: ghép ngẫu nhiên 2 người vẽ cùng một đề trong 40 giây (bot vẽ chậm lại ×2.2–3.4 theo nhịp tay người, luôn xong trong 34 s); màn tìm trận
đếm lên 1, 2, 3… giây, ngầm chọn mốc ngẫu nhiên 10–20 giây — chưa có ai tới mốc thì ghép với **BOT AI** (hiển thị như người chơi).
Trong trận có thẻ **Hình mẫu** nhỏ ở góc (một bức vẽ mẫu của đề) và **Cục tẩy** như Vẽ tự do. Thấy nét đối thủ realtime, thanh "AI đoán" của mình chạy trên máy;
kết quả do **server** chấm (AI nhận ra sớm hơn thắng): thắng/thua/hòa, điểm hạng (+25/−10), hai bức vẽ cạnh nhau.
Có **Bảng xếp hạng** (hiện tên tài khoản) và **Lịch sử trận**. Mất mạng / không có server → tự chuyển **bot offline** (chấm bằng AI trên máy).
- Nakama Unity SDK cài tự động qua UPM git URL (`https://github.com/heroiclabs/nakama-unity.git?path=/Packages/Nakama#v3.22.1`).
  Nếu Unity không tải được (không có git/mạng): Package Manager → + → Add package from git URL với địa chỉ trên;
  khi thiếu SDK, code online không biên dịch (define `NAKAMA_SDK`) và game chỉ có bot offline.
- Cài đặt → **Máy chủ Thách đấu**: `IP:7350` (mặc định 127.0.0.1:7350), **Độ khó bot**: Dễ/Vừa/Khó.

## 1.9. 3D: sảnh Thách đấu, cúp, Bộ sưu tập 3D

- Sảnh Thách đấu 3D: hai bệ, nhân vật dựng bằng code, camera xoay nhẹ; hết trận người thắng **nhảy**, bức vẽ thắng thành
  **cúp 3D** xoay giữa sân khấu (chạm để bỏ qua) rồi về bảng kết quả.
- Menu → **Bộ sưu tập 3D**: xem lại các bức vẽ dạng ống 3D — vuốt để xoay, lăn chuột/chụm hai ngón để phóng to.
  Bức vẽ được tự lưu từ Thách đấu, AI đoán hình (khi thắng) và nút Lưu ảnh ở chế độ Tự do.
- Hiệu năng: mỗi bức vẽ/nhân vật là 1 mesh (1 draw call), shader toon tự viết, tắt camera 2D khi ở cảnh 3D.

## 1.10. Triển lãm AR

- Menu → **Triển lãm AR** (hoặc Bộ sưu tập 3D → **Xem trong AR**): camera SAU, quét sàn/mặt bàn, **chạm** để đặt bức vẽ 3D
  vào không gian thật; kéo để di chuyển, hai ngón chụm để phóng to / xoay để quay; nút **Chụp ảnh** (lưu PNG vào
  `persistentDataPath/AR`), **Bức khác**, **Xóa hết**. Trong AR chỉ dùng chạm (tắt nhận diện tay camera trước).
- Cài đặt một lần: menu **AirDraw → Configure AR** (bật ARCore/ARKit/XR Simulation, AR optional, renderer cho camera AR).
- Test trong Editor: Project Settings → XR Plug-in Management → Standalone → **XR Simulation** (đã bật bởi menu trên),
  Window → XR → AR Foundation → XR Environment để chọn môi trường giả lập.
- Thiết bị không hỗ trợ ARCore/ARKit: thẻ "Triển lãm AR" tự ẩn.

## 1.11. Triển khai mobile và tài liệu báo cáo

- **AirDraw → Configure Mobile Build**: Android IL2CPP ARM64, API 25+, quyền Camera + Internet, cho phép HTTP (server dev),
  APK (menu **AirDraw → Android: Build AAB** cho Google Play), ARCore/ARKit optional; iOS: mô tả quyền camera tiếng Việt.
- Tối ưu: 60 FPS, camera MediaPipe 640x480, FPS < 20 khi dùng camera → tự tắt nhận diện tay và gợi ý chạm; 1 mesh/bức vẽ 3D.
- Log đánh giá CSV: FPS, ms suy luận CNN, ping, kết quả trận (`persistentDataPath/Evaluation/`).
- Tài liệu: `docs/architecture.md` (sơ đồ toàn hệ thống + pipeline train), `docs/grading-map.md` (tiêu chí → tính năng →
  file → cách demo), `docs/demo-script.md` (kịch bản 5 phút), `docs/deploy.md` (EC2 + build Android/iOS từng bước).

## 1.12. Chỉnh giao diện trực tiếp trong Editor (scene & prefab)

Toàn bộ giao diện có sẵn trong scene/prefab → **xem và chỉnh trong Editor không cần bấm Play**.

**Sinh lần đầu / bổ sung:** menu **AirDraw → Generate Scenes & Prefabs**. Chạy lại bao nhiêu lần cũng được: file,
prefab, scene, ảnh đã có **được giữ nguyên** (không mất chỉnh sửa tay), chỉ tạo cái còn thiếu (scene Main có sẵn được
thêm màn hình còn thiếu). Muốn tạo lại từ đầu: **AirDraw → Regenerate Scenes & Prefabs (overwrite)…** (có hộp thoại
xác nhận, ghi đè mọi thứ). Batchmode: `-executeMethod VeCuChiTay.EditorTools.SceneGenerator.GenerateBatch`.

| Đường dẫn | Nội dung |
|---|---|
| `Assets/Scenes/Boot.unity` | Scene đầu tiên trong Build Profiles: chỉ có `GameBootstrap` (dịch vụ) + camera |
| `Assets/Scenes/Main.unity` | Camera, EventSystem, `Game` (GameScene + manager), `UICanvas` và `CursorCanvas` (Screen Space – Overlay, CanvasScaler 1920×1080 match 0.5, SafeArea) |
| `Assets/Prefabs/UI/Screens/` | Mỗi màn hình một prefab: MainMenu, Toolbar (Tự do), ThemeSelect, LevelSelect, Play (HUD), Settings, TimedDraw (AI đoán / Thách đấu), DuelLobby, StickerBook, Collection, Teach, RecognitionTest, Toast, ConfirmDialog, Debug, Fader, Cursor… |
| `Assets/Prefabs/UI/Sections/` | Phần lồng trong màn hình: PalettePopup (popup màu), PlayResult / DuelResult (bảng kết quả), Timer / PlayTimer (đồng hồ), OpponentFrame (khung đối thủ), AiGuessBar, SearchingOverlay, ListPanel |
| `Assets/Prefabs/UI/Templates/` | Prefab khuôn cho nội dung sinh lúc chạy: Button, IconButton, ThemeCard (thẻ chủ đề), LevelCard (thẻ màn), StickerCell, ListRow |
| `Assets/Settings/UITheme.asset` | Màu, font, cỡ chữ, sprite — đổi trong Inspector là thấy ngay |
| `Assets/Settings/UITemplates.asset` | Danh sách prefab khuôn |
| `Assets/Art/UI/` | Sprites (nền nút bo góc 9-slice, tròn, vòng, sao…), Icons (32 biểu tượng), Generated (biểu tượng chủ đề, sticker, hình) — PNG thật |

**Vì sao 1 scene Main với các panel con thay vì 7 scene riêng?** Các chế độ dùng chung trạng thái và đối tượng
đang chạy: bảng vẽ (DrawingManager) dùng cho Tự do, Bé tập vẽ, AI đoán hình, Thách đấu; Thách đấu chuyển 2D ↔ sảnh 3D
giữa trận bằng hiệu ứng mờ (0,25 s) và phải giữ kết nối Nakama; AR mượn camera và bức vẽ từ Bộ sưu tập; con trỏ bàn
tay + dwell phải liên tục. Tách scene sẽ phải nạp lại scene giữa các bước này (giật, mất trạng thái, kết nối lại mạng).
Vì vậy: **Boot** (dịch vụ sống xuyên scene) → **Main** (mọi màn hình là prefab instance trong Canvas, bật/tắt bằng
GameFlow như cũ). Mỗi màn hình là prefab riêng nên vẫn mở chỉnh độc lập được. Triển lãm AR (XR Origin, AR Session,
AR Camera) vẫn dựng lúc chạy vì package AR Foundation là tùy chọn (assembly riêng, chỉ biên dịch khi đã cài).

**Mở từng màn hình để chỉnh**
- Cách 1 — trong scene: mở `Main.unity` → menu **AirDraw → UI → Show Screen → (Main Menu, Level Select, Settings…)**:
  bật đúng màn đó, tắt các màn khác, chọn nó trong Hierarchy và frame Scene view. **Show All Off** tắt hết.
  Khi bấm Play, `GameScene` tự đặt lại trạng thái mọi màn như runtime (không phụ thuộc màn bạn đang bật).
- Hierarchy: `UICanvas/SafeArea/<Tên>Screen` — mỗi màn một nhóm, tên object tiếng Anh (`TitleText`, `BackButton`,
  `Mode_FreeDraw`, `Row_InputMode/Option0`…). Danh sách sinh lúc chạy (thẻ màn, ô sticker, dòng bảng xếp hạng) có 2 phần
  tử mẫu **`[Preview] …`** (tag EditorOnly) để thấy bố cục — tự xóa khi Play, không có trong bản build.
- Cách 2 — Prefab Mode: nhấp đúp `Assets/Prefabs/UI/Screens/<Màn hình>.prefab` (hoặc Sections/Templates).
  Sửa prefab khuôn (ví dụ `LevelCard`) → mọi thẻ màn sinh lúc chạy đổi theo.
- Đổi tỉ lệ khung hình ở tab **Game** hoặc chọn máy ở **Device Simulator**: SafeArea, lưới menu chính, thanh công cụ,
  lưới thẻ chủ đề tự xếp lại ngay (`[ExecuteAlways]`). Muốn tự xếp tay: bỏ chọn **Auto Layout** trên `MainMenuUI` /
  `ToolbarUI`, hoặc **Apply Safe Area** trên `SafeAreaPanel`.

**Chỉnh sửa được giữ khi chạy.** `GameScene` (trên object `Game`) tham chiếu mọi màn hình / manager qua
`[SerializeField]`. Lúc chạy nó gọi lại hàm `Build` của từng màn hình trong `UIFactory.BindScope()`: code tìm object có
sẵn theo tên và **dùng lại** — vị trí, kích thước, màu, chữ, sprite bạn chỉnh được giữ nguyên, code chỉ nối sự kiện
(bấm nút) và điền dữ liệu (tên màn, số sao, nét vẽ…). Object bị xóa/đổi tên → code tự tạo lại bản mặc định.
Lưu ý: đừng đổi **tên** object mà code dùng (Label, Icon, Title…); thêm object trang trí mới thoải mái.
Danh sách màn, thẻ sticker, dòng bảng xếp hạng, nét vẽ, sao vẫn sinh lúc chạy từ prefab khuôn.

**Thay màu / font / cỡ chữ:** chọn `Assets/Settings/UITheme.asset` → Inspector:
- *Màu giao diện*: panel, nút (thường/trỏ/chọn/khóa), chữ, chữ mờ, nhấn mạnh (vàng), vòng dwell, 7 màu tươi (thẻ menu…).
  Chữ/ảnh có component `ThemedGraphic` (vai trò màu) và mọi `DwellButton` đổi theo ngay. Muốn một chữ giữ màu riêng:
  đặt `Color = None` trên `ThemedGraphic` của nó; một nút màu riêng: đặt màu trong `DwellButton` (`_customNormal`).
- *Chữ*: kéo font `.ttf` của bạn vào **Font** (font cần có glyph tiếng Việt); **Font Scale** nhân mọi cỡ chữ;
  4 cỡ chuẩn Small/Normal/Large/Huge.

**Thay icon / nền nút:** ghi đè file PNG cùng tên trong `Assets/Art/UI/Icons` (giữ file `.meta` → mọi nơi tự đổi),
hoặc kéo sprite khác vào ô tương ứng trong `UITheme.asset` (danh sách *Icons* theo tên: `home`, `trash`, `camera`,
`theme_animals`, `sticker_cat`…). Nền nút/panel: `Assets/Art/UI/Sprites/RoundedRect.png` (9-slice, Border 26 trong
Sprite Editor). Biểu tượng nào không có trong theme thì game vẽ bằng code như cũ.

**Kiểm thử khói bản build:** chạy bản build với `-airdrawSmoke` → tự mở lần lượt mọi màn hình/chế độ, ghi `[SMOKE] …`
vào log, mã thoát 0 nếu không có lỗi. Ảnh nhiều độ phân giải: `-airdrawShots <thư mục>` (ScreenshotRunner, mục 1.13).

### 1.13a. Giao diện trẻ em "Thế giới bút màu trên bầu trời"

- Nền trời xanh pastel có mây trôi (`SkyBackdrop`, sau mọi màn 2D), tờ giấy vẽ trắng có bóng và băng dính (`PaperSheet`) ở các
  chế độ vẽ; nút "kẹo dẻo 3D" (đáy đậm lệch xuống, nhấn lún / thả nảy, tiếng "pop"); thẻ trắng viền màu; bong bóng thoại.
- Linh vật gốc **Bi Bút Chì** (bút chì vàng, mắt to, má hồng, mũ tẩy hồng) vẽ bằng code, 4 biểu cảm (vui, cổ vũ, ngạc nhiên,
  buồn nhẹ), chớp mắt, thở, nhún nhảy — có ở Splash (vẽ ra logo), menu, hướng dẫn, màn chơi, kết quả, màn trống/lỗi.
- Bảng màu (đổi trong `Assets/Settings/UITheme.asset`): trời #BDE7FF → #EAF7FF, nút chính cam #FF8A3D, phụ #3DA9FC #4CD07D
  #FFD23F #FF6FA5 #9B6BFF, chữ #2B2D42; mỗi chủ đề một màu (Chữ cái xanh dương, Tiếng Việt hồng, Số vàng, Hình học tím,
  Con vật xanh lá, Đồ vật cam); đúng #4CD07D, thử lại #FF6B6B, khóa #B8C0CC. Chữ trên nút màu: trắng viền mực (nút sáng tự
  đổi chữ tối) — đạt tương phản WCAG AA.
- **Font:** Baloo 2 (tiêu đề, nút) + Nunito (nội dung), giấy phép OFL, đã có trong `Assets/Fonts/` (xem `docs/third-party.md`).
  Muốn thay: tải từ fonts.google.com, chép file `.ttf` vào `Assets/Fonts/` cùng tên (`Baloo2-ExtraBold.ttf`,
  `Nunito-Bold.ttf`) hoặc kéo font khác vào ô *Font / Title Font* của `UITheme.asset`. Không có font → tự dùng LegacyRuntime.
- Mọi hình (nút, thẻ, mây, khinh khí cầu, đảo, bút sáp, sao, ổ khóa, vương miện, radar, Bi, 10 avatar con vật) vẽ bằng code
  (`Assets/Scripts/UI/Kid/`), xuất PNG vào `Assets/Art/UI/Kid` khi chạy **AirDraw → Generate Scenes & Prefabs** và gộp vào
  Sprite Atlas `Assets/Art/UI/UIAtlas.spriteatlasv2` — thay hình: ghi đè PNG cùng tên.
- Chuyển động: hệ tween tự viết `UITween` (easeOutBack khi xuất hiện, easeInOutSine khi trôi, 0.2–0.35 s, lần lượt cách nhau
  0.05 s, chuyển màn trượt + mờ). Cài đặt → **Giảm chuyển động** tắt mây trôi, nhún nhảy, trượt. Âm thanh sinh bằng code:
  pop, ting, nốt cao dần khi sao bay vào, nhạc nền vui nhẹ (Cài đặt → Nhạc nền); rung nhẹ khi đạt sao.

### 1.13. Màn hình mọi thiết bị + kiểm chứng

- Canvas Scale With Screen Size 1920×1080, Match tự chọn theo tỉ lệ (màn dài hơn 16:9 → theo chiều cao, tablet → theo chiều
  rộng) bằng `AdaptiveCanvasScaler`; mọi màn trong `SafeAreaPanel`; panel lớn dùng anchor stretch / LayoutGroup; lưới thẻ
  tự đổi số cột (`AdaptiveGrid`); chữ Best Fit.
- Ảnh kiểm chứng 7 độ phân giải (22 màn, gồm Splash, Hướng dẫn, Chào mừng, Đăng nhập, Đăng ký, Cổng phụ huynh, Quên mật khẩu,
  Hồ sơ, Liên kết tài khoản, Quyền riêng tư, Cần cập nhật): `docs/screenshots/<WxH>/` — tạo lại bằng menu **AirDraw → Capture Screenshots** (vào Play
  mode, tự thoát khi xong) hoặc `Unity -batchmode -runTests -testPlatform PlayMode -testFilter VeCuChiTay.Tests.MenuNavigationTests.ScreenshotCapture`.
- Bấm nút qua EventSystem: chỉ nút trên cùng nhận. Cài đặt đóng bằng nút ✕, bấm ra vùng tối, hoặc ESC / nút Back Android.
- PlayMode test: Window → General → Test Runner → PlayMode → Run All (mở/đóng Cài đặt, bấm mọi thẻ menu rồi quay lại,
  hộp thoại xác nhận).

## 2. Chế độ Tự do: nhận dạng hình và chữ viết tay

- Các nét cách nhau không quá **1.5 giây** được gom thành một nhóm (chữ nhiều nét như A, E, đ, ô). Giữ yên ở cuối
  nét cuối → cả nhóm được **nắn** thành nét chuẩn, đúng vị trí/kích thước, nhãn hiện 1.5 giây. Không nhận ra →
  giữ nét gốc, hiện "Chưa nhận ra, thử lại nhé!".
- Nhận dạng: hình cơ bản (thẳng, tròn, ellipse, tam giác, tứ giác, chữ nhật, vuông), ngôi sao, trái tim, mũi tên,
  hình thoi, ngũ giác, lục giác, trăng khuyết, dấu tích, dấu cộng, đám mây, giọt nước, hình bình hành, nửa hình tròn,
  dấu bằng, tia chớp, xoắn ốc, gợn sóng, ziczac, vô cực, mặt cười, ngôi nhà, con cá, mặt trời (30 hình); chữ in hoa A–Z
  và Ă Â Đ Ê Ô Ơ Ư, chữ thường a–z, 29 chữ cái tiếng Việt (ă â đ ê ô ơ ư), chữ số 0–9.
- Thanh công cụ (tự xếp dọc/ngang): Màu (8 bút sáp + nút **Bảng màu** 60 màu: 12 sắc độ × 4 độ đậm, xám, đen, màu da, nâu) · **Cục tẩy** (tẩy từng phần nét như iPad, hoàn tác được) · **Tô màu** (thùng sơn: bấm vào mở **bảng màu tô** riêng, nút mang màu đang tô; chạm vào vùng có nét bao quanh → tô kín, khe hở nhỏ tự bịt, hoàn tác được; ô **Không màu** → chạm vùng để xóa màu tô; chọn bút sáp để vẽ tiếp) · **Ảnh nền** (kẻ ô, vở kẻ dòng, chấm bi, bầu trời, biển, đồng cỏ, đêm sao hoặc ảnh từ máy) · Độ dày · Hoàn tác · Xóa hết · Lưu ảnh (PNG đúng độ phân giải màn hình,
  `persistentDataPath/Drawings`) · Thời gian giữ yên · **Tự nhận** (bật/tắt nắn) · **Loại** (Hình / Chữ / Cả hai) ·
  **Dạy mẫu** · AI đoán · **2 tay** · Menu.
- **Vẽ hai tay** (nút **2 tay**, mặc định bật, chỉ khi điều khiển bằng camera): chụm ngón cái + trỏ ở cả hai tay → mỗi tay vẽ một nét
  cùng lúc (cùng màu, cùng độ dày); tay thứ hai có con trỏ riêng (có vòng tròn mờ). Tay chính (tay thấy trước) vẫn điều
  khiển nút, xòe tay để xóa. Giữ yên để nắn áp dụng cho nét bắt đầu gần nhất. Mỗi tay giữ đúng nét của nó nhờ gán "khe"
  theo mã tay của tracker / vị trí gần nhất (`HandSlotAssigner`) — tay mới xuất hiện không nối vào nét của tay kia.
- **Dạy mẫu**: chọn ký tự, vẽ rồi bấm "Lưu mẫu" vài lần → game nhận nét chữ của bé chính xác hơn
  (`persistentDataPath/custom_templates.json`); có nút xóa mẫu (cũng có trong Cài đặt).
- **F1**: bảng kiểm thử — chọn ký tự mong đợi, vẽ 20 lần, xem tỉ lệ đúng và top-3 kết quả kèm điểm mỗi lần.

## 3. Bé tập vẽ: chủ đề → màn

| Chủ đề | Số màn |
|---|---|
| Chữ cái in hoa | 26 (A–Z) + 5 màn tự viết |
| Chữ cái tiếng Việt | 29 chữ in thường + 5 màn tự viết |
| Chữ số | 10 (0–9) + 3 màn tự viết |
| Hình học | 10 (thẳng, tròn, vuông, tam giác, chữ nhật, thoi, ngôi sao, trái tim, lục giác, trăng khuyết) |
| Con vật | 10 (cá, mèo, gà con, thỏ, rùa, ốc sên, bướm, chim, cua, sâu) — vẽ từng bước "Vẽ đầu → thân → …" |
| Đồ vật & thiên nhiên | 10 (nhà, cây, mặt trời, ô tô, thuyền, hoa, táo, ô, sao trên trời, cầu vồng) |

- **Vẽ theo hình mẫu**: hình mẫu mờ nằm bên dưới (không số thứ tự, không mũi tên); bé tự vẽ theo — bao nhiêu nét, thứ tự,
  hướng nào cũng được. HUD hiện "Đã tô được …%" nhưng màn KHÔNG tự kết thúc: bé bấm **✓** mới chấm cả bức.
  Chưa đạt → bức vẽ giữ nguyên, đoạn còn thiếu nhấp nháy cam, nét lạc ra ngoài rung rồi biến mất, bé vẽ tiếp (mỗi lần bấm ✓
  chưa đạt trừ nhẹ điểm). Nút **↶** xóa nét vừa vẽ, **↻** làm lại cả màn. Màn sau mở khi màn trước ≥ 1 sao.
- **Xem mẫu** (con mắt): bàn tay hoạt họa tự vẽ theo đúng thứ tự.
- **Màn tự viết**: không có nét mẫu, bé tự viết rồi giữ yên hoặc bấm ✓; kiểm tra bằng $P.
- **Độ khó** (Cài đặt): Dễ (dung sai rộng, hình mẫu đậm) · Vừa · Khó (dung sai hẹp, hình mẫu mờ, mảnh). Không có đồng hồ.
- **Phần thưởng**: 1–3 sao, pháo giấy, tô màu tươi bức vẽ, câu khen ngẫu nhiên, **sticker con vật** theo tổng sao
  (nút cúp ở màn chọn chủ đề). Nút bật/tắt âm thanh ở menu và khi chơi.
- Dữ liệu màn: JSON trong `Assets/Resources/Levels/`. Thêm màn: sửa `Tools/generate_levels.py` rồi chạy
  `python3 Tools/generate_levels.py` (hoặc sửa JSON trực tiếp). Tiến độ: `persistentDataPath/progress.json`,
  xóa trong Cài đặt → "Xóa tiến độ".

## 4. Điều khiển

| Cử chỉ (camera) | Hình tay | Gửi | Tác dụng |
|---|---|---|---|
| Vẽ | **Chụm** đầu ngón cái chạm đầu ngón trỏ (ngón khác tùy ý) | `draw` | Vẽ nét; thả ra = dừng; giữ yên cuối nét để nắn |
| Di chuyển | Duỗi **ngón trỏ** (một mình hoặc cùng ngón giữa), không chụm | `hover` | Di chuyển con trỏ, chọn nút (giữ 1 giây trên nút) |
| Xòe tay | Duỗi cả **5 ngón** | `palm` | Giữ 1 giây = **xóa hết** (Tự do) |
| Nắm tay | Gập hết 4 ngón | `fist` | Dừng vẽ |
| Không rõ | Tư thế khác / mất tay | `none` | Không làm gì |

Tự do + nút **2 tay**: hai bàn tay cùng dùng các cử chỉ trên, mỗi tay vẽ nét riêng.

Chuột: giữ chuột trái = vẽ, bấm để chọn. Chạm: chạm giữ = vẽ, chạm-thả trên nút = chọn, kéo để cuộn danh sách.
Phím: `ESC` / nút Back Android = lùi màn · `F1` = bảng kiểm thử nhận dạng · `F2` = nhãn debug.
Cài đặt (bánh răng): Âm thanh, Nhạc nền, Rung, Giảm chuyển động,
Điều khiển (Tự động / Camera / Chuột-Chạm), Độ khó, Độ khó bot, AI đoán khi vẽ, Tiến độ, Dạy mẫu.
Thao tác nguy hiểm (Xóa hết, Làm lại, Thoát app, xóa trong AR) phải **giữ nút 1 giây** (vòng cam chạy quanh nút).

---

## 5. Kiến trúc

```
 Desktop: PythonTracker/hand_tracker.py ── UDP JSON {detected,x,y,gesture,fps,ts,hands[]} ──┐
 Điện thoại: WebCamTexture → MediaPipe Hand Landmarker (plugin, #if MEDIAPIPE_PLUGIN) ┐│
            → GestureClassifier (port từ Python) + chống nhấp nháy 4 frame          ││
 ┌──────────────────────────────────────── Unity ─────────────────────────────────▼▼──────┐
 │ Input/  IHandInputSource: UdpHandSource · MediaPipePluginSource/Stub · PointerSource     │
 │         HandInput (chọn nguồn theo Cài đặt, CursorSmoother) → WorldPos, Gesture          │
 │ Core/   GameBootstrap · GameFlow · GameConfig · GameSettings · PlayArea (vùng vẽ world) │
 │ UI/     SafeAreaPanel · UIMetrics(9mm) · DwellButton · ScrollArea · IconFactory ·        │
 │         MainMenu · Settings · ThemeSelect · LevelSelect · PlayUI · Toolbar · TeachPanel  │
 │ Drawing/ DrawingManager → Stroke(LineRenderer) · FreeDrawMode (gom nhóm nét, giữ yên)    │
 │ Recognition/ StrokeFont · ShapeLibrary · PDollarRecognizer · RecognitionPipeline ·       │
 │              CustomTemplateStore        Shapes/ ShapeRecognizer · ShapeBeautifier ·      │
 │                                                 HoldDetector · StrokeMath                │
 │ Levels/ LevelData(JSON) · LevelRepository · ProgressData                                 │
 │ Play/   KidPlayController · StrokeJudge · GuideRenderer · DemoAnimator · Stickers        │
 │ Audio/SoundFX · Effects/Confetti, StarBurst · Evaluation/EvalLogger, RecognitionTestPanel│
 └──────────────────────────────────────────────────────────────────────────────────────────┘
```

### Thuật toán chính

| Thành phần | Thuật toán |
|---|---|
| Cử chỉ | Ngón duỗi nếu đầu ngón xa cổ tay hơn khớp PIP ×1.1; ngón cái duỗi nếu đầu ngón cái xa gốc ngón út; ổn định 4 frame |
| Làm mượt con trỏ | Lọc hàm mũ `p += a·(x − p)` (a quy đổi theo dt) + vùng chết + tăng a khi di chuyển nhanh |
| Hình 1 nét | Resample $1 → thẳng / kín → so sai số khớp tròn (CV bán kính), ellipse (PCA + bình phương tối thiểu), đa giác (RDP) |
| Chữ / hình nhiều nét | **$P Point-Cloud**: resample 32 điểm (mỗi nét ≥ 3 điểm cho dấu tiếng Việt), co theo cạnh lớn nhất, về trọng tâm, greedy cloud matching ε = 0.5 |
| Nắn | Ghép cặp nét theo trọng tâm, resample cùng số điểm, nội suy smoothstep 0.3s |
| Vẽ theo mẫu | Chấm CẢ BỨC khi bấm ✓: mỗi nét mẫu phải được tô ≥ 88/91/94% (Dễ/Vừa/Khó) và ≥ 72/80/86% mực nằm cách mẫu ≤ tol (tol = 6/4.8/3.6% đường chéo); điểm = 50·độ phủ + 30·độ chính xác + 20·(1 − lệch TB/tol) − 4·lần bấm ✓ chưa đạt; ≥ 85 ★★★, ≥ 70 ★★ |
| Vùng chơi | Camera ortho cao cố định; ContentRect = safe area − các thanh UI; `Fit()` co đều hình vào vùng |

### Thông số chỉnh trong `Assets/Scripts/Core/GameConfig.cs`

| Nhóm | Thông số |
|---|---|
| Input | `UdpPort`, `InputTimeout`, `SmoothingAlpha`, `DeadZone`, `FastMoveDistance`, `MobileCameraMargin`, `DwellWithMouse` |
| Vẽ | `MinPointDistance`, `Palette`, `BrushWidths`, `PalmClearHold`, `MaxPointsPerStroke` |
| Giữ yên | `HoldDuration` (+ lựa chọn `HoldDurationOptions`), `HoldRadius`, `HoldShowDelay`, `HoldMinStrokeLength` |
| Hình học | `LineStraightness`, `ClosedGapRatio`, `CircleMaxCV`, `EllipseMinAspect`, `RdpEpsilonRatio`, `RightAngleTolerance`, `SquareMin/MaxRatio`, `PolygonMaxError` |
| Chữ viết tay | `StrokeGroupTimeout`, `PDollarPoints`, `PDollarDistanceScale`, `PDollarAccept`, `GeometricAccept`, `PDollarOverGeometricMargin` |
| Bé tập vẽ | `TraceTolerance[]`, `TraceCoverage[]`, `GuideAlpha[]`, `GuideWidth[]`, `ShowStrokeNumbers[]` (theo Dễ/Vừa/Khó), `ChallengeTimerEnabled`, `LevelMaxHeight`, `KidStar3/2`, `RetryPenalty`, `FreeStar3/2`, `Praises`, `StickerThresholds` |
| Giao diện | `ReferenceResolution`, `MinButtonMm`, `MinButtonUnits`, `FallbackDpi`, `ToolbarButtonSize`, `DwellTime`, `PlayAreaPadding` |

---

## 6. Đánh giá và kiểm thử

- **CSV tự động**: `persistentDataPath/Evaluation/session_*/` — `perf.csv` (FPS, độ trễ theo `ts`),
  `recognition.csv` (kết quả nhận dạng + top-3), `challenge.csv` (chủ đề, màn, độ khó, điểm, sao, số lần vẽ lại).
- **Unit test** (Window → General → Test Runner → EditMode → Run All): ShapeRecognizer (dữ liệu nhiễu nhiều seed),
  StrokeMath, HoldDetector, **HandwritingRecognitionTests** (in bảng độ chính xác từng ký tự: dữ liệu sinh từ
  StrokeFont + xoay ±10°, co giãn 0.85–1.15, rung tay, đổi thứ tự/hướng nét), StrokeJudge (mô phỏng bé tô),
  LevelRepository (kể cả kiểm tra các file JSON thật), GestureClassifier (cùng dữ liệu với test Python),
  CameraCoords, Placement. Kết quả hiện tại của bộ nhận dạng: chữ in hoa 96.8%, chữ thường + tiếng Việt 98.2%,
  chữ số 100%, hình 90.7%.
- Python: `python -m unittest test_gesture_logic.py`.
- Đã dọn file không dùng (scene SampleScene, code "Vẽ theo mẫu" Phase 4 cũ, cache) — danh sách và lý do trong AGENTS.md mục "Dọn dẹp".
- Dọn dẹp sau khi có tài khoản (xóa code bị thay thế, gộp lưu trữ cục bộ vào `LocalStore`, một nguồn cấu hình máy chủ,
  `.gitignore`): [docs/cleanup-report.md](docs/cleanup-report.md).

`persistentDataPath`: macOS `~/Library/Application Support/DefaultCompany/VeCuChiTay/`,
Windows `%USERPROFILE%\AppData\LocalLow\DefaultCompany\VeCuChiTay\`, Android `/storage/emulated/0/Android/data/<id>/files/`.

## 7. Xử lý sự cố

| Hiện tượng | Cách xử lý |
|---|---|
| Nhãn debug luôn "Chuột" dù đã chạy Python | Kiểm tra cùng cổng 5052, tường lửa; Cài đặt → Điều khiển không đặt "Chuột" |
| "Không mở được cổng UDP 5052" | Cổng bị chiếm — đóng ứng dụng khác hoặc đổi `GameConfig.UdpPort` + `--port` |
| Lỗi `InvalidOperationException` về `UnityEngine.Input` | Active Input Handling = Both rồi khởi động lại Editor |
| Python: `module 'mediapipe' has no attribute 'solutions'` | Cài đúng `mediapipe==0.10.14` trong venv Python 3.10–3.12 |
| Nét vẽ không hiện trong bản build | Thêm shader `Sprites/Default` (hoặc `Universal Render Pipeline/2D/Sprite-Unlit-Default`) vào Graphics → Always Included Shaders |
| Điện thoại không dùng camera | Kiểm tra đã cài plugin + define `MEDIAPIPE_PLUGIN` + `hand_landmarker.bytes` trong StreamingAssets + đã cho quyền camera; xem Logcat `[MediaPipe]` |
