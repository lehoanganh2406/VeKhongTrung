# Vẽ Bằng Cử Chỉ Tay (VeCuChiTay)

Game vẽ trên không trung bằng ngón tay. **Python + MediaPipe Hands** theo dõi bàn tay qua webcam và gửi vị trí
đầu ngón trỏ + cử chỉ sang **Unity** qua UDP. Unity lo phần vẽ, giao diện và logic game.

- **Tự do**: vẽ tự do; giữ ngón tay **đứng yên** vài giây ở cuối nét → nét được nắn thành hình chuẩn
  (đường thẳng, tròn, ellipse, tam giác, tứ giác, chữ nhật, vuông).
- **Vẽ theo mẫu**: 9 màn (Thẳng, Tròn, Vuông, Tam giác, Ngôi sao, Trái tim, Ngôi nhà, Con cá, Chữ "A").
  Tô theo hình mẫu nét đứt trong 30 giây, được chấm điểm và nhận 1–3 sao.

Không có webcam? Game tự chuyển sang **chuột** sau 1 giây không nhận được dữ liệu UDP.

---

## 1. Cài đặt và chạy

### 1.1. Tracker Python (Python 3.10 – 3.12)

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

Tùy chọn:

| Tham số | Mặc định | Ý nghĩa |
|---|---|---|
| `--camera` | `0` | Chỉ số webcam (thử `1` nếu có nhiều camera) |
| `--port` | `5052` | Cổng UDP gửi tới Unity |
| `--margin` | `0.1` | Lề vùng hoạt động: phần giữa khung hình được ánh xạ ra toàn màn hình game, để chạm được mép màn hình |
| `--stable` | `4` | Số frame liên tiếp để xác nhận cử chỉ mới |
| `--complexity` | `1` | `0` = nhanh hơn, `1` = chính xác hơn |
| `--no-window` | | Không hiện cửa sổ debug |

Cửa sổ debug hiển thị khung xương bàn tay, cử chỉ (đã ổn định và thô), FPS. Nhấn **Q** (hoặc ESC) để thoát.

> macOS: lần đầu cần cấp quyền Camera cho Terminal/IDE (System Settings → Privacy & Security → Camera).
>
> `requirements.txt` ghim `mediapipe==0.10.14` (còn API `mp.solutions.hands`, có wheel cho Windows, macOS Intel/Apple Silicon và Linux, Python 3.9–3.12) cùng `numpy<2`.

Kiểm thử logic cử chỉ (không cần webcam):

```bash
python -m unittest test_gesture_logic.py
```

### 1.2. Unity (6000.3 / Unity 6.3)

1. Mở project bằng Unity Hub.
2. Mở scene bất kỳ (ví dụ `Assets/Scenes/SampleScene.unity`).
3. Tạo **GameObject rỗng** (Hierarchy → Create Empty), đặt tên tùy ý (ví dụ `Game`).
4. **Add Component → `GameBootstrap`** (đây là component *duy nhất* cần gắn).
5. Bấm **Play**. Camera, giao diện, các manager đều được dựng bằng code lúc chạy.

Thứ tự chạy Python trước hay Unity trước đều được. Nhãn debug góc trên phải cho biết nguồn input
(`Bàn tay (UDP)` hay `Chuột (dự phòng)`), cử chỉ, FPS tracker/game và độ trễ.

> **Active Input Handling** đã được đặt thành **Both** (Project Settings → Player → Other Settings) để dùng
> Input Manager cũ cho chuột. Nếu Unity hỏi khởi động lại Editor thì chọn Yes. Code vẫn chạy được nếu chỉ bật
> Input System mới (lớp `InputCompat` tự chuyển).

### 1.3. Điện thoại (Android / iOS)

1. Menu **AirDraw → Configure Mobile Build** (cấu hình Player Settings: Android min API 25 — mức tối thiểu
   Unity 6.3 hỗ trợ, IL2CPP, ARM64, chỉ xoay ngang, quyền camera; iOS: mô tả quyền camera tiếng Việt).
