# AGENTS.md — Đặc tả dự án "Lớp Vẽ Của Bé" (mã dự án VeCuChiTay, trước đây tên "Vẽ Cử Chỉ Tay")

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
- gesture: `draw` (CHỤM đầu cái + đầu trỏ: khoảng cách / cỡ tay (cổ tay→gốc ngón giữa) < 0.33, đang vẽ < 0.45 — ngưỡng trễ;
  ngón trỏ không quặp sát gốc > 0.2 cỡ tay — bàn tay khép vẫn nhận), `hover` (ngón trỏ duỗi, có/không ngón giữa, không chụm), `palm` (5 ngón), `fist` (nắm), `none`.
  `classify(lm, prev)` / `GestureClassifier.Classify(lm, prev)` nhận cử chỉ đang giữ (stabilizer.current) cho ngưỡng trễ.
  Cử chỉ chỉ đổi khi ổn định 4 frame liên tiếp.
- (Vẽ hai tay) thêm `"hands": [{"id","x","y","gesture"}, ...]` — mọi tay thấy được (`--hands 2` mặc định), id = 0 trái /
  1 phải theo handedness MediaPipe (`gesture_logic.hand_ids`), mỗi tay một GestureStabilizer. x/y/gesture chính = tay đầu.
  Gói cũ không có `hands` vẫn đọc được (một tay).

## Cấu trúc
```
PythonTracker/  hand_tracker.py, gesture_logic.py, test_gesture_logic.py, requirements.txt
Assets/Scripts/ (assembly VeCuChiTay.asmdef)
  Core/       GameBootstrap (dịch vụ, scene Boot), GameScene (nối scene Main), GameConfig, GameFlow, RenderUtil...
  Input/      UDPReceiver (thread nền), HandInput (tay/chuột dự phòng), CursorSmoother, InputCompat
  Drawing/    DrawingManager, Stroke (LineRenderer), FreeDrawMode, PngExporter
  Shapes/     StrokeMath, ShapeRecognizer, ShapeBeautifier, HoldDetector, ShapeResult
  (Challenge/ của Phase 4 đã xóa — thay bằng Play/KidPlayController; xem mục "Dọn dẹp")
  UI/         UIFactory, DwellButton, CursorView, Toolbar, MainMenu, ...
  Audio/ Effects/ Evaluation/  (Phase 5)
Assets/Tests/EditMode/  unit test NUnit (ShapeRecognizer...)
```

## Quy tắc bắt buộc
- (v4: UI nằm sẵn trong scene/prefab — xem mục "Nâng cấp v4" cuối file; quy tắc "không prefab/không sửa scene" bên dưới đã bỏ.)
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

---

# Nâng cấp v2 (Phase A–F): chữ viết tay, chủ đề cho trẻ em, điện thoại

## Mục tiêu
1. Tự do: nhận dạng thêm nhiều hình + CHỮ CÁI / CHỮ SỐ viết tay (nhóm nhiều nét), nắn thành nét chuẩn + nhãn "Chữ A".
2. Thử thách cho TRẺ EM: Chủ đề → nhiều màn (chữ in hoa, chữ tiếng Việt, số, hình học, con vật, đồ vật).
3. Build điện thoại (Android trước, iOS sau), giao diện responsive.

