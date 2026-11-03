# AGENTS.md — Đặc tả dự án "Vẽ Cử Chỉ Tay" (VeCuChiTay)

Tài liệu tóm tắt đặc tả để các lần làm việc sau (người hoặc AI agent) dùng lại.

## Mô tả
Game vẽ trên không trung bằng cử chỉ ngón tay. Python (MediaPipe Hands) theo dõi bàn tay, gửi vị trí
đầu ngón trỏ + cử chỉ sang Unity qua UDP. Unity lo vẽ, giao diện, logic game.
- **Tự do**: vẽ tự do; giữ ngón tay đứng yên N giây cuối nét → nét được nắn thành hình chuẩn
  (thẳng, tròn, ellipse, tam giác, chữ nhật/vuông).
- **Vẽ theo mẫu**: hiện hình mẫu nét đứt mờ, người chơi tô theo, chấm điểm và hiện 1–3 sao.

## Môi trường
- Unity **6000.3.22f1** (Unity 6.3), URP 2D. C# LangVersion 9.
- Project có cả Input System package; `activeInputHandler` đặt = 2 (Both) để dùng Input Manager cũ.
  Code đọc chuột/phím qua `InputCompat` (ưu tiên Input cũ, tự rơi về Input System nếu chỉ bật cái mới).
- Python 3.10–3.12, `opencv-python`, `mediapipe` (API `mp.solutions.hands`).

## Giao thức UDP (127.0.0.1:5052)
Mỗi frame một gói JSON:
`{"detected": true, "x": 0.52, "y": 0.31, "gesture": "draw", "fps": 28.5, "ts": <unix ms>}`
- x,y = landmark 8 (đầu ngón trỏ) chuẩn hóa 0–1, ảnh đã lật gương, **y đã lật (0 = dưới)**.
- gesture: `draw` (chỉ trỏ duỗi), `hover` (trỏ + giữa), `palm` (5 ngón), `fist` (nắm), `none`.
  Cử chỉ chỉ đổi khi ổn định 4 frame liên tiếp.

## Cấu trúc
```
PythonTracker/  hand_tracker.py, gesture_logic.py, test_gesture_logic.py, requirements.txt
Assets/Scripts/ (assembly VeCuChiTay.asmdef)
  Core/       GameBootstrap (component DUY NHẤT gắn vào scene), GameConfig, GameFlow, RenderUtil...
  Input/      UDPReceiver (thread nền), HandInput (tay/chuột dự phòng), CursorSmoother, InputCompat
  Drawing/    DrawingManager, Stroke (LineRenderer), FreeDrawMode, PngExporter
  Shapes/     StrokeMath, ShapeRecognizer, ShapeBeautifier, HoldDetector, ShapeResult
  Challenge/  TemplateLibrary, TemplateRenderer, ScoreCalculator, ChallengeManager, ProgressStore
  UI/         UIFactory, DwellButton, CursorView, Toolbar, MainMenu, ...
  Audio/ Effects/ Evaluation/  (Phase 5)
Assets/Tests/EditMode/  unit test NUnit (ShapeRecognizer...)
```

## Quy tắc bắt buộc
- Camera orthographic. UI = `UnityEngine.UI.Text` legacy dựng bằng code. KHÔNG TextMeshPro, KHÔNG prefab,
  KHÔNG sửa file scene. Font: `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`, dự phòng `"Arial.ttf"`.
- Input Manager cũ cho chuột. `Application.runInBackground = true`. Không gọi Unity API từ thread nền.
- Thông số chỉnh được nằm trong `static class GameConfig`. Chữ giao diện tiếng Việt.
- Class nhỏ, comment tiếng Việt giải thích thuật toán (để viết báo cáo).
- HandInput tự chuyển sang CHUỘT nếu >1s không có UDP: giữ chuột trái = draw, còn lại = hover.
- DwellButton: giữ con trỏ trên nút 1s (có vòng tiến trình) hoặc bấm chuột.

## Các phase
1. **Input**: tracker Python, UDPReceiver, HandInput, CursorSmoother (exponential + dead zone),
   chấm con trỏ đổi màu theo cử chỉ, nhãn debug (nguồn input, cử chỉ, FPS).
2. **Tự do**: vẽ khi "draw" (thêm điểm khi di chuyển > minPointDistance, kết thúc nét khi đổi cử chỉ).
   Menu chính (Tự do / Vẽ theo mẫu / Thoát). Thanh công cụ trái: 5 màu, 3 độ dày, Hoàn tác, Xóa hết,
   Lưu ảnh PNG (persistentDataPath), Menu. Xòe tay giữ 1s = xóa hết. Không vẽ khi con trỏ trên thanh công cụ.
3. **Giữ yên để nắn hình**: HoldDetector (holdRadius, holdDuration 1.5/2/3s, vòng tiến trình, cắt điểm rung).
   ShapeRecognizer: thẳng (đầu–cuối/độ dài > 0.9), kín (đầu–cuối < 20% độ dài), tròn (CV bán kính < 0.18),
   ellipse (khớp ellipse theo trục tốt hơn), RDP 3 đỉnh tam giác / 4 đỉnh tứ giác (90±15° chữ nhật,
   tỉ lệ 0.85–1.15 vuông). ShapeBeautifier morph 0.3s + nhãn "Hình tròn ✓" 1s. Unit test EditMode.
4. **Vẽ theo mẫu**: 9 màn (Thẳng, Tròn, Vuông, Tam giác, Ngôi sao, Trái tim, Ngôi nhà, Con cá, Chữ "A").
   Nét đứt mờ, chấm xanh điểm đầu, mũi tên hướng. Đếm ngược 3-2-1, đồng hồ 30s, Hoàn thành/Làm lại.
   score = 0.7*accuracy + 0.3*coverage; ≥85 ★★★, ≥65 ★★, ≥40 ★. Heatmap xanh/vàng/đỏ.
   PlayerPrefs lưu sao, ≥1 sao mở màn tiếp.
5. **Hoàn thiện**: âm thanh sinh bằng code, particle khi 3 sao, CSV đánh giá (FPS, độ trễ theo ts,
   nhận dạng, điểm), bảng test F1 (20 lần/hình, tỉ lệ đúng), README.md.

## Quy trình
- Sau mỗi phase: rà lỗi biên dịch, chạy test nếu được, `git commit -m "Phase X: ..."`.
- Kiểm tra biên dịch ngoài Editor: dùng `dotnet <Unity>/Resources/Scripting/DotNetSdkRoslyn/csc.dll`
  với các HintPath lấy từ file .csproj do Unity sinh.