2. File → Build Profiles → chọn Android → Switch Platform → cắm điện thoại (bật USB debugging) → **Build And Run**.
3. Không có plugin MediaPipe thì game chơi hoàn toàn bằng **chạm**: chạm giữ để vẽ, chạm nút để chọn.

Giao diện tự co giãn theo mọi màn hình (4:3, 16:9, 19.5:9), tránh tai thỏ (safe area), nút tối thiểu ~9 mm.
Cài đặt (biểu tượng bánh răng ở menu): chọn nguồn điều khiển **Tự động / Camera / Chuột-Chạm**, bật/tắt âm thanh.

---

## 2. Chế độ Tự do: nhận dạng hình và chữ viết tay

- Vẽ một hình hoặc viết một chữ (có thể nhiều nét — các nét cách nhau không quá 1.5 giây được gom thành một nhóm),
  rồi **giữ yên** ngón tay ở cuối nét cuối cùng → cả nhóm được nắn thành nét chuẩn đẹp, đặt đúng chỗ, kèm nhãn
  "Chữ A" / "Số 5" / "Ngôi sao". Không nhận ra thì giữ nét gốc và hiện "Chưa nhận ra, thử lại nhé!".
- Nhận dạng được: hình cơ bản (thẳng, tròn, ellipse, tam giác, tứ giác, chữ nhật, vuông), ngôi sao, trái tim, mũi tên,
  hình thoi, ngũ giác, lục giác, trăng khuyết, dấu tích, dấu cộng, đám mây, giọt nước; chữ in hoa A–Z, chữ thường a–z,
  29 chữ cái tiếng Việt (ă â đ ê ô ơ ư), chữ số 0–9.
- Thuật toán: 1 nét → nhận dạng hình học; còn lại → **$P Point-Cloud Recognizer** (không phụ thuộc thứ tự, hướng nét).
- **Dạy mẫu** (Cài đặt → Mở bảng Dạy mẫu): chọn ký tự, vẽ rồi bấm "Lưu mẫu" vài lần để game nhận nét chữ của bé
  chính xác hơn; có nút xóa mẫu.
- **F1**: bảng kiểm thử — chọn ký tự mong đợi, vẽ 20 lần, xem tỉ lệ đúng và top-3 kết quả mỗi lần.
- Thanh công cụ (tự xếp dọc/ngang): Màu · Độ dày · Hoàn tác · Xóa hết · Lưu ảnh (PNG đúng độ phân giải màn hình,
  lưu trong `persistentDataPath/Drawings`) · Thời gian giữ yên (1.5/2/3s) · **Tự nhận** (bật/tắt nắn hình) ·
  **Loại nhận dạng** (Hình / Chữ / Cả hai) · **Dạy mẫu** · Menu.

## 2a. Chế độ Bé tập vẽ (chủ đề → màn)

Menu → **Vẽ theo mẫu** → chọn **chủ đề** → chọn **màn** (màn sau mở khi màn trước đạt ≥ 1 sao):

| Chủ đề | Số màn |
|---|---|
| Chữ cái in hoa | 26 (A–Z) + 5 màn tự viết |
| Chữ cái tiếng Việt | 29 chữ in thường + 5 màn tự viết |
| Chữ số | 10 (0–9) + 3 màn tự viết |
| Hình học | 10 (thẳng, tròn, vuông, tam giác, chữ nhật, thoi, ngôi sao, trái tim, lục giác, trăng khuyết) |
| Con vật | 10 (cá, mèo, gà con, thỏ, rùa, ốc sên, bướm, chim, cua, sâu) — vẽ từng bước |
| Đồ vật & thiên nhiên | 10 (nhà, cây, mặt trời, ô tô, thuyền, hoa, táo, ô, sao trên trời, cầu vồng) |

Cách chơi (dành cho trẻ em):
- **Tô theo từng nét**: nét cần vẽ sáng lên, có số thứ tự và mũi tên chỉ hướng; nét chưa tới mờ đi. Vẽ đúng → nét
  chuyển xanh kèm tiếng "ting" và sang nét tiếp; lệch nhiều → nét rung nhẹ, bé vẽ lại nét đó (không phạt nặng).