## Trạng thái
- [x] Phase A: input đa nền tảng + responsive
- [x] Phase B: $P + StrokeFont + gom nhóm nét + Dạy mẫu
- [x] Phase C: ThemeData/LevelData JSON (Assets/Resources/Levels), tiến độ JSON
- [x] Phase D: trải nghiệm trẻ em (vẽ theo hình mẫu, Xem mẫu, độ khó, phần thưởng)
- [x] Phase E: thanh công cụ Tự do (Tự nhận dạng, loại nhận dạng, Dạy mẫu)
- [x] Phase F: MediaPipePluginSource (#if MEDIAPIPE_PLUGIN) + GestureClassifier C#

## Kiến trúc input (Phase A)
- `IHandInputSource` {Name, IsAvailable, HasData, Detected, ViewportPos, Gesture, NeedsSmoothing, SupportsDwell, Fps, LatencyMs, Tick, Shutdown}.
- Nguồn: `UdpHandSource` (desktop + Python), `PointerSource` (chuột / CHẠM: chạm giữ = draw),
  `MediaPipePluginSource` (bản rỗng khi chưa có define `MEDIAPIPE_PLUGIN`).
- `HandInput` chọn nguồn theo `GameSettings.inputMode` (Auto / Camera / Pointer): nguồn camera có dữ liệu được ưu tiên,
  chuột/chạm là dự phòng. Giữ API cũ: `Instance, Gesture, WorldPosition, ScreenPosition, PointerVisible, Source`.
- `InputCompat`: Pointer (chạm đầu tiên hoặc chuột) Down/Held/Up, ScrollDelta, KeyDown; legacy Input ưu tiên, rơi về Input System.
- `DwellButton`: chuột/chạm kích hoạt khi THẢ trên nút (cho phép kéo cuộn), bàn tay kích hoạt bằng dwell; có `ClipRect`, hiệu ứng nảy.

## Responsive (Phase A)
- Canvas ScaleWithScreenSize 1920x1080 match 0.5; mọi UI nằm trong `SafeAreaPanel` (GameScene.UIRoot / OverlayRoot).
- `UIMetrics.MinTouch` = max(MinButtonUnits, 9 mm theo Screen.dpi, dự phòng 160 dpi) quy ra đơn vị canvas.
- `PlayArea`: camera ortho chiều cao cố định; `ContentRect` = safe area trừ các panel đã `RegisterOccluder` đang hiện;
  `Fit(designRect)` → `Placement` (co đều + tịnh tiến). Sự kiện `Changed` khi màn hình/safe area/panel đổi.
- `ToolbarUI`: nút biểu tượng (IconFactory vẽ bằng code), tự chọn xếp dọc (trái) hay ngang (dưới), nhiều cột/hàng.
- Mobile: khóa xoay ngang, targetFrameRate 60, không tắt màn hình; Stroke dùng buffer Vector3 + giới hạn điểm.
- `GameSettings` (persistentDataPath/settings.json): inputMode, difficulty, soundOn, autoRecognize, recognizeKind, holdDuration.
- Editor: menu **AirDraw/Configure Mobile Build** (Assets/Editor). Android min API **25** (Unity 6.3 không còn hỗ trợ 24),
  IL2CPP, ARM64, landscape; quyền CAMERA chèn vào manifest bởi `AndroidCameraPermissionPostprocessor`; iOS camera usage tiếng Việt.

## Nhận dạng chữ viết tay (Phase B) — Assets/Scripts/Recognition/
- `StrokeFont`: Glyph {Id "U:A"/"L:ă"/"D:5"/"S:star", Symbol, Display "Chữ A"/"Số 5", Kind, Strokes, Alternates}.
  Tọa độ: baseline 0, cao chữ hoa/số 1, x-height 0.6, nét xuống −0.4. Thứ tự + hướng nét theo cách dạy viết.
  Có A–Z, a–z, 0–9, 29 chữ tiếng Việt (ă â đ ê ô ơ ư: dấu là nét riêng). `ConfusableGroups` (O/o/0/tròn, C/c, ...).
- `ShapeLibrary`: hình cơ bản (line, circle, ellipse, triangle, square, rectangle, quad) + mở rộng
  (star, heart, arrow, diamond, pentagon, hexagon, crescent, check, plus, cloud, drop).
- `PDollarRecognizer`: $P (resample 32, mỗi nét ≥ 3 điểm cho dấu tiếng Việt, co theo cạnh lớn nhất, về trọng tâm,
  greedy cloud match ε=0.5). Điểm = 1 − (khoảng cách TB có trọng số)/PDollarDistanceScale.
- `RecognitionPipeline.Shared.Recognize(strokes, RecognizeKind)`: 1 nét → ShapeRecognizer (trừ khi $P thấy hình mở rộng
  tốt hơn rõ rệt) → $P (lọc Hình/Chữ/Cả hai) → dưới `PDollarAccept` (0.72) = chưa nhận ra.
  Template: nét chuẩn + Alternates + biến thể co ngang 0.75/1.3 + nghiêng 0.25 (chữ) + mẫu đã dạy.
- `CustomTemplateStore`: mẫu tự dạy (persistentDataPath/custom_templates.json). `TeachPanel` (Cài đặt → Dạy mẫu).
- `FreeDrawMode`: gom nhóm nét (`StrokeGroupTimeout` 1.5s), giữ yên → nhận dạng cả nhóm → `ShapeBeautifier.MorphGroup`
  (ghép cặp nét theo trọng tâm) + nhãn 1.5s; nhóm hết hạn → nhận dạng để log/F1 (sự kiện `GroupRecognized`).
- F1: `RecognitionTestPanel` chọn bất kỳ ký tự (GlyphPicker cuộn được), hiện top-3 + điểm.
- UI mới: `ScrollArea` (kéo/lăn/con trỏ tay ở mép), `GlyphPicker`, `ConfirmDialog`.
- Nét được làm sạch trước (StrokeCleaner: nối nét đứt, bỏ chấm lạc, làm mượt, cắt móc, RDP).
- Test: `HandwritingRecognitionTests` in bảng độ chính xác từng ký tự (dữ liệu nhiễu: xoay ±10°, co 0.85–1.15,
  rung, đổi thứ tự/hướng nét). Kết quả hiện tại: in hoa 95.7% (33 chữ, gồm Ă Â Đ Ê Ô Ơ Ư; Ă/Â hay nhầm nhau),
  thường+Việt 98.2%, số 100%, hình 93.1% (30 hình: thêm bình hành, nửa tròn, dấu bằng, tia chớp, xoắn ốc, gợn sóng, ziczac,
  vô cực, mặt cười, ngôi nhà, con cá, mặt trời).
- Kiểm tra ngoài Editor: runner reflection (scratchpad) nạp UnityEngine.CoreModule dưới .NET 6 của Unity — chỉ chạy
  được code không gọi API native (không Application.persistentDataPath, Debug.Log...).

## Chủ đề & màn chơi (Phase C) — Assets/Scripts/Levels/, Assets/Resources/Levels/
- JSON (JsonUtility): `ThemeData {id, name, color #RRGGBB, icon, order, sticker, levels[]}`,
  `LevelData {id, name, type trace|free, source "glyph:U:A"|"shape:S:star", target (free), difficulty 1..3, hint, strokes[]}`,
  `StrokeData {hint, segments[]}`, `SegmentData {type polyline|arc|bezier, points[], cx, cy, rx, ry, start, end}`.
- Sinh JSON: `python3 Tools/generate_levels.py` (nguồn thiết kế con vật / đồ vật). 6 chủ đề, 108 màn:
  in hoa 26+5 tự viết, tiếng Việt 29+5, số 10+3, hình học 10, con vật 10, đồ vật & thiên nhiên 10.
- `LevelRepository` (Resources.LoadAll("Levels") → `Build()` kiểm tra + giải nét; màn lỗi bị bỏ qua, ghi `LastErrors`).
  `LevelDefinition {Id, Name, Type, TargetId, Strokes, StrokeHints, Index, Theme, Next}`.
- `ProgressData` (persistentDataPath/progress.json): sao từng màn, sticker; màn đầu luôn mở, màn i mở khi màn i−1 ≥ 1 sao.
  Cài đặt → "Xóa tiến độ" (ConfirmDialog).
- Màn hình: `ThemeSelectUI` (thẻ màu, tổng sao) → `LevelSelectUI` (lưới cuộn, khóa, sao) → chơi. `GameFlow` + ESC lùi.

## Trải nghiệm trẻ em (Phase D) — Assets/Scripts/Play/
- `KidPlayController` (thay ChallengeManager cũ): Trace = tô TỪNG NÉT theo thứ tự; FreeCheck = tự viết, kiểm tra bằng
  RecognitionPipeline (Letters) — đúng nếu top-1 cùng nhóm dễ nhầm với target. Không có đồng hồ (GameConfig.ChallengeTimerEnabled).
- (Cập nhật) Trace = TỰ VẼ theo hình mẫu: không chấm từng nét, không tự kết thúc; bấm ✓ → `StrokeJudge.JudgeDrawing` chấm cả
  bức: MinStrokeCoverage ≥ TraceCoverage[độ khó] (mỗi nét mẫu) và Precision ≥ TracePrecision[độ khó] (mực sát mẫu, chặn tô
  nguệch ngoạc); tol = TraceTolerance·đường chéo. Chưa đạt: giữ bức vẽ, `GuideRenderer.HighlightMissing` (cam, 3s), nét lạc
  (StrayStrokes, chỉ số theo danh sách đưa vào) rung + xóa, _retries++. Điểm = 50·phủ + 30·chính xác + 20·(1−lệch/tol) −
  RetryPenalty·lần; KidStar3/2 = 85/70. HUD thêm nút ↶ (UndoClicked); hàng nút phải dùng PlaceNow.
- `GuideRenderer`: cả hình mẫu một màu mờ (không chấm đầu / số / mũi tên). Độ khó: Dễ (đậm, dày), Vừa, Khó (mờ, mảnh).
- `DemoAnimator`: "Xem mẫu" — bàn tay vẽ theo thứ tự. `PlayUI`: HUD biểu tượng + bảng kết quả (sao nảy).
- Phần thưởng: `Confetti` (pháo giấy), `StarBurst` (3 sao), `Stickers` (con vật, mở theo tổng sao `StickerThresholds`),
  `StickerBookUI` (nút cúp ở màn chủ đề), tô màu tươi bức vẽ, câu khen ngẫu nhiên `GameConfig.Praises`.
- Nút bật/tắt âm thanh ở menu và HUD (GameSettings.soundOn). Nút bo tròn + nảy khi bấm (DwellButton).
- Legacy Challenge/ (ScoreCalculator, TemplateShape, TemplateLibrary) đã xóa; `StrokeMath.ResampleBySpacing` / `StrokeMath.Densify` thay thế.

## Tự do (Phase E)
- Thanh công cụ: Màu (popup) · Độ dày · Hoàn tác · Xóa hết · Lưu ảnh · Thời gian giữ · **Tự nhận** (bật/tắt nắn) ·
  **Loại** (Hình / Chữ / Cả hai) · **Dạy mẫu** · Menu. `FreeDrawMode.FinishToolbar(onTeach)` thêm các nút này + Menu.
- Lưu PNG đúng độ phân giải màn hình (PngExporter, persistentDataPath/Drawings); mobile chỉ báo tên file + kích thước.

## MediaPipe trên điện thoại (Phase F)
- `GestureClassifier` + `GestureStabilizer` (Inputs): port 1:1 từ gesture_logic.py; test dùng cùng dữ liệu với test Python.
- `CameraCoords.ToViewport(lm, videoRotationAngle, mirror, margin)`: gốc trên-trái → viewport, xoay, lật gương, vùng hoạt động.
- `Assets/Scripts/MediaPipe/` = assembly `VeCuChiTay.MediaPipe` (refs VeCuChiTay + Mediapipe.Runtime,
  **defineConstraints MEDIAPIPE_PLUGIN**) → không có define thì cả assembly bị loại, project vẫn biên dịch.
  `MediaPipePluginSource` (Tasks HandLandmarker LIVE_STREAM, camera trước 640x480, model hand_landmarker.bytes
  trong StreamingAssets) tự đăng ký `MobileCameraSourceFactory.Factory`; không có → `MediaPipeStubSource`.
- Viết theo API plugin 0.16.x, CHƯA biên dịch thử với plugin thật (máy dev không có plugin) — nếu tên API khác chỉ sửa file này.


---

# Nâng cấp v3: Game mobile nhiều người chơi có AI (Phase 1–7)

Tiêu chí chấm (mỗi mục 20 điểm): Unity 2D & 3D · AR + Deep learning · Mobile deployment · Cloud · Docker.
Tính năng chính: **Thách đấu** — ghép 2 người vẽ cùng đề trong 40 giây (ban đầu 20 s); 10 giây không có người → BOT AI;
CNN tự train chấm thắng thua (phía server).

## Trạng thái
- [x] Phase 1: pipeline Deep Learning (/ml)
- [x] Phase 2: AI trên thiết bị (Unity Inference Engine)
- [x] Phase 3: Backend Docker (/server: Nakama + Postgres + ai-service + Caddy)
- [x] Phase 4: Thách đấu trong Unity (Nakama SDK, bot offline)
- [x] Phase 5: 3D (sảnh, DrawingExtruder, Bộ sưu tập)
- [x] Phase 6: AR (AR Foundation, Triển lãm AR)
- [x] Phase 7: Mobile deployment + /docs

## Phase 1 — /ml
- `ml/categories.json`: 40 đề {id, en, vi, emoji}. `python -m quickdraw_ml download|train|evaluate|export|golden|all`.
- **Rasterizer duy nhất** `ml/quickdraw_ml/rasterizer.py` (28x28, pad 2, nét 1.6 px, y xuống) ↔ C# `DrawingRasterizer` ↔
  ai-service; file golden `ml/golden/rasterizer_golden.txt` (Python test + C# test + ai-service test).
- SketchCNN 3 conv (~0.4M tham số), train đủ nét + dang dở (30–100% nét), augmentation nhẹ. Kết quả: test top-1 92.8% (lần 2 có nét vẽ tay: 93.2%, vẽ tay 91.3%),
  top-3 98.4%, dang dở top-1 83.2% (`ml/notes/TRAINING_NOTES.md`). ONNX opset 15, `input` [1,1,28,28] → `probs` [1,40].
- `bot_strokes/<id>.json`: 200 bức vẽ thật + confidence + thời gian tự sinh. `ml/scripts/copy_to_targets.sh` chép sang
  `Assets/StreamingAssets/AI/` (bot rút gọn 30/đề, định dạng {x,y,t}, tọa độ 0..1000), `Assets/AI/model.onnx`,
  `server/ai-service/models/`.
- Docker: `ml/Dockerfile` (torch CPU) + `ml/docker-compose.ml.yml` (`run --rm ml download|train|evaluate|export|all`).
- Máy dev: venv `ml/.venv` (torch cài từ download.pytorch.org vì PyPI chậm).

## Phase 2 — AI trên thiết bị (Assets/Scripts/AI/)
- Package `com.unity.ai.inference` **2.6.1** (đã có trong manifest; hỗ trợ ONNX opset ≤ 25). Assembly VeCuChiTay tham chiếu
  `Unity.InferenceEngine`.
- Trình chuyển ONNX chỉ có ở Editor → `Assets/Editor/AiModelConverter.cs` tự chuyển `Assets/Resources/AI/model.onnx`
  (ModelAsset) thành `StreamingAssets/AI/model.sentis` khi import (menu AirDraw/AI/Convert Model).
- `DrawingClassifier`: nạp `.sentis` qua `StreamingAssetsReader` (UnityWebRequest trên Android), dự phòng
  `Resources.Load<ModelAsset>("AI/model")`; Worker CPU, `ReadbackAndCloneAsync` (không chặn khung hình), giữ yêu cầu mới
  nhất, ≤ `GameConfig.AiMaxRatePerSecond` (5)/giây; `ClassifyBlocking` cho chấm offline; thống kê ms suy luận.
- `DrawingRasterizer` (port y hệt Python, double) + `DrawingRasterizerTests` so golden; `ModelInferenceTests` (UnityOnly)
  so xác suất Inference Engine với onnxruntime (`ml/golden/model_reference.txt`).
- `StrokeSpace`: tọa độ mạng/lưu trữ 0..1000, y xuống. `AiCategories` đọc `StreamingAssets/AI/categories.json`.
- Tự do: `AiLiveGuess` hiện "AI đoán: con mèo 87%" (nút "AI đoán" trên thanh công cụ / Cài đặt, `GameSettings.aiGuess`).
- Chế độ "AI đoán hình" (`Play/AiGuessController` + `UI/TimedDrawUI` + `UI/AiGuessBar`): đề ngẫu nhiên, 40s, thắng khi đề
  top-1 ≥ 0.5. Menu chính dạng lưới (`MainMenuUI.AddEntry`); `GameFlow.RegisterMode/StartMode` cho chế độ mới.
- F1 hiện số lần + thời gian suy luận TB (ms). CSV `ai_rounds.csv`.

## Phase 3 — Backend (/server)
- `docker-compose.yml`: postgres:16-alpine (volume pgdata, healthcheck) · nakama 3.42.0 (image build multi-stage: node 20
  biên dịch module TS → build/index.js) · ai-service (FastAPI + onnxruntime; build context = gốc repo để COPY
  ml/quickdraw_ml/{rasterizer,scoring,timing}.py) · caddy 2 (SITE_ADDRESS ":80" local, tên miền → HTTPS tự động).
- Module TS (`server/nakama/src`, tsc outFile, không import/export): `config.ts` (OpCode STATE=1, STROKE_BATCH=2,
  RESULT=3, CLEAR=4; 40 đề; giới hạn), `validation.ts`, `ai.ts` (nk.httpRequest → ai-service), `rank.ts` (leaderboard
  rank_points SET, +25/−10, không âm; storage match_history), `match.ts` (WAITING→COUNTDOWN 3s→DRAWING 40s→SCORING→RESULT,
  bot phát nét theo t, chấm phía server, thoát giữa trận), `main.ts` (matchmakerMatched, RPC find_bot_match / match_history / ping).
- ai-service: POST /score (chấm theo thời gian mỗi 250 ms, ngưỡng 0.5), GET /bot/strokes (easy/normal/hard theo phân vị
  confidence + hệ số tốc độ; tọa độ đổi sang 0..1000), GET /health, /categories, POST /archive (S3, tắt mặc định).
- Test: `cd server/ai-service && pytest` (10), `cd server/nakama && npm test` (5, logic thuần trong sandbox vm),
  `server/sim/simulate_match.mjs` (2 client nakama-js: người vs người, vs bot, thoát giữa trận) — cần stack chạy.
- `Makefile` (up/down/logs/test/test-ai/test-sim/typecheck/wheels), `.env.example`, `deploy/ec2_setup.sh`, `deploy/deploy.sh`.
- Mạng chậm: `make wheels` tải sẵn wheel Linux → Dockerfile ai-service dùng `--find-links wheels`.
- **Bẫy goja (đã sửa)**: giữa các lần gọi handler, Nakama đổi match state thành map Go; đọc `state.players[id]` trả bản sao
  bọc → gán lồng nhau (`p.presence = pr`, `strokes.push`) bị MẤT (trận kẹt WAITING). `match.ts` dùng `ownState(state)`
  (JSON roundtrip thành object JS thuần) ở đầu mỗi handler. Đủ 2 người (hoặc 1 + bot) → COUNTDOWN ngay trong matchJoin.
- Không gọi HTTP trong tick: nét bot lấy MỘT lần trong RPC `find_bot_match` (truyền vào matchCreate qua param `botDrawing`,
  `prompt`); `/score` gọi một lần khi vào SCORING. Mọi `nk.httpRequest` timeout `AI_TIMEOUT_MS` = 2500; lỗi → `ai_unavailable`
  (hòa, không đổi hạng) / bot không vẽ, trận không treo. Log mỗi lần đổi pha kèm tick; cảnh báo tick > 100 ms.

## Phase 4 — Thách đấu (Unity)
- Nakama Unity SDK **v3.22.1** qua UPM git URL (`Packages/manifest.json`). Code SDK nằm ở `Assets/Scripts/OnlineNakama/`
  (assembly `VeCuChiTay.Online`, versionDefines → `NAKAMA_SDK`): `NakamaNetworkService` (device id, tên hiển thị, socket
  main thread, tự kết nối lại 1-2-4-8-16s, matchmaker 10s → hủy vé → RPC find_bot_match, leaderboard, lịch sử, ping),
  `NakamaDuelSession` (STATE/STROKE_BATCH/RESULT/CLEAR). Tự đăng ký `NetworkServiceFactory`.
- Assembly chính (`Assets/Scripts/Online/`): `DuelProtocol` (JSON khớp server; `DuelJson.ParseResult` đổi null → −1),
  `IDuelSession`/`INetworkService`, `DuelRules` (luật thắng TRÙNG server + chấm theo thời gian bằng CNN trên máy),
  `OfflineBotSession` (mô phỏng match handler: 3s + 40s, bot phát nét `StreamingAssets/AI/bot_strokes`),
  `BotStrokeLibrary`, `DuelController` (sảnh → tìm 10s → trận → kết quả; gửi lô 100 ms, tọa độ StrokeSpace; mất mạng /
  không có server → bot offline + thông báo; `Celebrate` hook cho màn ăn mừng 3D).
- UI: `DuelLobbyUI` (tên + Đổi tên → Hồ sơ, Tìm trận, bot offline, Bảng xếp hạng, Lịch sử, vòng đếm 10s + Hủy),
  `TimedDrawUI` (khung nét đối thủ realtime, hai bức vẽ cạnh nhau). Cài đặt: "Máy chủ Thách đấu" (host:port), "Độ khó bot".
- `GameSettings`: playerName, serverScheme/Host/Port, botDifficulty. `GameConfig`: MatchmakingWaitSeconds,
  StrokeBatchInterval, PingInterval. CSV `duels.csv`.

## Phase 5 — 3D (Assets/Scripts/ThreeD/)
- Không dùng asset ngoài: `Mesh3D` (primitive tô màu đỉnh, gộp mesh → 1 draw call), shader `Assets/Resources/Shaders/AirDrawToon.shader`
  (CGPROGRAM, vertex color, Lambert 3 bậc + rim, ánh sáng cố định → chạy được với Renderer2D, nằm trong Resources nên luôn vào build).
- `Stage3D`: camera phối cảnh riêng ở x = 1000, sàn tròn, xoay nhẹ; bật thì tắt camera 2D. `ScreenFader` chuyển cảnh 2D↔3D.
- `Character3D` (nhân vật dựng từ capsule/sphere, Idle/Searching/Happy nhảy + nén giãn/Sad), `Lobby3D` (2 bệ, dấu "?",
  cúp = bức vẽ thắng thành ống 3D xoay; tên là chữ UI bám vị trí 3D).
- `DrawingExtruder`: nét → ống 3D (resample, vòng 8 đỉnh, nắp, màu cầu vồng; dữ liệu thuần TubeData có test winding).
- `CollectionStore` (persistentDataPath/collection.json, ≤100) + `CollectionViewer` (vuốt xoay quán tính, lăn/chụm phóng to,
  Trước/Sau/Xóa/"Xem trong AR"). Tự lưu: bức vẽ Thách đấu, AI đoán đúng, nút Lưu ảnh (Tự do).
- GameScene.WireDuel3D: sảnh/tìm → 3D, vào trận → 2D, kết quả → ăn mừng 3D ~4s (chạm bỏ qua) → bảng kết quả 2D.

## Phase 6 — AR (Assets/Scripts/AR/, Assets/Editor/AR/)
- Package: `com.unity.xr.arfoundation` / `arcore` / `arkit` **6.7.1** (yêu cầu Unity ≥ 6000.0; XR Simulation tích hợp sẵn).
- `ArExhibit` (assembly `VeCuChiTay.AR`, versionDefines → `AR_FOUNDATION`): dựng bằng code ARSession + ARInputManager,
  XROrigin + Camera Offset + AR Camera (ARCameraManager, ARCameraBackground, TrackedPoseDriver Input System
  `<HandheldARInputDevice>/devicePosition|deviceRotation`), ARPlaneManager (ngang, mẫu plane đặt dưới GameObject tắt),
  ARRaycastManager. Chạm mặt phẳng → đặt bức vẽ 3D (cao 0.3 m) quay về camera; kéo 1 ngón di chuyển; 2 ngón chụm/xoay;
  chụp ảnh (ẩn canvas, `ScreenCapture`, persistentDataPath/AR). Vào AR: `HandInput.ForcePointer = true` (chỉ chạm, dừng
  camera trước MediaPipe). Thiết bị không hỗ trợ (ARSession.state Unsupported) → ẩn thẻ menu + nút "Xem trong AR".
- Camera AR cần Universal Renderer có `ARBackgroundRendererFeature` (Renderer2D không vẽ ảnh camera): menu
  **AirDraw/Configure AR** (`ArConfigurator`) tạo `Assets/Settings/AR_UniversalRenderer.asset`, thêm vào URP Asset; bật loader
  ARCore (Android), ARKit (iOS), XR Simulation (Standalone/Editor); ARCore/ARKit requirement = Optional.
  Lúc chạy `ArExhibit` tự chọn renderer có feature đó (`UniversalAdditionalCameraData.SetRenderer`).
- Kiểm chứng: code AR biên dịch với source AR Foundation 6.7.1 (scratchpad) và trong Unity batchmode thật.

## Phase 7 — Mobile deployment + tài liệu
- `AirDraw/Configure Mobile Build`: Android IL2CPP, ARM64, min API 25 (ARCore cần ≥ 24; Unity 6.3 tối thiểu 25),
  quyền Camera (postprocessor manifest) + Internet (`forceInternetPermission`), cho phép HTTP (server dev chưa HTTPS),
  APK mặc định (menu Android: Build AAB cho Google Play); iOS mô tả quyền camera tiếng Việt; tự gọi `AirDraw/Configure AR`
  (ARKit/ARCore Optional).
- `Core/PerformanceGuard`: FPS TB < `GameConfig.MinFpsForHandTracking` (20) hai lần đo 5s khi đang dùng camera → tắt nhận diện
  tay (`HandInput.ForcePointer`), gợi ý chạm. Camera MediaPipe 640x480. targetFrameRate 60.
- CSV (`persistentDataPath/Evaluation/session_*`): perf.csv (+ cnn_avg_ms, cnn_last_ms, ping_ms), duels.csv, ai_rounds.csv.
- `/docs`: architecture.md, grading-map.md, demo-script.md, deploy.md.

## Kiểm chứng đã làm (máy dev)
- Biên dịch ngoài Editor (Roslyn của Unity) 3 cấu hình + Online (với Nakama.dll thật) + AR (với source AR Foundation 6.7.1)
  + từng mốc commit; **Unity 6.3 batchmode trên bản sao project**: tải 61 package, biên dịch mọi assembly không lỗi.
- Test: C# (runner ngoài Unity, bỏ qua `Category("UnityOnly")`), Python ml (pytest), ai-service (pytest), Nakama (node --test).
- **Docker end-to-end**: `make up` (postgres/nakama/ai-service/caddy healthy) + `node server/sim/simulate_match.mjs` qua cả 3 trận:
  người–người (matchmaker → COUNTDOWN tick 0 → DRAWING tick 29 → RESULT tick 229, chấm ~70 ms, hạng +25/0, lịch sử),
  người–bot (find_bot_match, bot phát nét), thoát giữa trận (`opponent_left`). Không có tick chậm.
- Unity Editor đã mở project thật: sinh `.meta`, `StreamingAssets/AI/model.sentis`, `Assets/XR/*` (Configure AR) — đã commit.


---

# Nâng cấp v4: Giao diện có sẵn trong scene & prefab (chỉnh trong Editor không cần Play)

## Cấu trúc
- `AirDraw/Generate Scenes & Prefabs` (`Assets/Editor/SceneGenerator.cs`): chỉ tạo cái còn thiếu (giữ chỉnh tay);
  `Regenerate (overwrite)…` có hộp thoại xác nhận; batch: `-executeMethod VeCuChiTay.EditorTools.SceneGenerator.GenerateBatch`.
  Trình sinh gọi CHÍNH hàm Build của màn hình trong preview scene (canvas WorldSpace 1920x1080) rồi lưu prefab.
- Scene: `Boot` (GameBootstrap = dịch vụ: input UDP/MediaPipe/HandInput, DrawingClassifier, SoundFX, EvalLogger;
  DontDestroyOnLoad; Start → LoadScene("Main")) → `Main` (Camera, EventSystem, `Game` [GameScene, GameFlow, PlayArea] +
  con Drawing/Play/AI/ThreeD chứa manager, `UICanvas` [UIThemeBinder] / `CursorCanvas`, mỗi cái có SafeArea).
  Lý do 1 scene Main + panel: bảng vẽ dùng chung, Thách đấu 2D↔3D giữa trận, giữ kết nối Nakama, AR mượn bức vẽ (README 1.12).
- Prefab: `Assets/Prefabs/UI/Screens/*Screen.prefab` (host phủ kín + component controller + nội dung Build tạo),
  `Sections/` (phần đánh dấu `UIFactory.MarkSection` → `UIPrefabSection`: PalettePopup, PlayResult, PlayTimer, Timer,
  OpponentFrame, DuelResult, AiGuessBar, SearchingOverlay, ListPanel), `Templates/` (Button, IconButton, ThemeCard,
  LevelCard, StickerCell, ListRow — `UITemplateLibrary`, UIFactory.FromTemplate Instantiate lúc chạy).
- `GameScene` (Main): [SerializeField] tới mọi màn hình/manager; Start() (không phải Awake → Awake manager chạy trước Init
  như AddComponent cũ) gọi Build/Init trong `UIFactory.BindScope()`, thứ tự y hệt GameBootstrap cũ. Ô trống → tự tạo
  bằng code (scene cũ / chưa sinh vẫn chạy; Boot không thấy Main trong Build Profiles → dựng GameScene bằng code).
- `UIFactory` chế độ BindScope: "tạo" con tên N dưới P = tìm con thứ k tên N có sẵn (k = số lần hỏi) → dùng lại, KHÔNG ghi
  đè bố cục/màu/chữ/sprite (Place/Stretch/Anchors/Layout bỏ qua object dùng lại; `IsNew()` để bọc code kiểu dáng), chỉ
  nối onClick + tham chiếu. Bố cục tự động lúc chạy dùng `PlaceNow`. Data (tên màn, màu chủ đề, sprite sinh từ nét) luôn đặt.
  Đừng đổi TÊN object mà code tìm (Label, Icon, Title...). Nội dung động tạo NGOÀI scope (không dùng lại object đang bị Destroy).
- Theme: `UIThemeAsset` (Assets/Settings/UITheme.asset; màu, font, fontScale, 4 cỡ chuẩn, sprite + icons theo tên),
  `UITheme` = facade tĩnh (Active hoặc `UIThemeDefaults`). `ThemedGraphic` [ExecuteAlways] lưu vai trò màu/cỡ chữ
  (UIFactory tự gắn khi màu trùng màu theme); trong Editor áp dụng khi bật/khi theme đổi, lúc chơi chỉ khi theme đổi.
  `DwellButton` [ExecuteAlways]: màu mặc định theo theme, màu riêng (`_customNormal` + `_normalRole` nếu trùng màu theme),
  tham chiếu `_background/_label/_icon` serialize. `UIEditorTools` [InitializeOnLoad] nạp theme/templates trong Editor.
- Sprite: `RenderUtil.X` / `IconFactory.Get/FromStrokes` ưu tiên sprite theme, không có thì vẽ bằng code (`Procedural*`).
  PNG trong `Assets/Art/UI/{Sprites,Icons,Generated}` (RoundedRect 9-slice border 26, PPU 100; icon PPU 128).
- [ExecuteAlways] layout: SafeAreaPanel (applySafeArea), MainMenuUI (autoLayout, thẻ chuẩn `Entries` + `SetAction(id)`),
  ToolbarUI (autoLayout, mọi nút dựng sẵn trong Build; FreeDrawMode.AddButton cùng id → gắn hành động), ThemeSelectUI.
- Cài đặt: mọi dòng dựng trong `SettingsUI.Build` (sự kiện `OpenTeachClicked`); menu chính thẻ chuẩn trong `MainMenuUI.Entries`.
- Menu `AirDraw/UI/Show Screen/<màn>` (+ `Show All Off`): bật đúng host màn đó + con trực tiếp, tắt host khác, chọn +
  frame Scene view (UIEditorTools). Khi Play, `GameScene.ResetScreenStates()` bật lại mọi host + con trực tiếp và xóa
  phần tử mẫu trước khi Build → trạng thái như runtime.
- Tên object tiếng Anh (code tìm theo tên — đổi tên trong code thì phải Regenerate): `Mode_<FreeDraw|KidDraw|AiGuess|Duel|
  Collection3D|ArExhibit|Quit>`, Settings `Rows/Row_<Id>/{LabelText, Option0.., <Id>Button, ValueBox, EditButton}`,
  Duel lobby `FindMatchButton`…, Teach `SaveSampleButton`…, glyph `Glyph_<SafeName(id)>` (UIFactory.SafeName).
- Phần tử mẫu: `UIPreviewOnly` + tên `[Preview] ...` + tag EditorOnly (ScreenSpec.preview trong SceneGenerator, thêm SAU
  khi tách Sections): LevelCard ×2, StickerCell ×2, ListRow ×2.
- `DwellButton.Click` bỏ qua nút chưa có hành động (không "nuốt" cú bấm của nút khác chồng lên).
- `Evaluation/SmokeTest`: bản build chạy với `-airdrawSmoke` tự mở mọi màn hình, đếm lỗi, báo object trùng tên
  (trùng = gắn vào scene thất bại), thoát mã 0/1.

## Kiểm chứng (máy dev)
- Roslyn 5 cấu hình không lỗi; 158 test C# qua.
- Unity 6.3 batchmode trên project thật: sinh 72 PNG, theme, 6 khuôn, 20 màn hình, 9 phần, Boot + Main, Build Profiles.
  Chạy lại: chỉ tạo file bị xóa, chỉnh tay trong prefab giữ nguyên (so md5).
- Build macOS (Boot+Main) + `-airdrawSmoke`: 13 bước OK, 0 lỗi, 0 object trùng tên, theme = UITheme.
  Build chỉ scene có GameBootstrap (đường dự phòng dựng bằng code): 13 bước OK, 0 lỗi.


## Dọn dẹp (chore: remove unused files)
- Đã xóa: `Assets/Scenes/SampleScene.unity` (Boot/Main thay thế; gỡ khỏi Build Profiles), `Assets/Scripts/Challenge/`
  (chế độ "Vẽ theo mẫu" Phase 4: ScoreCalculator, TemplateLibrary, TemplateShape — 2 hàm còn dùng chuyển sang StrokeMath),
  `Tests/EditMode/ScoreCalculatorTests.cs`, 12 trường GameConfig khối "Vẽ theo mẫu" (giữ ChallengeTime), cache Python
  (`__pycache__`, `.pytest_cache`), `.DS_Store`.
- Giữ có chủ đích: script điểm vào không ai gọi trực tiếp (menu Editor, factory tự đăng ký RuntimeInitializeOnLoad,
  SmokeTest), Settings URP/XR (kể cả Lit2DSceneTemplate + Settings/Scenes/URP2DSceneTemplate.unity), InputSystem_Actions
  (EditorBuildSettings tham chiếu), model AI, StreamingAssets, ml/, server/, docs/, PythonTracker/venv, wheels.
- Cách rà: script → tìm tên kiểu trong mọi .cs khác (bỏ qua chính nó và test); asset → GUID trong .prefab/.unity/.asset.
- Test sau dọn: C# 144/144 (bớt 14 test của ScoreCalculator), ml 6, ai-service 10, Nakama 5, tracker OK.


## Responsive + cú bấm (fix: responsive layout + settings close)
- Bố cục: `AdaptiveCanvasScaler` (CanvasScaler Scale With Screen Size 1920x1080, match = 1 nếu màn dài hơn 16:9, = 0 nếu
  vuông hơn → canvas luôn ≥ 1920x1080 đơn vị). `ScreenInfo` (Width/Height/SafeArea/Dpi, giả lập thiết bị khi chụp ảnh) dùng cho
  SafeAreaPanel, UIMetrics, PlayArea. Không đặt kích thước pixel ở anchor giữa: `UIFactory.TopStretch/BottomStretch/Fraction/
  Element/Row`; lưới thẻ = `AdaptiveGrid` (GridLayoutGroup tự tính số cột + cellSize) trong `ScrollArea` (ScrollRect + RectMask2D
  + ContentSizeFitter); Cài đặt/Sảnh/Kết quả dùng Vertical/HorizontalLayoutGroup; chữ Best Fit mặc định (UIFactory.CreateText).
  Nền tối lớp phủ `UIFactory.AddBackdrop` + `FullScreenRect` (phủ cả vùng tai thỏ). Toạ độ màn hình không phụ thuộc chế độ
  canvas: `UIFactory.ScreenRect/SetScreenPosition/CanvasCamera`. Sảnh 3D: `Lobby3D.SceneOffset`, Stage3D lùi camera khi màn
  hẹp hơn 16:9, nhãn tên không lên dải tiêu đề.
- Cú bấm: chuột/chạm qua EventSystem (StandaloneInputModule) + GraphicRaycaster trên cả 2 canvas → chỉ object TRÊN CÙNG nhận
  (`DwellButton` IPointerClick...; nền nút + panel chặn (`UIHitTest.Register`, AddBackdrop) raycastTarget = true, trang trí false).
  Dwell bàn tay dùng `UIRaycast.TopButton`. Lỗi cũ: nút Đóng Cài đặt trùng chỗ nút ⚙ của menu bên dưới → nút dưới nhận cú bấm.
  Cài đặt = lớp phủ (Backdrop bấm ra ngoài = đóng, ESC/Back Android = đóng, lưu khi đóng); hộp thoại xác nhận cũng vậy.
- `UIStrokeGraphic` [RequireComponent(CanvasRenderer)] (prefab cũ thiếu → nét đối thủ/kết quả không hiện).
- Kiểm chứng: `Evaluation/ScreenshotRunner` (menu AirDraw/Capture Screenshots, PlayMode test ScreenshotCapture [Explicit])
  chụp 11 màn × 7 độ phân giải (2732x2048, 2048x1536, 1920x1080, 2340x1080, 2400x1080, 2532x1170, 2778x1284; giả lập safe
  area + dpi) → docs/screenshots/<WxH>/. PlayMode tests (Assets/Tests/PlayMode): Cài đặt mở → Đóng → menu; bấm ra ngoài;
  mọi thẻ menu mở + quay lại bằng nút Back của từng màn; hộp thoại xác nhận — click giả lập qua EventSystem RaycastAll
  (object trên cùng phải là nút). Kết quả: PlayMode 3/3, EditMode 147/147 (Unity Test Runner).
- Chạy test bằng Unity: `-runTests -testPlatform EditMode|PlayMode` (runner Roslyn ngoài Unity chỉ chạy được EditMode).


---

# Nâng cấp v5: APP THỰC THỤ có hệ thống TÀI KHOẢN (Phase 1–5)

## Trạng thái
- [x] Phase 1: tài khoản phía server (Nakama + Docker)
- [x] Phase 2: tài khoản phía app (Unity)
- [x] Phase 3: cảm giác app thật (onboarding, kiểm tra phiên bản, icon/splash/version)
- [x] Phase 4: rà soát + dọn dẹp (docs/cleanup-report.md)
- [x] Phase 5: kiểm chứng (ảnh, mô phỏng đầy đủ, docs)

## Phase 1 — server (chi tiết: docs/accounts.md)
- `server/nakama/src/account.ts`: hàm thuần (normalizeEmail, isValidEmail, validatePassword, foldVietnamese, isProfane,
  validateDisplayName, levelFromXp, makeResetCode, compareVersion) + rateLimit (nk.localcache, `RATE_LIMITS` × env
  `RATE_LIMIT_SCALE`) + hook (before/after AuthenticateDevice/Email, LinkEmail, beforeUpdateAccount) + RPC get_profile,
  update_profile, change_password (xác minh bằng nk.authenticateEmail), password_reset_request/confirm (bcrypt mã,
  storage `password_reset`, 15 phút, 5 lần), delete_account (confirm "XOA"), app_config. Lỗi: `throw {message:"KEY: …", code}`.
- `progress.ts`: sanitizeProgress + mergeProgress (sao max, sticker hợp, bộ sưu tập theo updatedAt + bia mộ, ≤100, version+1),
  RPC progress_sync (nét lưu `drawings/{id}`, trả nét client chưa có), progress_get.
- `match.ts → recordMatchResult` cập nhật hồ sơ (XP 30/15/10, thống kê); `aiArchive` lưu ảnh S3 theo `users/{id}/`.
- ai-service: `/internal/mail` (SMTP, `app/mailer.py`), `DELETE /internal/user/{id}/files` — header `X-Internal-Token`.
- docker-compose: Mailpit (profile `dev`, UI 127.0.0.1:8025), env khóa phiên/console/INTERNAL_TOKEN/SMTP/APP_MIN_VERSION.
- nakama-js `rpcHttpKey` gửi GET sai định dạng payload → mô phỏng gọi POST `/v2/rpc/{id}?http_key=…&unwrap` (SDK Unity dùng POST).
- Tên hiển thị không được trùng → mô phỏng trận thêm số ngẫu nhiên vào tên.
- Test: Nakama 17, ai-service 15, `simulate_accounts.mjs` 30 bước, `simulate_match.mjs` 3 trận — đều qua.

## Phase 2 — app (chi tiết: docs/accounts.md mục 7–8)
- `Assets/Scripts/Account/`: MiniJson, ServerConfig (+ `Assets/Resources/ServerConfig.json`), AccountModels (AuthTokens,
  PlayerProfile, AppConfig, AccountException, AccountErrors tiếng Việt, AccountValidation), IAccountBackend + Factory
  (Override cho test) + OfflineAccountBackend, SessionStore (AES, DeviceIds), AccountService, ProgressSync, AccountFlow,
  SocialSignIn (#if GOOGLE_SIGNIN / APPLE_SIGNIN).
- `OnlineNakama/NakamaAccountBackend.cs` + `NakamaShared` (client dùng chung); NakamaNetworkService dùng phiên tài khoản
  (không còn tự UpdateAccount tên).
- Đồng bộ: ProgressData (version, Snapshot, ApplyServer), CollectionStore (updated, bia mộ `deleted`, `synced`, ApplyServer,
  ClearLocal). Đăng xuất / đổi tài khoản / xóa → xóa dữ liệu cục bộ. `_applying` chặn vòng lặp đồng bộ tự kích hoạt.
- `AccountService.Expire(used)`: chỉ đăng xuất nếu phiên bị từ chối là phiên hiện tại (race với lượt đồng bộ cũ).
- UI: `UI/Account/AccountScreens.cs` (AccountScreen base) + mỗi màn một file `SplashUI/WelcomeUI/LoginUI/RegisterUI/ForgotPasswordUI/PrivacyUI.cs`,
  ProfileUI (+ ToastHub), InputDialog (cổng phụ huynh a×b, gõ "XOA"), SyncBadge; FormWidgets (InputField, nút con mắt,
  FormNavigator Enter→ô kế, KeyboardAvoider), DwellButton.SetLoading, AvatarIcons (10 con vật từ nét màn "Con vật" — trùng
  AVATARS server). MainMenu: ProfileButton + SyncDot/SyncText. DuelLobby "Đổi tên" → Hồ sơ. Cài đặt: dòng máy chủ chỉ bản Dev.
- GameScene: các màn tài khoản là host trên cùng UICanvas, InputDialog ở CursorCanvas; `accountFlow.Begin()` thay ShowMainMenu;
  `GameFlow.BlockBack`.
- Test: PlayMode `AccountFlowTests` (4, FakeAccountBackend), `MenuNavigationTests` vào bằng "Chơi ngay"; `UiTestUtil`
  (LoadMain chờ GameScene MỚI + AccountFlow.Started, ScrollIntoView, ClickAt qua EventSystem); `LiveServerTests` [Explicit].
- Công cụ biên dịch nhanh ngoài Editor: scratchpad `ucsc.py` (đọc HintPath/define từ .csproj, quét nguồn theo asmdef).

## Phase 3 — cảm giác app thật
- `UI/Account/OnboardingUI.cs`: OnboardingUI (3 trang cử chỉ, Bỏ qua, `GameSettings.onboardingDone`; `OnboardingGate.Suppressed`
  cho test/chụp ảnh), `UpdateRequiredUI.cs` (app < `min_version` của app_config → bắt buộc cập nhật, nút mở store URL), Haptics (rung
  Tap 15 ms Android khi bấm nút, Success khi 3 sao / thắng trận; Cài đặt → "Rung", `GameSettings.vibrationOn`).
- AccountFlow: `BeforeMenu` (onboarding lần đầu), `NeedUpdate`, `Greet`; thông báo thống nhất qua `ToastHub` (= toast chính).
- `Editor/AppIdentity.cs` (menu AirDraw/Configure App Identity, gọi từ Configure Mobile Build): tên "Lớp Vẽ Của Bé" (trước: "Vẽ Cử Chỉ Tay"), công ty IUH,
  bundle id `com.iuh.vecuchitay` (giữ id cũ), version 1.0.0, icon vẽ bằng code `Assets/Art/App/AppIcon.png` (thay được), splash
  logo app trên nền tối (tắt logo Unity). IPreprocessBuildWithReport: mỗi build Android/iOS tăng bundleVersionCode/buildNumber,
  ghi `Assets/Resources/BuildInfo.json` → `BuildInfo.Label` hiện ở Splash. MobileBuildConfigurator không còn tự đặt tên/bundle id.
- Test PlayMode: Onboarding hiện lần đầu → bỏ qua → không hiện lại; app cũ → màn Cần cập nhật. Tổng PlayMode 9/9.

## Phase 4 — dọn dẹp (chi tiết: docs/cleanup-report.md)
- Xóa: `UI/TextEntry` (Cài đặt dùng InputField của FormWidgets; Thách đấu "Đổi tên" luôn mở Hồ sơ), nhánh DwellButton không
  EventSystem + `SuppressRelease`, `UIFactory.AddBackground`, `UIHitTest.Unregister`, `LevelRepository.FindLevel`,
  `GameConfig.NakamaServerKey/NetworkTimeoutSeconds/PaletteNames`, `SmokeTest.Shot` (ảnh = ScreenshotRunner).
- `Core/LocalStore` (Load/Save JSON trong persistentDataPath, ghi file tạm rồi đổi tên): GameSettings, ProgressData,
  CollectionStore, CustomTemplateStore, cache hồ sơ (`AccountService.ProfileCacheFile`). Cờ onboarding = `GameSettings.onboardingDone`.
- Cấu hình máy chủ MỘT nguồn: `Resources/ServerConfig.json`; `GameSettings.server*` rỗng = không ghi đè (chỉ Dev/Editor).
- `.gitignore` gốc: build mobile, node_modules, .env (trừ .env.example), *.log (trừ ml/output/train.log), ml/data, wheels.

## Phase 5 — kiểm chứng
- `ScreenshotRunner` chụp thêm 11 màn tài khoản/app (ẩn bằng `HideAccount`: AccountScreen.Hide, Splash/Onboarding/UpdateRequired.Hide,
  `InputDialog.Close`) → 22 màn × 7 độ phân giải trong docs/screenshots.
- `server/sim/simulate_full.mjs` (`make test-full`, nằm trong `make test`): 2 tài khoản email đăng ký + đăng nhập lại → matchmaker →
  hồ sơ khớp kết quả (played, won/lost/draw, XP 30/10/15, hạng +25/−10 không âm, = rankAfter) + leaderboard + lịch sử;
  khách → find_bot_match → vsBot +1; cuối cùng delete_account cả 3 (`KEEP=1` để giữ lại).
- docs/grading-map.md: Cloud = tài khoản + Thách đấu; docs/demo-script.md: khách → liên kết email → đồng bộ máy 2.

- Sửa: `NakamaShared.SessionFrom` trả null khi token không phải JWT (không ném IndexOutOfRange); `NakamaNetworkService.ConnectAsync`
  báo "Phiên đăng nhập không dùng được cho Thách đấu — hãy đăng nhập lại" (gặp khi chạy test với FakeAccountBackend).
- Kết quả cuối: EditMode 147/147, PlayMode 9/9, Nakama 17/17, ai-service 15/15, simulate_accounts 30 bước, simulate_match 3 trận,
  simulate_full 11 bước; 22 màn × 7 độ phân giải.
- Sửa (cách ly dữ liệu test): project TẮT domain reload → static sống qua các lần Play. `LocalStore.Root` (đổi thư mục gốc; SessionStore
  cũng qua LocalStore), `AccountBackendFactory.Override`, `OnboardingGate.Suppressed` tự reset ở SubsystemRegistration. Test PlayMode
  gọi `UiTestUtil.IsolateData()` (temporaryCachePath/VeCuChiTayTests) → không ghi đè phiên/tiến độ thật. Backend Nakama: token đã lưu
  không phải JWT → AccountException SESSION_EXPIRED 401 (về màn Chào mừng) thay vì bị coi là mất mạng rồi vào menu như khách.
- Thời gian vẽ cho cử chỉ tay: Thách đấu `DRAWING_SEC` = 40 (server/nakama/src/config.ts) = `GameConfig.DuelDrawSeconds` (bot offline);
  AI đoán hình `AiRoundSeconds` = 40, sao theo `AiStar3Seconds/AiStar2Seconds` = 12/25 s. Bot kéo dài thời gian vẽ ×3.4/2.8/2.2
  (Dễ/Vừa/Khó: ai-service `DIFFICULTY`, client `GameConfig.BotPace*`) và nén cho xong trong `max_ms` = 85% thời gian trận
  (Nakama gửi `max_ms` khi gọi /bot/strokes). Mô phỏng chờ kết quả tối đa 90 s.

- Tài khoản mô phỏng tách khỏi tài khoản thật: script sim dùng device "sim-…" + email @sim.vecuchitay.test và TỰ XÓA tài khoản đã tạo
  (cả khi lỗi; `KEEP=1` để giữ). App luôn dùng device "airdraw-…". `server/sim/cleanup_sim_accounts.mjs` (`make clean-sim`, thêm
  `CONFIRM=1` để xóa) liệt kê/xóa tài khoản mô phỏng qua Nakama Console API, không bao giờ đụng tài khoản có device "airdraw-…".
  `DeviceIds.Override` (reset mỗi lần Play): LiveServerTests dùng khách "sim-…" thay vì khách thật của Editor (trước đây test này
  liên kết rồi XÓA đúng tài khoản khách của máy dev).
- Chơi nhiều máy: `server/scripts/set_app_server.sh [host] [scheme] [port]` ghi `Assets/Resources/ServerConfig.json` + thử /healthcheck;
  `make lan-config` (IP Wi-Fi hiện tại) / `make local-config` (127.0.0.1). docs/deploy.md mục B2 (cùng Wi-Fi, Tailscale).
  ServerConfig.json đang trỏ IP LAN của máy dev (192.168.1.71) — đổi lại khi đổi mạng.

## Hoàn thiện AR + Deep learning
- Nhận diện bàn tay TRONG APP (không cần plugin): `Assets/Scripts/Input/HandTracking/` — `BlazeHandMath` (affine, letterbox,
  giải mã khung lòng bàn tay ×2.6, vùng bám theo từ 21 điểm ×2.0, lấy mẫu song tuyến CPU giống shader ImageTransform của Unity,
  ngoài ảnh = đen, 0..1), `BlazeHandTracker` (Inference Engine, GPUCompute nếu có compute shader, không thì CPU; bản Async cho
  game + bản Blocking cho test; output detector "Identity"/"Identity_1", landmarker "Identity" (63) / "Identity_1" (xác suất có tay)),
  `InferenceHandSource` (IMobileCameraSource: camera trước 640x480, mỗi lúc xử lý 1 khung, GestureClassifier + Stabilizer,
  CameraCoords mirror). Mô hình `Assets/Resources/AI/Hand/` (Apache-2.0, docs/third-party.md).
  `MobileCameraSourceFactory`: plugin MediaPipe (nếu define) → InferenceHandSource (nếu có mô hình) → stub.
  GameBootstrap: điện thoại bật camera khi chế độ ≠ Chạm; máy tính chỉ khi chọn "Camera" (Tự động vẫn dùng UDP Python).
- Quy ước góc: không gian tensor y XUỐNG → bàn tay thẳng đứng có Rotation = π (RoiMatrix lật y). Đừng "sửa" thành 0.
- `Tools/hand_reference.py` (onnxruntime) = pipeline tham chiếu, sinh `Assets/Tests/EditMode/Data/hand_golden.txt`
  (ảnh hand_sample.jpg). `BlazeHandTests`: 7 test toán (khớp Python ≤ 1e-3) + 1 `UnityOnly` chạy hai mạng thật (lệch < 4 px,
  khung 2 bám theo không chạy detector).
- AR: SỬA LỖI `UIHitTest.Register(_ui)` (lớp phủ toàn màn hình) làm `IsBlocked` luôn đúng → chạm không bao giờ đặt được bức vẽ.
  Mỗi bức đặt xuống có nhãn nổi "AI nhận ra: … %" (CNN `ClassifyBlocking`), bám theo bằng `_arCam.WorldToScreenPoint`.
- perf.csv thêm cột `hand_ai_ms`. Công cụ biên dịch ngoài Editor: scratchpad `ucsc.py` (tự quét asmdef, 8 cấu hình).

## Vẽ hai tay (Tự do)
- Nguồn nhiều tay: `IMultiHandSource` {Hands: `HandSample` (Id, ViewportPos, Gesture), RequestedHands} — `InferenceHandSource`
  (BlazeHandTracker `MaxHands` 1/2) và `UdpHandSource` (trường `hands` của gói). Plugin MediaPipe / chuột-chạm vẫn một tay.
- `BlazeHandTracker`: danh sách track {Roi, Id ổn định}; detector chạy khi chưa có tay hoặc thiếu tay mỗi `RedetectInterval`
  (6) khung; `BlazeHandMath.SelectPalms` (điểm giảm dần, bỏ ứng viên `SameHand` = tâm cách &lt; 0.5·cạnh nhỏ hơn, bỏ vùng tay
  đang bám); landmarker chạy lần lượt từng track; hai track trùng tay → bỏ track sau. API cũ `ProcessBlocking(…, Vector2[])`
  giữ cho test một tay. `Tools/hand_reference.py run_multi/select_palms` = tham chiếu → `hand_golden_multi.txt`.
- `HandInput.Hands[0..1]` (`HandPointer`: Visible, Fresh, Id, Gesture, World/ScreenPosition, bộ làm mượt riêng), gán khe bằng
  `HandSlotAssigner` (theo mã → gần nhất &lt; MaxJump 0.3 viewport → khe trống, Fresh). `PrimarySlot` "dính" (chỉ đổi khi tay
  chính mất mà tay kia còn); thuộc tính cũ (Gesture, WorldPosition, PointerVisible…) = tay chính → chế độ một tay, dwell, con
  trỏ không đổi. `HandInput.WantTwoHands` (static, reset mỗi Play) — FreeDrawMode bật theo `GameSettings.twoHands` (nút
  "TwoHands" trên thanh công cụ); `TwoHandsActive` = muốn + nguồn đang dùng là IMultiHandSource. `AddSource/RemoveSource` cho test.
- `DrawingManager`: nét đang vẽ + chờ-thả theo từng khe; `MultiHand` (Tự do) → mọi khe vẽ, tắt → chỉ `PrimarySlot`. Khe `Fresh`
  → kết thúc nét cũ (không nối sang tay khác). `CurrentStroke` = nét bắt đầu gần nhất (`CurrentStrokeSlot`), `EndStroke()` kết
  thúc mọi nét, `EndStroke(slot)`, `IsActive(s)`. FreeDrawMode: giữ yên theo tay của nét gần nhất; nắn thì nét tay kia đang vẽ
  dở chuyển sang nhóm sau. `CursorView`: con trỏ thứ hai "Cursor2" (bản sao lúc chạy, có vòng nền mờ).
- Test: EditMode `HandSlotAssignerTests` (6), `BlazeHandTests` thêm SelectPalms/SameHand + `Tracker_TwoHands_MatchesOnnxRuntime`
  (UnityOnly); PlayMode `TwoHandDrawingTests` (nguồn giả: 2 nét cùng lúc, đổi thứ tự tay không nối nhầm, tắt hai tay → 1 nét);
  Python `test_packet_two_hands`, `test_hand_ids`.

---

# Nâng cấp v6: Giao diện trẻ em "Thế giới bút màu trên bầu trời" (UI: kid-friendly redesign)

Chỉ đổi lớp UI/visual, logic game giữ nguyên. UI vẫn là prefab sinh bởi SceneGenerator, dùng UITheme, responsive.

## Thành phần mới — `Assets/Scripts/UI/Kid/`
- `KidCanvas`: bộ vẽ MÀU bằng SDF (khoảng cách có dấu, d<0 trong; độ phủ = clamp(0.5−d)), viền "bút sáp" = nhiễu giá trị
  (C# thuần, KHÔNG Mathf.PerlinNoise — chạy được ngoài Unity), FillOutlined, SoftShadow, hình: Circle/Ellipse/RoundRect/Capsule/
  Polygon/RoundPolygon/Star/Arc + Union/Subtract/Intersect/Grow/Move. Gốc dưới-trái, pixel.
- `KidArt`: sprite giao diện (Specs: tên, cỡ, PPU 200 = vẽ ×2, border 9-slice). Sprite tô màu được vẽ THANG XÁM (mặt 0.93,
  đáy 0.78, viền 0.62) → Image.color nhân vào: Candy (nút kẹo dẻo: đáy lệch 8 đv, bo 28, viền 5), CandyCircle, Card/CardRim/
  Panel (bóng mềm baked), Bubble/BubbleTail, Pill/PillOutlined, StarGold/StarEmpty, LockBadge, Crown, Cloud, Sky, Balloon/Shine/
  Basket, Island, Paper/Tape, Crayon (9-slice ngang), PathDot, RadarRings/Sweep, SwitchKnob, RingTrack/RingFill, Podium.
  `KidArt.Get(name)` = PNG trong theme (icons theo tên) nếu có, không thì vẽ code. `KidArt.CandyLip/Radius/Outline` dùng để
  căn chữ/biểu tượng lên MẶT nút.
- `MascotArt` (Bi Bút Chì, 256×384, lớp chồng khít: Bi_Body, Bi_Arms_{Down,Up,Out,Droop,Wave}, Bi_Eyes_{Open,Closed,Wide,Sad},
  Bi_Mouth_{Smile,Open,O,Frown}; `Layers(mood)`), `MascotView` (Create(parent,name,height,bubbleSide,width): Rig gốc ở chân,
  SetMood/Say/Jump, chớp mắt 2.5–5s, thở ±2%, Cheer nhún liên tục; Giảm chuyển động → đứng yên). `AvatarArt` (10 avatar
  con vật trùng AVATARS máy chủ, "avatar_<id>"); `AvatarIcons.Get` ưu tiên AvatarArt.
- `KidPalette` (màu đặc tả + Luminance/Contrast WCAG, NeedsDarkText), `KidUI` (Title chữ mực + bóng trắng, Rainbow/RainbowTitle
  chữ nhiều màu viền mực, RoundButton, PillButton icon+chữ, StarCounter, StarRow/SetStars, EmptyState Bi + 1 nút), `KidToggle`.
- `UITween` (runner ẩn, dt theo realtimeSinceStartup; Run/Loop/Stop; PopIn easeOutBack 0.3s, StaggerIn 0.05s, SlideFadeIn
  (nhớ vị trí nhà lần đầu), Squash/Bounce, Float(rt, amp, period, phase, home)). `Ease` (OutBack, InOutSine, OutBounce...).
  `UITween.ReduceMotion` = GameSettings.reduceMotion.
- `SkyBackdrop` (world, con camera chính: trời −1000, mây −990 trôi), `PaperSheet` (world, −50: hiện khi DrawingManager
  InputEnabled / còn nét / GuideRenderer.HasGuide; phủ PlayArea.ContentRect + băng dính).

## Thay đổi hệ thống
- Theme: `UIThemeDefaults` = bảng màu trẻ em (Panel trắng, Text #2B2D42, ButtonNormal xanh dương, Primary cam, Selected xanh lá,
  Disabled #B8C0CC, Bright = [Cam, Xanh dương, Xanh lá, Vàng, Hồng, Tím, Đỏ dịu] — THỨ TỰ KHÁC trước, đừng dùng chỉ số Bright
  để chọn ý nghĩa, dùng KidPalette). Thêm `primary`, `buttonText`, `titleFont`; cỡ chữ 26/34/52/160.
  ThemedGraphic `fontRole` (Auto: đậm hoặc ≥40 → tiêu đề Baloo 2, còn lại Nunito; font thật → bỏ FontStyle.Bold giả).
- Font: `Assets/Fonts/Baloo2-ExtraBold.ttf`, `Nunito-Bold.ttf` (OFL, tách từ font biến thiên bằng fontTools). KHÔNG có ✓ ★ ☆
  (Nunito không có →): chuỗi hiển thị dùng chữ thay ký hiệu.
- `UIFactory.BuildButton` = nút kẹo dẻo (sprite Candy, chữ Baloo trắng viền mực, offset theo CandyLip); `CreateRoundedPanel` =
  sprite Panel; `CreateCard(parent,name,rim)`; `AddShadow` = viền mực 3 đv; `AddSoftShadow`. `TitleFont`, `HasCustomFonts`.
- `DwellButton`: AutoContrast (chữ/biểu tượng trắng+viền hoặc mực theo độ sáng nền; ContrastIcon=false cho ảnh màu), lún/nảy
  kẹo dẻo + HoverScale, `HoldSeconds` (giữ để kích hoạt, vòng HoldRing; click nhanh bị bỏ qua) — Xóa hết, Làm lại, Thoát, AR xóa.
- Cổng phụ huynh trước Cài đặt (`InputDialog.ShowParentGate` trong GameScene; test trả lời `InputDialog.ExpectedAnswer`).
- `PlayArea`: dải phủ ≥90% bề ngang chỉ khoét mép trên/dưới, cột ≥90% chiều cao chỉ khoét trái/phải (sửa lỗi HUD bị coi là cột trái).
- `ScrollArea.Create` chỉ đặt ContentSizeFitter khi tạo mới (giữ cấu hình cuộn ngang `ConfigureHorizontal` của prefab).
- Màu nét/thế giới: GameConfig.Palette = 8 bút sáp trên giấy trắng (mặc định xanh dương), Guide = xanh xám
  (`GuideRenderer.GuideColor`), nền camera xanh nhạt, Stage3D nền trời. Màu chủ đề JSON theo đặc tả (generate_levels.py).
- Lời với trẻ: không bao giờ "Thua" — "Gần được rồi! Thử lại nhé!", lịch sử "Cố lên".
- SoundFX: Pop (click), Ting (Ding), StarNote(i) Đô–Mi–Son, nhạc nền Music() lặp (GameSettings.musicOn); Haptics khi đạt ≥1 sao.
- GameSettings: `musicOn`, `reduceMotion`.

## Màn hình (giữ tên object test/tìm theo tên)
- Menu: logo nhiều màu, viên hồ sơ (avatar + tên + sao; `SetStars`), âm thanh + ⚙ (tròn), đảo nổi: "Bé tập vẽ" to giữa trên,
  Vẽ tự do / Thách đấu / AR hàng dưới (giữa cột Bi và cột nút phụ), mục phụ tròn nhỏ phải (Bộ sưu tập, AI đoán, Thoát giữ 1s),
  Bi + bong bóng TopRight. Entries có cờ primary; StyleIsland KHÔNG đổi cha con của prefab khuôn (Unity cấm) → chỉ anchor +
  thứ tự sibling của con mới thêm.
- Chọn chủ đề: khinh khí cầu (ThemeCard: Balloon tô màu, Shine, Icon, Basket, StarIcon/Stars, LabelPill), cuộn NGANG, trôi nhẹ.
- Chọn màn: bản đồ trạm lượn sin (LevelCard = CandyCircle + Preview + NumberBadge + Star0..2 + Lock), chấm đường đi, Bi ở trạm hiện tại.
- Màn chơi: HUD trong suốt (Về · Bi + PromptBubble đề bài · Xem mẫu/✓/Hoàn tác/Làm lại(giữ)/Âm thanh), kết quả thẻ 1240×800:
  sao bay vào (OutBounce + nốt), lời khen Rainbow, Bi, "Chơi tiếp" (to) / "Chơi lại" / "Bản đồ".
- Tự do: hộp bút sáp trái (Menu, "…" ngăn MoreTools, Crayon0..7 bút chọn nhô ra, Palette → bảng 60 màu, Undo, Clear giữ 1s).
- AI đoán / Thách đấu: viên đề bài, đồng hồ vòng (xanh → vàng ≤10s → đỏ ≤5s, nhịp đập), thẻ AI đoán trắng, khung đối thủ;
  kết quả hai bục + vương miện (`ShowResult(..., winner)`). Sảnh: thẻ nút viên kẹo, tìm bạn = radar quét + avatar bay vòng.
- Cài đặt: hàng biểu tượng tròn + KidToggle / nút chọn. Tài khoản: nền trời, bảng trắng, Bi cạnh bảng; Splash: Bi vẽ ra logo
  (RectMask2D mở theo bút, realtime) rồi nhảy mừng; Hướng dẫn: Bi đổi biểu cảm từng trang; Cần cập nhật: Bi + 1 nút;
  Hồ sơ: avatar con vật, thanh XP, ô thống kê biểu tượng; Bộ sưu tập trống: EmptyState; Sổ sticker: thẻ trắng viền màu.

## Kiểm chứng (máy dev)
- Unity đang mở project → chạy batchmode trên BẢN SAO (clone APFS `cp -Rc` cả Library) trong scratchpad: rsync Assets →
  RegenerateBatch → test → chụp ảnh → chép Assets/Art, Prefabs, Scenes, Settings, docs/screenshots về project thật.
  Đồng bộ code mà KHÔNG sinh lại prefab → lỗi gắn prefab (InvalidCast DwellButton.Rect).
- Xem trước sprite ngoài Unity: chương trình scratchpad `artprev` gọi KidArt/MascotArt/AvatarArt.Paint → PNG.
- ScreenshotRunner chờ ~1 s/màn (Splash 2.4 s, kết quả 2.2 s) cho hiệu ứng xong; `AIRDRAW_SHOT_DEVICES` lọc độ phân giải;
  test ScreenshotCapture có `[Timeout(1200000)]`.

## Khung camera + cử chỉ chụm (sau v6)
- Vẽ = CHỤM đầu ngón cái + đầu ngón trỏ (gesture_logic.is_pinching / GestureClassifier.IsPinching, ngưỡng trễ 0.33/0.45 cỡ tay,
  ngón trỏ không quặp sát gốc > 0.2 — bàn tay khép vẫn nhận); chỉ giơ ngón trỏ = hover (di chuyển). Nguồn truyền cử chỉ đang giữ vào Classify(lm, prev).
- `CameraPreviewUI` (prefab CameraPreviewScreen, UICanvas, góc dưới phải): hình webcam lật gương (RawImage uv), chấm 21 khớp
  (đầu cái + trỏ màu theo cử chỉ), câu nhắc trạng thái; chạm → thu nhỏ thành nút tròn. Hiện khi chế độ Camera (điện thoại: khác
  Chạm) và nguồn là InferenceHandSource; đăng ký làm vùng che PlayArea; `BottomRightReserve` → menu đẩy cột nút phụ lên.
- PlayArea: ô ở GÓC (cách 2 mép < 6%) khoét phía mất ít diện tích hơn.
- InferenceHandSource: lỗi tạm (camera chưa trả hình / không thấy camera) → tự thử lại mỗi 3 s (≤ 20 lần); công khai Feed,
  HandLandmarks(k), HandGesture(k), RotationAngle, VerticallyMirrored.
- Cài đặt mở thẳng khi bấm ⚙ (đã bỏ cổng phụ huynh theo yêu cầu; tạo tài khoản cũng bỏ câu đố — xem mục "Ảnh đại diện tải lên + ô Bố mẹ đồng ý").
- Chụm khi bàn tay khép: INDEX_REACH 0.2 (trước 0.5) — chỉ loại ngón trỏ quặp sát gốc.
- Chống nhấp nháy bàn tay (AI trong app): ngưỡng có tay khi bám theo `GameConfig.HandTrackPresence` 0.35 (phát hiện vẫn 0.5);
  mất tay < `HandLostHold` 0.25 s → giữ nguyên tay + cử chỉ; điểm khớp làm mượt theo mã tay (EMA thích nghi 0.45–1);
  GestureStabilizer(required, drawEnter 2, drawExit 6) — cả bản Python (draw_enter/draw_exit); BlazeHandTracker dùng lại mã tay
  khi bắt lại gần chỗ cũ trong 15 khung; HandSlotAssigner KHÔNG còn coi "đổi mã cùng chỗ" là tay mới (nối nét tiếp).

## Tăng độ chính xác nhận dạng nét vẽ tay (CNN + $P)
- `Shapes/StrokeCleaner` = `ml/quickdraw_ml/cleaning.py` (golden `ml/golden/cleaning_golden.txt`, test C# + pytest): nối nét đứt,
  bỏ chấm lạc, lấy mẫu đều + làm mượt, cắt móc đầu/cuối nét, RDP. Dùng trong `DrawingClassifier` (mọi suy luận CNN: AI đoán,
  Tự do, Thách đấu, AR), `RecognitionPipeline.Recognize` (`CleanInput`, nét chuẩn đặt theo khung bao nét đã làm sạch) và
  ai-service `OnnxScorer` (Dockerfile COPY thêm cleaning.py). Đổi tham số → sửa CẢ HAI bản + `golden.write_cleaning` + train lại.
- `ml/quickdraw_ml/handnoise.py`: giả lập nét vẽ tay (rung, lệch chậm, móc, thả ngón trễ, đứt nét, chấm lạc) → augmentation
  (dataset 4 mẫu/bức, cache `dataset_<N>_hand.npz`) + `python -m quickdraw_ml.evaluate_hand`. Vẽ tay top-1 77.3% → 91.3%.
- AiLiveGuess: phân vân → "AI đoán: mèo hay chó?". $P nét vẽ tay 90.7% → 94.3%.

## Bảng màu đầy đủ (Tự do)
- Hộp bút: nút tròn "Palette" (biểu tượng bảng màu, trên Hoàn tác/Xóa hết) mở section `ColorPalette` (cạnh phải hộp bút):
  `GameConfig.FullPalette` 60 màu = 12 sắc độ × 4 hàng (pastel → đậm, HSV) + hàng trung tính (trắng, 3 xám, đen, 6 màu da/nâu,
  be); ô `Swatch<i>` tròn kẹo dẻo, tự co theo màn (72–110 đv), nút `CloseButton`. Chọn → `ToolbarUI.CustomColorSelected(Color)`
  → `DrawingManager.CurrentColor`; nút Palette mang màu vừa chọn; chọn lại bút sáp → bỏ chọn. `SetColorPanelOpen(bool)`.
- Test PlayMode `ColorPaletteTests`; ScreenshotRunner có màn "ColorPalette" (bảng đang mở).

## Nhận dạng nét đứt / chưa khép / viết liền (Tự do)
- `RecognitionPipeline.ChainStrokes`: nhiều nét có đầu mút gần nhau (< `GameConfig.ChainGapRatio` 0.18 × cạnh lớn, được đảo chiều)
  nối thành MỘT đường → ShapeRecognizer hình học (hình vẽ đứt nét vẫn thành vuông/tròn/tam giác…). Tắt: `ChainGeometry = false`.
- Mẫu $P viết liền nét (`Joined(g.Strokes)`, cờ static `JoinedTemplates`) cho chữ/hình nhiều nét — bé không thả ngón giữa các nét.
- `ClearWinner`: điểm ≥ `PDollarAcceptLow` 0.66 và bỏ xa ứng viên khác nhóm dễ nhầm ≥ `PDollarAcceptMargin` 0.06 → vẫn nhận
  (`AcceptByMargin`).
- Gom nhóm nét theo thời gian + vị trí (`FreeDrawMode.SameGroup/NearGroup`): ≤ 1.5 s cùng nhóm; ≤ `StrokeGroupMaxTimeout` 4 s nếu
  nét mới bắt đầu trong khung bao nhóm nới `StrokeGroupNearRatio` 0.35 → cùng nhóm (viết chậm bằng tay trên không không bị tách chữ).
- Đo (giả lập, 4 mẫu/ký tự): hình đứt nét 86.7% → 90.0%, chữ viết liền 81.9% → 88.8%; nét thường giữ nguyên ~94%.
  Test `BrokenShapes_And_ConnectedLetters_Improve`, `ChainStrokes_JoinsBrokenSquare_AndRejectsFarStrokes`.

## Sửa AR màn hình vàng (iPhone)
- Nguyên nhân: `Assets/Settings/AR_UniversalRenderer.asset` chưa từng được tạo — `ArConfigurator` tìm URP Asset ở
  `GraphicsSettings.defaultRenderPipeline` (rỗng; dự án gán URP trong Quality Settings) nên bỏ qua bước renderer → camera AR
  dùng Renderer2D, không vẽ ảnh camera. Đã sửa (tìm cả QualitySettings / currentRenderPipeline / FindAssets) và chạy lại:
  URP có renderer #1 = AR_UniversalRenderer (ARBackgroundRendererFeature); thêm loader ARCore (Android) + XR Simulation
  (Standalone) vốn đang rỗng; ARCore/ARKit requirement = Optional.
- Chạm không đặt được: chỉ chặn khi chạm trúng NÚT (`OverButton`: DwellButton.AnyContains / raycast trúng con DwellButton), raycast
  PlaneWithinPolygon → PlaneWithinInfinity|PlaneEstimated → không có mặt phẳng thì đặt lơ lửng 0.6 m trước camera (`FloatingPose`) + toast.
  Câu nhắc đổi khi đã thấy mặt phẳng; lưới mặt phẳng dùng Sprites/Default (trong suốt). Nút AR gọn: cạnh Clamp(MinTouch, 84, 104).

## Cục tẩy + ảnh nền (Tự do)
- `Drawing/StrokeEraser` (hàm thuần): đầu tẩy tròn r quét theo đoạn a→b (khung trước → khung này); nét bị chạm → chia nhỏ đoạn
  gần đầu tẩy (bước r/4) → bỏ điểm trong vùng tẩy → các khúc ≥ 2 điểm (null = không chạm). `DrawingManager.Eraser` (cử chỉ vẽ = tẩy,
  r = `EraserRadius` + nửa độ dày nét; `GameConfig.EraserRadii` theo nút Độ dày); mỗi lần chạm-kéo-thả = một `EraseOp` (snapshot nét
  gốc + khúc mới) → `Undo` khôi phục; thứ tự theo `Stroke.Serial` (nét tạo sau lần tẩy bị hoàn tác trước). `EraseSegment/EndErase` công khai.
- ToolbarUI: nút tròn `Eraser` (cam, cạnh `Palette` phía trên Hoàn tác/Xóa hết, `EraserClicked`, `SetEraserSelected`); chọn bút sáp /
  màu → tắt tẩy. FreeDrawMode vẽ vòng `EraserRing` bám con trỏ.
- `Drawing/DrawingBackground` (sorting −49: giấy −50, băng dính −48): mẫu vẽ bằng code (`Presets`: none, grid, lines, dots, sky, sea,
  meadow, night — `Paint` C# thuần, sinh đúng tỉ lệ ContentRect) hoặc "photo" (LocalStore.Root/Backgrounds/photo.*, hiển thị cover).
  `GameSettings.freeBackground`. Chỉ hiện ở Tự do; PNG lưu kèm nền. Ngăn "…" → nút `Background` (biểu tượng "image") → section
  `BackgroundPicker` (`Bg_<id>` ảnh xem trước "Thumb" + `Bg_photo`, `BackgroundSelected` / `PhotoRequested`).
- `Core/NativeImagePicker`: iOS `Assets/Plugins/iOS/VcctImagePicker.mm` (UIImagePickerController popover, không cần quyền Ảnh),
  Android `Assets/Plugins/Android/VcctImagePicker.java` (Fragment ẩn + ACTION_GET_CONTENT), Editor OpenFilePanel. Plugin thu nhỏ
  cạnh dài ≤ 2048, xoay theo EXIF, ghi JPEG tạm → UnitySendMessage("VcctImagePicker", "OnPicked", path | "").
- Test: EditMode `StrokeEraserTests` (6), PlayMode `EraserBackgroundTests` (2).
- Cỡ cục tẩy: `GameConfig.EraserRadii` 4 cỡ (0.12/0.25/0.45/0.75), `GameSettings.eraserSize`; bấm Cục tẩy (đang tắt) → bật + mở section
  `EraserSizes` (ô `EraserSize<i>` chấm mực to dần, cạnh phải hộp bút ngang nút Cục tẩy); bắt đầu tẩy / chọn cỡ → bảng đóng; bấm lại → tắt tẩy.
  Nút Độ dày không còn đổi cỡ tẩy. `FreeDrawMode.SetEraserSize`.
- AR cử chỉ (ArExhibit): CHẠM 2 LẦN chỗ trống (≤ 0.4 s, gần nhau) = đặt bức vẽ; chạm 1 lần vào bức vẽ = chọn (vòng xanh `SelectRing` + nảy);
  kéo bức vẽ = di chuyển trên mặt phẳng ngang tại chân nó (`GroundPoint`, giữ khoảng lệch); 2 ngón = chụm phóng to + xoay (bức đang chọn,
  chưa chọn → bức gần giữa hai ngón). `PickPlaced` theo cỡ bức vẽ chiếu ra màn hình. Chạm 1 lần chỗ trống khi chưa đặt gì → toast hướng dẫn.
- Bấm ra ngoài = đóng (Tự do): ToolbarUI có lớp `Backdrop` trong suốt (con đầu tiên, dưới hộp bút) bật khi ngăn "…" / Bảng màu / Ảnh nền
  mở; chạm (EventSystem UIBackdrop / InputCompat.PointerDown) hoặc bắt đầu chụm tay lên nó → `CloseAllPopups()`; vì là UI nên cú chạm đó
  không vẽ chấm. Bảng cỡ tẩy không dùng Backdrop (chạm ra ngoài = tẩy luôn, bảng tự thu). `AnyPopupOpen`. Test `Popups_CloseWhenTappingOutside`.

## Nắn hình góc bo tròn (ShapeRecognizer.CornerPolygon)
- Lỗi: vẽ tay góc bo tròn / cạnh hơi cong → RDP tách 1 góc thành 2 đỉnh, hình vuông CV bán kính ~0.12 < CircleMaxCV → tam giác ra
  tứ giác/giọt nước (52% đúng), vuông ra tròn (24%). Bộ dò góc theo độ cong: góc rẽ θ (vòng làm mượt ±2), cộng dồn cửa sổ ±n/16,
  đỉnh cách nhau ≥ n/10, ngưỡng max(30°, 0.4·đỉnh lớn nhất); 3–4 góc + `sideTurn` (độ cong ở 60% giữa cạnh / tổng) <
  `GameConfig.PolygonSideTurnMax` 0.3 + hình lồi (Σ|θ| ≤ 1.35·|Σθ|, loại chữ T/Y/N viết liền) → đa giác; đỉnh = giao các đường PCA của
  khúc giữa cạnh. RDP khớp tốt và không tách góc (cạnh ngắn nhất ≥ 30% cạnh dài) → dùng RDP. `ShapeResult.CornerPolygon` → $P chỉ được
  thay bằng `S:diamond` / `S:parallelogram` (không bao giờ giọt nước/đám mây/chữ o).
- Đo (vẽ tay góc tròn, 300 mẫu): tam giác 52→91%, vuông 24→93%, chữ nhật 88→93%, tròn/ellipse giữ nguyên; bộ chung Hình 93.9→96.1%,
  đứt nét 88.3→90.6%, viết liền 92.2→94.4%; chữ viết liền (Cả hai) 88.8→87.9%. Test `RoundedShapeTests` (3).

## Ảnh đại diện tải lên + ô "Bố mẹ đồng ý"
- `Account/AvatarPhoto`: ô cuối lưới avatar `Avatar_photo` (biểu tượng "image", lưới 6 cột) → NativeImagePicker → `LoadCircle` (cắt vuông giữa
  ảnh, 256×256 song tuyến, khoét tròn khử răng cưa — `CircleCrop` hàm thuần, test `AvatarPhotoTests`) → PNG `LocalStore.Root/Avatars/<userId>.png`.
  CHỈ trên máy (máy chủ vẫn giữ avatar con vật AVATARS → đối thủ/máy khác thấy con vật); chọn con vật = xóa ảnh; xóa tài khoản xóa ảnh.
  `AvatarIcons.Current(p)/CurrentColor(p)` (menu, Hồ sơ); `AvatarPhoto.Changed` → AccountFlow làm mới viên hồ sơ. Màn Tạo tài khoản giữ
  ảnh tạm (`_pendingPhoto`) và lưu sau khi có user id mới.
- Tạo / liên kết tài khoản: bỏ câu đố phép nhân (InputDialog.ShowParentGate); thay bằng dòng `PrivacyCheckButton` (cả dòng bấm được) có ô vuông
  `CheckBox` (sprite KidArt "CheckBox") → tích = ô xanh lá + `Tick` (icon "check"); chưa tích → lỗi, không gửi. Server vẫn nhận `parent_ok`.
  `RegisterUI.Consent`. ScreenshotRunner thêm "RegisterConsent".

## Trang chủ thẻ lớn + lưới, Tô màu, Kiểm tra
- Menu (`MainMenuUI`): (bản thẻ lớn + lưới đã bỏ theo yêu cầu — xem mục "Trang chủ đảo nổi xếp vòm" bên dưới). Thêm **Kiểm tra** `Mode_Quiz`.
- Tô màu (Tự do): `Drawing/FloodFill` (thuần: lưới 640 ô cạnh dài theo khung camera, rào = nét bán kính nửa độ dày + `GameConfig.FillGapClose`
  0.1 → khe &lt; 0.2 tự bịt, BFS 4 hướng trong `PlayArea.ContentRect`, nở ngược `grow` ô vào rào để màu lấp dưới nét, chạm trúng nét →
  `NearestFree`) + `Drawing/FillLayer` (1 texture, sorting = nét − 1, bản ghi đổi pixel). `DrawingManager.Filler` / `FillAt` / `HasFill` /
  sự kiện `Filled`; FillOp có Stamp = ++_serial (EraseOp cũng ++_serial) → Hoàn tác theo thứ tự với nét; cục tẩy xóa cả màu tô (EraseOp.Fill).
  Nút `Fill` (icon "bucket", xanh lá) hàng trên Hoàn tác cạnh Cục tẩy, Bảng màu lên hàng trên nữa. (Đã đổi: chọn bút sáp = về vẽ — xem mục "Tô màu có bảng màu tô riêng".) Tô ↔ tẩy loại trừ.
- Kiểm tra: `GameFlow.StartQuiz` → `KidPlayController.PickQuizLevels` (màn ≥ 1 sao, trộn chủ đề, `GameConfig.QuizQuestions` 5) → `StartQuiz`;
  chưa qua màn nào → ToastHub, ở lại menu. Trong bài: không nét mờ, ẩn DemoButton, `PlayUI.SampleCard` (thẻ "Hình mẫu" góc dưới trái, vùng che
  PlayArea); ✓ → `StrokeJudge.JudgeQuiz` (FitToTargets: cạnh dài ↔ cạnh dài, tâm ↔ tâm; `QuizTolerance/Coverage/Precision` 0.1/0.7/0.65)
  HOẶC nhận dạng (Both) cùng nhóm với TargetId → đúng; mỗi câu chấm 1 lần, hiện nét mẫu thật 1.3–2 s rồi câu sau; kết quả `QuizStars`
  (5/5 → 3★, ≥60% → 2★, ≥1 → 1★), KHÔNG ghi tiến độ. Về / Bản đồ / ESC → menu, Chơi lại → bài mới (`QuizExit`/`QuizRestart`).
- Test: EditMode `FillAndQuizTests` (7), PlayMode `FillQuizMenuTests` (2). ScreenshotRunner thêm "FreeDrawFill", "Quiz".

## Trang chủ đảo nổi xếp vòm, Tô màu bật/tắt + Không màu, Thách đấu có cục tẩy / hình mẫu / tìm trận đếm lên
- Menu: hiệu ứng đảo nổi (`StartFloating`: CẢ hòn đảo — mọi con của nút — bồng bềnh lên xuống ~4.5% cỡ đảo, chu kỳ 3.2–3.9 s lệch pha;
  bong bóng + biểu tượng biên độ ×1.35 trễ nhịp; vị trí gốc lưu `_floatHome`) chạy cả lần hiện ĐẦU TIÊN
  (`_entered` — root prefab vốn đã bật nên trước đây `SetVisible` bỏ qua hiệu ứng). Quay lại kiểu ĐẢO NỔI (`StyleIsland`: nền trong suốt, Island + Bubble màu + LabelPill; `Primary` = có con "Island") nhưng xếp lại:
  màn rộng → MỘT HÀNG hình vòm (Vẽ tự do, Kiểm tra | **Bé tập vẽ** to 1.4×, sát trên | Thách đấu, AR; đảo ngoài thấp nhất), đảo nhỏ ≤ 340,
  khe 56 (không trải kín màn); màn vuông (iPad) → Bé tập vẽ giữa trên + hàng dưới. Dải dưới cao max(`MascotHeight` 180, nút + 50): Bi +
  bong bóng trái, mục phụ = nút tròn có chữ mực bên dưới xếp ngang bên phải (khung camera → dồn sang sau Bi, ẩn bong bóng).
- Tô màu: nút `Fill` TẮT = trắng (thùng sơn mực), BẬT = mang màu đang tô (`ToolbarUI.SetFillColor`) + nảy (trước đây xanh lá trùng màu
  Selected → không thấy đổi). Bảng màu có `NoColorButton` "Không màu" (icon `no_color`) → `DrawingManager.FillErase` + tự bật tô: chạm vùng =
  XÓA màu tô cả vùng (`FillLayer.Paint` màu a = 0), hoàn tác được; nút Bảng màu hiện gạch chéo. Chọn bút / ô màu hoặc tắt tô → bỏ Không màu
  (`ToolbarUI.ClearNoColor`).
- Thách đấu: hai nút công cụ `PenButton` (Bút) + `EraserButton` (Tẩy) trái đồng hồ, chỉ hiện ở Thách đấu — bấm Bút = vẽ, bấm Tẩy = tẩy (KHÔNG
  bật/tắt bằng bấm 2 lần), nút đang dùng xanh lá; bấm Tẩy mở section `DuelEraserSizes` (4 ô `EraserSize<i>`, cỡ chung `GameSettings.eraserSize`),
  chọn cỡ / bắt đầu tẩy → bảng đóng; vòng `DuelEraserRing` bám con trỏ. `DuelController.SetEraser/SetEraserSize`; tẩy làm đổi chỉ số nét →
  `_resync`: lần gửi kế tiếp `SendClear` rồi gửi lại toàn bộ nét. Thẻ `SampleCard` "Hình mẫu" góc dưới trái (vùng che PlayArea): ẢNH MINH HỌA MÀU
  `Resources/AI/Samples/<id>.png` (Noto Emoji Apache-2.0, 40 đề, RawImage `SamplePhoto`); thiếu ảnh → bức vẽ bot `PickAsync(id, "hard")`.
- Tìm trận: màn hình ĐẾM LÊN "Đang tìm bạn… Ns" từ 1 (`DuelLobbyUI.SearchSeconds`, vòng cung quay, không báo còn bao lâu); ngầm chọn mốc
  `GameConfig.RandomBotWait()` ∈ [`MatchmakingBotMin` 10, `MatchmakingBotMax` 20] s (thay `MatchmakingWaitSeconds` cố định) → matchmaker chờ
  người thật tới mốc, hết mốc → find_bot_match. Bot offline cũng đợi tới mốc; nút "Đấu với bot" đợi 1.5–3.5 s (`OfflineSearchMin/Max`).
- Bảng xếp hạng = TÊN TÀI KHOẢN: client tra `GetUsersAsync` → DisplayName (cả bản ghi cũ lưu username, đổi tên cập nhật ngay; dòng của mình
  dùng `AccountService.Profile.displayName`); server `applyRank` ghi `displayName`.
- Test: PlayMode `FillQuizMenuTests` (nút Tô màu đổi màu, Không màu xóa + hoàn tác), `DuelSearchTests` (đếm lên, ghép bot sau mốc, cục tẩy,
  hình mẫu); EditMode `DuelSearchTimingTests`. ScreenshotRunner: "Duel" có hình mẫu + cục tẩy, thêm "DuelSearching".

## Kiểm tra thiết kế lại: chuyển câu tới / lui, Bút · Tẩy (4 cỡ) · 8 màu
- `PlayUI` (chỉ khi làm bài kiểm tra, `SetQuizMode`): cột `QuizTools` bên phải (PenButton, EraserButton, Color0..7 = `GameConfig.Palette`,
  ô đang chọn có vòng `SelectRing`), bảng `QuizEraserSizes` (EraserSize0..3) bật ra bên trái cột; thanh `QuizNav` dưới giữa: PrevButton ·
  Dot0..n−1 (trắng = chưa chấm, xanh = đúng, cam = chưa đúng, câu đang làm có vòng tím; bấm để nhảy) · NextQuestionButton, `SubmitButton`
  "Nộp bài" hiện khi đã chấm hết. Cả hai là vùng che PlayArea (GameScene).
- `KidPlayController`: `QuizAnswer` mỗi câu (nét theo tọa độ thiết kế của màn qua `_placement.Inverse`, màu, độ dày, Result −1/0/1, Score);
  `GoToQuestion(i)` lưu bài câu hiện tại rồi `BeginLevel` câu i (khôi phục nét). ✓ chấm (chấm lại được) → hiện mẫu 1.3–2 s → câu CHƯA chấm
  kế tiếp; hết → ở lại, hiện "Nộp bài" → `FinishQuiz` (sao theo `QuizCorrect`). Nút Làm lại (giữ) = xóa câu này (về chưa chấm); ở bảng kết
  quả = bài mới. Màu chọn giữ cho các câu sau; chọn màu → về Bút. Không chuyển câu khi đang hiện đáp án.
- `Drawing/EraserCursor`: vòng đầu tẩy bám con trỏ dùng chung (Thách đấu, Kiểm tra).
- Test: `FillQuizMenuTests.Quiz_…` thêm Tẩy + cỡ, Bút, màu, câu trước / bấm chấm số câu (bài vẽ từng câu được giữ).

## Tô màu có bảng màu tô riêng (Tự do)
- Bấm nút `Fill` → bật tô + mở section `FillPalette` ("Màu tô": `NoColorButton` "Không màu" + `FillSwatch0..59` = `GameConfig.FullPalette`);
  đang tô bấm lại = mở/đóng bảng. Chọn ô → `ToolbarUI.FillColorSelected` → `DrawingManager.FillColor` (RIÊNG với màu bút `CurrentColor`),
  nút Tô màu mang màu đó. "Không màu" chuyển từ Bảng màu bút sang đây.
- Chọn BÚT (bút sáp `Crayon<i>` / ô Bảng màu bút) = về VẼ: `FreeDrawMode.SetColor` tắt tô (+ đóng bảng màu tô, bỏ Không màu) và cục tẩy.
- Biểu tượng `bucket` vẽ lại: thùng sơn nghiêng có quai + vành, dòng sơn chảy ra + giọt + vũng sơn (dễ nhận ra hơn).

## Hướng dẫn dùng camera khi chọn Camera trong Cài đặt
- `SettingsUI.CameraChosen` (Điều khiển đổi SANG Camera từ chế độ khác) → GameScene gọi `OnboardingUI.ShowCameraGuide()`: cùng màn
  Onboarding (Bi + bong bóng biểu tượng) nhưng 4 trang `OnboardingUI.CameraPages` — đặt máy/khoảng cách/ánh sáng + khung camera góc,
  chụm để vẽ, ngón trỏ di chuyển + giữ 1 s trên nút để bấm, xòe tay xóa hết / giữ yên để nắn; nút cuối "Thử ngay!". Không đổi
  `onboardingDone`; đóng xong về lại Cài đặt. Test `MenuNavigationTests.Settings_ChooseCamera_ShowsCameraGuide`.

## Gộp code trùng (refactor, không đổi hành vi)
- Hình học nét: `StrokeMath.BoundsOf(strokes, empty)` + `StrokeMath.FitToBounds` (thay bản riêng ở RecognitionPipeline — giờ chỉ chuyển
  tiếp —, StrokeJudge, StrokeFont.Glyph.Bounds, LevelDefinition.Bounds); `StrokeMath.Centroid/PathLength/DistancePointSegment` thay bản chép
  ở StrokeJudge, PDollarRecognizer, StrokeEraser.PointSegment (giữ tên, chuyển tiếp). KHÔNG gộp StrokeCleaner / DrawingRasterizer (port 1:1 Python).
- UI: `KidUI.Swatch` (ô tròn kẹo dẻo không chữ), `KidUI.EraserSizePanel` (bảng cỡ tẩy dùng chung Tự do / Thách đấu / Kiểm tra),
  `ToolbarUI.BuildPalettePanel` (bảng màu bút + bảng màu tô), `UIFactory.Untheme(c)` (thay 56 dòng ThemedGraphic → None),
  `SoundToggle` (component nút âm thanh: menu + HUD), `DrawingManager.SetEraserSize(idx, save)`, `Drawing/EraserCursor` cho cả Tự do,
  `RenderUtil.ReadPng(rt)` (PngExporter + ScreenshotRunner), SceneGenerator dùng `UIFactory.CreateCanvas`.
- Test: `UiTestUtil.Click(Transform)`; MenuNavigationTests bỏ bản chép Find/WaitUntil/ClickAt/Click (giữ `Active` nghiêm — báo lỗi khi sai đường dẫn).
- Chưa gộp (rủi ro đổi prefab / hành vi): khung màn hình bầu trời + hộp thoại modal, khung kết quả/top bar PlayUI ↔ TimedDrawUI, bộ đệm
  sprite vẽ bằng code (KidArt/MascotArt/AvatarArt/IconFactory), Fraction viết tay, nút Back góc, đọc file golden trong test.

## Bé tập vẽ có Bút / Tẩy
- Màn thường (Trace / FreeCheck) dùng lại cột `QuizTools` của PlayUI qua `PlayUI.SetTools(on, colors)`: chỉ PenButton + EraserButton (ẩn ô màu,
  cột thu ngắn), bấm Tẩy mở `QuizEraserSizes` (4 cỡ, chung `GameSettings.eraserSize`). Mỗi màn bắt đầu bằng Bút. Tẩy → `StrokeRemoved` cập nhật %
  đã tô; đang tẩy không tính giữ yên để nộp (FreeCheck). Vòng đầu tẩy `PlayEraserRing` (EraserCursor). Test `KidLevel_HasPenAndEraser_WithSizes`.

## Nhãn dán (Tự do) + điểm hạng ở sảnh Thách đấu
- Ngăn "…" → nút `Stickers` "Nhãn dán" → section `StickerPicker` (ô `Sticker<i>` = `Stickers.All()`, hình `Stickers.SpriteOf`, màu `Stickers.ColorOf`,
  `Lock` + "Cần N sao" khi chưa mở — `Stickers.IsUnlocked` dùng chung với Sổ sticker). Chọn nhãn đã mở → `DrawingManager.Stamper` (chạm lên giấy =
  `PlaceSticker`: đế tròn trắng + hình nhãn, trên nét, trong ContentRect; Stamp = ++_serial → Hoàn tác theo thứ tự; Xóa hết / ẩn hiện / PNG có nhãn).
  Bóng mờ `StampGhost` theo con trỏ. Chọn bút sáp / tô / tẩy → thoát dán. Test `FreeDraw_Stickers_PlaceUndoAndLocked`.
- Sảnh Thách đấu: `DuelLobbyUI.RankText` "Điểm hạng: N · Thắng W/P trận" từ `AccountService.Profile` (rankPoints, stats); `DuelController.RefreshRank`
  hiện ngay bản đã lưu rồi gọi `RefreshProfileAsync` (sau trận điểm mới).

## Thiết lập máy dev mới (macOS, 2026-11-30)
- Không có Homebrew: Python 3.11 cài bằng `uv` (`~/.local/bin/uv python install 3.11`). Venv (đều gitignore) dựng lại bằng
  `uv venv -p 3.11 <dir>` + `uv pip install -p <dir>/bin/python -r requirements.txt`: `PythonTracker/venv`, `ml/.venv` (torch CPU index
  trước), `server/ai-service/.venv` (+ pytest httpx; `make test-ai` = `.venv/bin/python -m pytest -q tests`). Venv chép từ máy khác KHÔNG dùng được.
- Không cài Node: test Nakama / mô phỏng chạy trong container — `docker run --rm -v "$PWD":/r -w /r/server/nakama node:20 npm test`;
  sim cần **Node 22** (WebSocket toàn cục) + mạng compose: `--network server_default -e NAKAMA_HOST=nakama -e AI_URL=http://ai-service:8000
  -e MAILPIT_URL=http://mailpit:8025` (+ NAKAMA_SERVER_KEY / NAKAMA_HTTP_KEY từ .env). Chạy sim nhiều lần → RATE_LIMITED: `docker compose restart nakama`.
- Biên dịch ngoài Editor: dotnet nằm ở `<Unity>/Resources/Scripting/NetCoreRuntime/dotnet` (chạy `DotNetSdkRoslyn/csc.dll`).
- Đổi máy / đổi Wi-Fi → IP đổi: `make lan-config` rồi build lại app. `.env` phải đủ khóa như `.env.example` (thiếu COMPOSE_PROFILES=dev → không có Mailpit).

## Sửa "The referenced script on this Behaviour is missing" (màn tài khoản, form, KidToggle)
- Nguyên nhân (có từ Phase 2): Unity chỉ lưu được MonoBehaviour vào prefab khi TÊN FILE = TÊN CLASS. Các class dồn chung file
  (AccountScreens.cs, AppScreens.cs, FormWidgets.cs, KidUI.cs) bị ghi `m_Script: {fileID: 0}` → cảnh báo; lúc chạy code gắn lại nên vẫn chạy.
- Đã tách: SplashUI, WelcomeUI, LoginUI, RegisterUI, ForgotPasswordUI, PrivacyUI, UpdateRequiredUI (UI/Account/), FormNavigator,
  KeyboardAvoider (UI/), KidToggle (UI/Kid/) — mỗi class một file; 25 component trong 10 prefab được nối lại GUID mới (giữ nguyên dữ liệu).
- **Quy tắc**: MonoBehaviour / ScriptableObject gắn vào prefab/scene PHẢI nằm trong file cùng tên. Kiểm tra:
  `grep -rn "m_Script: {fileID: 0}" Assets --include='*.prefab' --include='*.unity'` phải rỗng.
- Kết nối điện thoại ↔ server KHÔNG cần chung Wi-Fi: dùng **Tailscale** (Mac + iPhone cùng tài khoản). IP Tailscale của Mac cố định
  (`tailscale ip -4`, CLI: `/Applications/Tailscale.app/Contents/MacOS/Tailscale`) → `./server/scripts/set_app_server.sh <IP 100.x>` rồi build lại
  một lần. IP LAN (192.168.x) đổi theo DHCP nên phải build lại mỗi lần đổi.

## Phiên còn nhưng tài khoản không còn (máy chủ mới / CSDL trống) → app kẹt "ngoại tuyến"
- Triệu chứng: app kết nối được nhưng hiện ngoại tuyến; log Nakama `get_profile: account not found`, `progress_sync: storage_user_id_fkey`.
  Nguyên nhân: app giữ phiên của máy chủ cũ, ký cùng khóa phiên mặc định → token hợp lệ nhưng user không có trong CSDL mới.
- Sửa: server `requireUser(ctx, nk)` kiểm tra `accountGetId` → không có thì `fail(ERR.UNAUTH, 'SESSION_EXPIRED', …)` (HTTP 401);
  app `AccountService.CallAsync` coi 401 + `SESSION_EXPIRED` như phiên bị từ chối → `Expire` → màn Đăng nhập (lúc mở app: nhánh
  `SESSION_EXPIRED || 401` sẵn có → Forget). Chuyển máy chủ mà muốn giữ tài khoản: `pg_dump` CSDL máy cũ → khôi phục vào máy mới.

## Đổi tên app → "Lớp Vẽ Của Bé" (2026-11-30)
- Hướng sản phẩm: trẻ TẬP VẼ bằng ngón tay / bút (cử chỉ tay chỉ là tính năng phụ). Tên hiển thị: `PlayerSettings.productName`,
  `AppIdentity.ProductName`, tiêu đề cầu vồng `MainMenu/TitleText` + `Splash/AppNameText` (chữ lưu trong prefab — đổi tên phải sửa cả
  `m_Text` prefab, code không ghi đè object đã có), Chính sách quyền riêng tư, tiêu đề email đặt lại mật khẩu.
- GIỮ: bundle id `com.iuh.vecuchitay`, tên mã AirDraw (menu Editor, shader, sender email), hòn đảo "Bé tập vẽ".
- Editor/desktop: đổi productName → đổi `persistentDataPath` (…/Application Support/IUH/<tên>) → dữ liệu cục bộ trong Editor bắt đầu mới.

## Nhãn dán: chỉ hình nhãn + tải nhãn lên từ máy
- `DrawingManager.PlaceSticker`: chỉ MỘT SpriteRenderer (bỏ đế tròn CandyCircle); cạnh dài = `StampSize` (`StampScale(sprite)`, dùng
  chung cho bóng mờ StampGhost).
- Bảng `StickerPicker`: ô `UploadSticker` "Tải lên" đầu lưới → `ToolbarUI.StickerUploadRequested` → `FreeDrawMode.UploadSticker`
  (`NativeImagePicker.Pick`, cạnh ≤ `GameConfig.UserStickerMaxSize` 512) → `Play/UserStickers.Add` (chép vào
  `LocalStore/UserStickers/user_<ticks>.png|jpg`, tối đa `GameConfig.MaxUserStickers` 9, đầy → xóa cũ nhất) → dùng ngay.
  Nhãn của bé = ô `UserSticker<i>` "Của bé" sau các nhãn có sẵn (sinh lúc chạy, `ToolbarUI.SetUserStickers`), dán giữ màu gốc (trắng).
- Plugin chọn ảnh iOS/Android: ảnh có kênh alpha → ghi PNG (giữ trong suốt), ảnh thường → JPEG.
- Test PlayMode `FreeDraw_UserSticker_UploadedAppearsAndPlacesImageOnly`.

## Di chuyển / phóng to nhãn dán + nhấn giữ kéo nét (Tự do) — `Drawing/DrawingManager.Move.cs` (partial)
- Chỉ bật khi `DrawingManager.AllowMove` (FreeDrawMode.Enter/Exit); Bé tập vẽ / Kiểm tra / Thách đấu không đổi hành vi.
- Nhãn: dán xong được CHỌN (khung tím `StickerFrame` + chấm `StickerHandle` góc dưới phải) và kéo tiếp được ngay khi ngón chưa nhấc.
  Kéo thân = di chuyển; kéo chấm = đổi cỡ quanh tâm; hai ngón (≥1 ngón / điểm giữa trên nhãn) = phóng to + xoay + dời;
  lăn chuột trên nhãn = phóng to (các nấc liên tiếp gộp 1 thao tác). Cạnh dài kẹp [`StickerMinSize`, `StickerMaxSize`]; tâm giữ trong giấy.
- Nét: nhấn GIỮ YÊN `LongPressTime` 0.45 s (lệch < `LongPressRadius`) trên nét / nhãn → nét tạm bị hủy (`CancelStroke`, không StrokeEnded)
  → nhấc cả HÌNH: các nét dính nhau (`MoveGroupGap`, BFS `ConnectedGroup`) → kéo, thả. Màu đã tô (FillLayer) không đi theo.
- Hoàn tác: mỗi lần kéo / đổi cỡ / pinch = `MoveOp` (Stamp = ++_serial; nét tra theo Serial vì Hoàn tác tẩy dựng lại nét với Serial cũ).
- Âm thanh + rung khi nhấc (`PickedUp`); bỏ chọn khi chọn bút sáp / tô / tẩy / lưu PNG. API test: `PickUpAt`, `DragTo`, `Drop`, `ScaleSelected`.
- Test PlayMode `FreeDraw_MoveResizeSticker_AndDragConnectedStrokes_WithUndo`.
- THÙNG RÁC (world, góc dưới phải `PlayArea.ContentRect`, `GameConfig.TrashSize`; chỉ hiện khi đang chọn nhãn / kéo / pinch — `TrashVisible`):
  kéo thứ đang nhấc vào (`OverTrash`: thùng to + đỏ, nhãn mờ) → thả = xóa; đang chọn nhãn mà chạm thùng = `DeleteSelected`. Trước khi xóa
  trả về chỗ cũ → Hoàn tác đúng chỗ. Nhãn: `StickerOp.Deleted` + ẩn + `DeleteOp` (`_stickerDeletes`); hình: `EraseOp` xóa nguyên nét
  (UndoErase dựng lại, giữ Serial). Sự kiện `ItemDeleted` → tiếng xóa + toast "bấm Hoàn tác nếu muốn lấy lại". Khác nút Xóa hết (giữ 1 s) ở hộp bút.
  CHẾ ĐỘ DÁN (nhãn theo con trỏ): thùng rác luôn hiện; CHẠM thùng = THÔI DÁN (`TapTrash` → `StampCancelled` → `SetStamp(false)`, bỏ chọn),
  KHÔNG xóa nhãn vừa dán; bóng nhãn ẩn khi rê lên thùng (`IsOverTrash`). KÉO vào thùng vẫn xóa.

## Chạm 2 lần để chọn + phóng to / xoay hình vẽ (Tự do)
- CHẠM 2 LẦN (`GameConfig.DoubleTapTime` 0.4 s, `DoubleTapRadius` 0.4 world) vào nhãn hoặc nét → CHỌN nhãn / cả HÌNH (nét dính nhau)
  (khung tím + chấm góc, sự kiện `Selected` → FreeDrawMode: tiếng pop + toast hướng dẫn 2 lần đầu). Chấm nhỏ lần chạm đầu vẽ ra bị xóa;
  lần đầu là nét thật (dài > LongPressRadius) thì không tính. Nhấn giữ nhấc hình giờ cũng CHỌN luôn hình đó.
- Đang chọn: chạm vào thứ đang chọn = kéo ngay; chấm góc = đổi cỡ quanh tâm; HAI NGÓN Ở BẤT KỲ ĐÂU = phóng to + xoay + dời (chưa chọn → nhãn
  hoặc hình dưới ngón); lăn chuột trong khung = phóng to; chạm ra ngoài = bỏ chọn lúc THẢ ngón (`_pendingDeselect`, kịp đặt ngón 2), không vẽ chấm;
  chạm thùng rác = xóa (hình = EraseOp, hoàn tác được).
- Hình đổi cỡ / xoay: `TakeSnapshot` (điểm + độ dày) → `ApplyStrokeTransform` (c1 + Xoay·(p − c0)·tỉ lệ, độ dày × tỉ lệ) → `MoveOp.BeforePts/BeforeW`
  (Hoàn tác = khôi phục ảnh chụp; kéo thường vẫn dùng Delta). Cạnh dài hình kẹp [`ShapeMinSize` 0.3, cạnh dài tờ giấy].
- API test: `SimulateTap`, `SelectAt`, `SelectedStrokeCount`, `ScaleSelected` / `RotateSelected` (nhãn và hình).
  Test PlayMode `FreeDraw_DoubleTapSelects_ThenScaleRotateMoveDelete_WithUndo`.
- Cỡ nút điện thoại: `UIMetrics.MinTouch` = clamp(7 mm theo dpi, MinButtonUnits 72, `MaxButtonFracOfHeight` 10.5% chiều cao canvas) — trước đây 9 mm
  không chặn trên làm hàng nút HUD trên iPhone to gấp đôi, đè lên đề bài / tờ giấy.
- LỚP VẼ (thứ tạo sau nằm trên): `Stroke.Layer` / `StickerOp.Layer`, sorting order = `SortingOrder + lớp` (≤ `DrawingManager.MaxLayer` 900).
  `_layer` = lớp của nét mới; mỗi lần dán nhãn: nhãn lấy lớp +1, nét sau đó lớp +2 → nét vẽ SAU nhãn đè lên nhãn, nhãn dán sau nằm trên nét cũ.
  Khúc tẩy còn lại / Hoàn tác tẩy giữ lớp gốc (Snapshot.Layer). Lớp phủ (khung chọn, chấm góc, bóng nhãn, vòng tẩy, thùng rác) = `OverlayOrder`.
  Màu tô (FillLayer) vẫn nằm dưới mọi nét / nhãn. Chế độ không có nhãn: mọi nét ở lớp 0 như cũ.
- Đổi lớp: khi đang chọn, cạnh góc trên phải khung chọn có 2 nút tròn world-space `ToFrontButton` (tím, icon `to_front`) / `ToBackButton`
  (xanh, `to_back`) — ẩn khi đang kéo / pinch, khung sát mép phải giấy → sang trái. `BringSelectedToFront` (lớp mới = NextLayer, nét vẽ sau vẫn
  trên) / `SendSelectedToBack` (mọi thứ khác +1 lớp, thứ chọn = 0; màu tô vẫn dưới hết). Mỗi lần = `LayerOp` (lưu lớp cũ mọi nét theo Serial +
  nhãn + `_layer`) → Hoàn tác. Sự kiện `LayerChanged` → toast. Bấm nút không bỏ chọn.