- **Xem mẫu** (biểu tượng con mắt): bàn tay hoạt họa tự vẽ mẫu theo đúng thứ tự.
- **Màn tự viết** (cuối các chủ đề chữ / số): không có nét mẫu, bé tự viết rồi giữ yên hoặc bấm ✓; game kiểm tra
  bằng bộ nhận dạng $P.
- **Độ khó** (Cài đặt): Dễ (dung sai rộng, nét mẫu đậm) · Vừa · Khó (nét mẫu mờ, ẩn số thứ tự). Không có đồng hồ.
- **Phần thưởng**: 1–3 sao, pháo giấy, bức vẽ được tô màu tươi, câu khen ngẫu nhiên, **sticker con vật** mở theo
  tổng số sao (nút cúp ở màn chọn chủ đề).

Dữ liệu màn là JSON trong `Assets/Resources/Levels/` — thêm màn bằng cách sửa `Tools/generate_levels.py` rồi chạy
`python3 Tools/generate_levels.py` (hoặc sửa JSON trực tiếp). Tiến độ lưu ở `persistentDataPath/progress.json`;
xóa trong Cài đặt → "Xóa tiến độ".

## 2b. Điều khiển

### Bảng cử chỉ

| Cử chỉ | Hình tay | Gửi | Tác dụng |
|---|---|---|---|
| Vẽ | Chỉ duỗi **ngón trỏ** (ngón cái tùy ý) | `draw` | Vẽ nét; giữ yên cuối nét để nắn hình |
| Di chuyển | Duỗi **ngón trỏ + ngón giữa** | `hover` | Di chuyển con trỏ không vẽ, chọn nút |
| Xòe tay | Duỗi cả **5 ngón** | `palm` | Giữ 1 giây = **xóa hết** (chế độ Tự do) |
| Nắm tay | Gập hết 4 ngón | `fist` | Dừng vẽ |
| Không rõ | Các tư thế khác / mất tay | `none` | Không làm gì |

Màu chấm con trỏ: xanh lá = vẽ, xanh dương = di chuyển, vàng = xòe tay, đỏ = nắm tay, mờ = không có tay.

### Chọn nút
Giữ con trỏ trên nút **1 giây** (vòng tiến trình hiện quanh con trỏ) hoặc **bấm chuột trái**.

### Chuột (dự phòng)
Giữ **chuột trái** = vẽ, thả = di chuyển.

### Phím tắt
| Phím | Chức năng |
|---|---|
| `ESC` | Về menu chính |
| `F1` | Bật/tắt bảng **Kiểm thử nhận dạng** |
| `F2` | Ẩn/hiện nhãn debug |

---

## 3. Kiến trúc

```
 ┌──────────────────────────── PythonTracker/hand_tracker.py ─────────────────────────────┐
 │ Webcam ─► lật gương ─► MediaPipe Hands (21 landmark) ─► gesture_logic.classify()      │
 │                                            │                    │                      │
 │                       landmark 8 (x, 1-y) ─┘     GestureStabilizer (ổn định 4 frame)   │
 │                                            └──────────┬─────────┘                      │
 │              JSON {"detected","x","y","gesture","fps","ts"}  ── UDP 127.0.0.1:5052 ──┐ │
 └──────────────────────────────────────────────────────────────────────────────────────┼─┘
                                                                                        │
 ┌──────────────────────────────────── Unity ───────────────────────────────────────────▼─┐
 │ Input/   UDPReceiver (thread nền, giữ gói mới nhất, có lock)                          │
 │            └► HandInput (parse JSON trên main thread, CursorSmoother, chuột dự phòng) │
 │                   │  WorldPosition, ScreenPosition, Gesture, Source, FPS, LatencyMs    │
 │      ┌────────────┼──────────────────────┬───────────────────────────┐                 │
 │      ▼            ▼                      ▼                           ▼                 │
 │ UI/ CursorView  DwellButton/UIHitTest  Drawing/DrawingManager ─► Stroke(LineRenderer)  │
 │     DebugOverlay MainMenu, Toolbar,       │ StrokeStarted/Ended                        │
 │                  ChallengeUI, Toast       ├──────────────────────┐                     │
 │                                           ▼                      ▼                     │
 │                         Drawing/FreeDrawMode            Challenge/ChallengeManager     │
 │                          ├ Shapes/HoldDetector           ├ TemplateLibrary (9 màn)     │
 │                          ├ Shapes/ShapeRecognizer         ├ TemplateRenderer           │
 │                          │   └ Shapes/StrokeMath          ├ ScoreCalculator            │
 │                          ├ Shapes/ShapeBeautifier         ├ HeatmapRenderer            │
 │                          └ PngExporter                    └ ProgressStore (PlayerPrefs)│
 │                                                                                        │
 │ Core/ GameBootstrap (dựng mọi thứ) · GameFlow (Menu ↔ Tự do ↔ Theo mẫu) · GameConfig   │
 │ Audio/SoundFX · Effects/StarBurst · Evaluation/EvalLogger (CSV), RecognitionTestPanel  │
 └────────────────────────────────────────────────────────────────────────────────────────┘
```

### Cấu trúc thư mục

```
PythonTracker/
  hand_tracker.py         webcam + MediaPipe + gửi UDP + cửa sổ debug
  gesture_logic.py        phân loại cử chỉ, bộ ổn định 4 frame (không phụ thuộc OpenCV/MediaPipe)
  test_gesture_logic.py   unit test Python
  requirements.txt
Assets/Scripts/            (assembly VeCuChiTay.asmdef)
  Core/       GameBootstrap, GameFlow, GameConfig, RenderUtil
  Input/      UDPReceiver, HandInput, CursorSmoother, HandPacket, GestureType, InputCompat
  Drawing/    DrawingManager, Stroke, FreeDrawMode, PngExporter
  Shapes/     StrokeMath, ShapeRecognizer, ShapeResult, ShapeBeautifier, HoldDetector
  Challenge/  TemplateShape, TemplateLibrary, TemplateRenderer, ScoreCalculator, HeatmapRenderer,
              ChallengeManager, ProgressStore
  UI/         UIFactory, DwellButton, UIHitTest, CursorView, DebugOverlay, ToastUI,
              MainMenuUI, ToolbarUI, ChallengeUI
  Audio/      SoundFX            Effects/ StarBurst
  Evaluation/ EvalLogger, RecognitionTestPanel
Assets/Tests/EditMode/     unit test NUnit (ShapeRecognizer, StrokeMath, HoldDetector, ScoreCalculator)
```

---

## 4. Thuật toán chính

| Thành phần | Thuật toán |
|---|---|
| Phân loại cử chỉ | Ngón duỗi nếu đầu ngón xa cổ tay hơn khớp PIP ×1.1 (không phụ thuộc xoay tay); ngón cái duỗi nếu đầu ngón cái xa gốc ngón út |
| Chống nhấp nháy | Cử chỉ chỉ đổi khi cử chỉ mới lặp lại 4 frame liên tiếp |
| Làm mượt con trỏ | Lọc hàm mũ `p += a·(x − p)` (a quy đổi theo dt) + vùng chết + tăng a khi di chuyển nhanh |
| Thêm điểm nét | Chỉ thêm khi di chuyển > `MinPointDistance` |
| Giữ yên | Điểm neo + bán kính `HoldRadius`; ở trong vòng tròn đủ `HoldDuration` → kích hoạt; cắt điểm rung từ lúc bắt đầu giữ |
| Nhận dạng | Resample $1 → thẳng (đầu–cuối/độ dài > 0.9) → kín (< 20%) → so sánh sai số khớp: tròn (CV bán kính < 0.18), ellipse (PCA + bình phương tối thiểu), đa giác (Ramer–Douglas–Peucker, bỏ đỉnh thẳng hàng, giảm đỉnh tham lam) → 3 đỉnh tam giác, 4 đỉnh tứ giác / chữ nhật (90±15°) / vuông (tỉ lệ 0.85–1.15) |
| Nắn hình | Resample nét gốc và hình chuẩn về cùng số điểm, nội suy (smoothstep) trong 0.3s |
| Chấm điểm | accuracy = 100·(1 − d̄ / (0.12·S)); coverage = % điểm mẫu có nét đi qua trong 0.05·S; score = 0.7·acc + 0.3·cov (S = đường chéo khung bao mẫu). ≥85 ★★★, ≥65 ★★, ≥40 ★ |

Mọi ngưỡng đều nằm trong `Assets/Scripts/Core/GameConfig.cs`.

---

## 5. Đánh giá và kiểm thử

### Ghi CSV tự động
Mỗi lần chạy tạo thư mục `Application.persistentDataPath/Evaluation/session_yyyyMMdd_HHmmss/`:

| File | Nội dung |
|---|---|
| `perf.csv` | Mỗi giây: nguồn input, FPS game, FPS tracker, độ trễ trung bình/lớn nhất (ms, theo trường `ts`), số gói/giây, cử chỉ |
| `recognition.csv` | Mỗi lần nhận dạng: ngữ cảnh (free/test), do giữ yên hay không, hình mong đợi, kết quả, độ tin cậy, đúng/sai, số đo trung gian; dòng `test_summary` cho mỗi đợt 20 lần |
| `challenge.csv` | Mỗi màn: chủ đề, id màn, loại, độ khó, điểm, số sao, số lần vẽ lại, thời gian |

Đường dẫn `persistentDataPath`:
- macOS: `~/Library/Application Support/<CompanyName>/VeCuChiTay/`
- Windows: `%USERPROFILE%\AppData\LocalLow\<CompanyName>\VeCuChiTay\`

(Ảnh PNG lưu trong thư mục con `Drawings/`. Đường dẫn chính xác cũng được in ra Console.)

> Độ trễ = thời điểm Unity xử lý gói − thời điểm Python chụp frame (cùng một máy nên dùng chung đồng hồ).

### Bảng kiểm thử nhận dạng (F1)
Nhấn **F1** (tự vào chế độ Tự do) → chọn hình mong đợi → vẽ 20 lần. Bảng hiện số lần, số đúng, tỉ lệ đúng
và phân bố kết quả nhận dạng. Mỗi nét mới sẽ xóa nét cũ cho gọn.

### Unit test
- Unity: **Window → General → Test Runner → EditMode → Run All**
  (test ShapeRecognizer với dữ liệu nhiễu nhiều seed, StrokeMath, HoldDetector, ScoreCalculator/TemplateLibrary).
- Python: `python -m unittest test_gesture_logic.py`.

---

## 6. Xử lý sự cố

| Hiện tượng | Cách xử lý |
|---|---|
| Nhãn debug luôn ghi "Chuột (dự phòng)" | Kiểm tra tracker đang chạy, cùng cổng 5052; tường lửa có thể hỏi quyền lần đầu |
| Console: "Không mở được cổng UDP 5052" | Cổng đang bị chiếm (một Unity/ứng dụng khác) — đóng ứng dụng đó hoặc đổi `GameConfig.UdpPort` và `--port` |
| Lỗi `InvalidOperationException` về `UnityEngine.Input` | Đặt Active Input Handling = Both rồi khởi động lại Editor |
| Python báo `module 'mediapipe' has no attribute 'solutions'` | Cài đúng `mediapipe==0.10.14` trong venv Python 3.10–3.12 |
| Không mở được webcam | Thử `--camera 1`, cấp quyền Camera, đóng ứng dụng khác đang dùng webcam |
| Nét vẽ không hiện trong bản build | Thêm shader `Sprites/Default` (hoặc `Universal Render Pipeline/2D/Sprite-Unlit-Default`) vào Project Settings → Graphics → Always Included Shaders |
