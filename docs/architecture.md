# Kiến trúc hệ thống — Vẽ Cử Chỉ Tay (AirDraw)

## 1. Toàn cảnh

```
┌──────────────────────────── ĐIỆN THOẠI / DESKTOP (Unity 6.3, URP) ─────────────────────────────┐
│ Input: chạm/chuột · camera trước (MediaPipe plugin) · webcam + Python tracker (UDP, desktop)    │
│   └─► HandInput ─► DrawingManager (LineRenderer) ─► các chế độ chơi                              │
│                                                                                                  │
│  Tự do (nhận dạng hình/chữ $P, "AI đoán")   Bé tập vẽ (108 màn JSON)   AI đoán hình (40s)       │
│  Thách đấu (Nakama / bot offline)           Bộ sưu tập 3D              Triển lãm AR (ARCore/ARKit)│
│                                                                                                  │
│  AI trên máy: DrawingRasterizer (28x28) ─► Unity Inference Engine (model.sentis, CPU) ─► top-3   │
│  3D: Stage3D (camera phối cảnh) · Character3D · DrawingExtruder (nét → ống 3D) · shader Toon      │
│  AR: XROrigin + ARPlaneManager + ARRaycastManager (dựng bằng code) · renderer Universal + AR BG  │
└──────────────┬──────────────────────────────────────────────────────────────────────────────────┘
               │ HTTP (đăng nhập device id, leaderboard, RPC)  +  WebSocket realtime (match state)
               ▼
┌─────────────────────────────── MÁY CHỦ (Docker Compose, AWS EC2) ─────────────────────────────────┐
│  caddy :80/:443 (HTTPS tự động khi có tên miền) ──► nakama :7350                                   │
│  nakama 3.42 (Go) + module TypeScript (JS runtime):                                                 │
│     matchmaker 1v1 ─► match "drawduel" (authoritative, 10 tick/s):                                  │
│        WAITING → COUNTDOWN 3s → DRAWING 40s → SCORING → RESULT                                      │
│        STROKE_BATCH (~100 ms/lô) chuyển tiếp giữa 2 người; BOT: phát nét người thật theo thời gian  │
│     RPC find_bot_match / match_history / ping · leaderboard rank_points · storage match_history      │
│        │ HTTP nội bộ                                                                                │
│        ▼                                                                                            │
│  ai-service (FastAPI + onnxruntime): POST /score (chấm theo thời gian) · GET /bot/strokes · /health │
│     dùng CHUNG rasterizer/scoring với pipeline train (ml/quickdraw_ml)                              │
│  postgres 16 (volume pgdata, healthcheck)                                                           │
│  (tùy chọn) S3: ảnh PNG bức vẽ thắng                                                                │
└─────────────────────────────────────────────────────────────────────────────────────────────────────┘
```

## 2. Pipeline Deep Learning (/ml)

```
Quick, Draw! simplified ndjson (stream N dòng/đề, 40 đề)
   │  download
   ▼
rasterizer.py (28x28, pad 2, nét 1.6 px) ──── port y hệt ───► DrawingRasterizer.cs (Unity) ─┐
   │  + augmentation (xoay, co giãn, nghiêng, nhiễu vẽ tay) + nét dang dở                  │ golden test
   ▼                                                                                          │ (Python/C#/
SketchCNN (3 conv, 0.4M tham số, PyTorch, MPS/CPU) ── train 12 epoch ──► model.pt           │  ai-service)
   │  evaluate: metrics.json, confusion_matrix.png (test top-1 93.2%, top-3 98.4%; vẽ tay 91.3%)            │
   ▼  export                                                                                  │
model.onnx (opset 15, input [1,1,28,28] → probs [1,40])  +  bot_strokes/*.json (200 bức/đề) ◄┘
   │  scripts/copy_to_targets.sh
   ├─► Assets/Resources/AI/model.onnx ──(Editor: AiModelConverter)──► StreamingAssets/AI/model.sentis
   ├─► Assets/StreamingAssets/AI/{categories.json, bot_strokes/ (30/đề, bot offline)}
   └─► server/ai-service/models/{model.onnx, categories.json, bot_strokes/}
```

## 3. Luồng một trận Thách đấu

```
Client A                       Nakama (authoritative)                     ai-service
 │ AddMatchmaker("*",2,2) ───►│                                             │
 │      (10 giây không có ai) │                                             │
 │ RemoveMatchmaker           │                                             │
 │ RPC find_bot_match ───────►│ matchCreate(bot=true) ── GET /bot/strokes ─►│ chọn bức vẽ theo độ khó
 │ JoinMatch ────────────────►│ WAITING → COUNTDOWN(3s) ── STATE ──► A      │
 │                            │ DRAWING(40s): bot phát nét theo t ─► A      │
 │ STROKE_BATCH (100 ms) ────►│ kiểm tra định dạng/giới hạn, lưu, chuyển tiếp│
 │                            │ hết giờ → POST /score (A), POST /score (bot)►│ CNN đoán lại mỗi 250 ms
 │                            │ ◄──── {first_recognized_ms, final_prob, top3}│
 │ ◄──────── RESULT ──────────│ quyết định thắng thua, rank_points ±, lịch sử│
```

Luật thắng (server và bot offline dùng chung): AI nhận đúng đề sớm hơn (chênh > 300 ms) thắng; cùng lúc hoặc không ai
được nhận ra thì so xác suất đúng đề lúc hết giờ; chênh < 0.03 → hòa. Thoát giữa trận → bên còn lại thắng.
Điểm hạng: thắng +25, thua −10, không âm (bot không có điểm hạng).

## 3b. Tài khoản

Chi tiết: [accounts.md](accounts.md). Khách (device) / email / Google / Apple → Nakama; hook kiểm tra + giới hạn tần suất;
hồ sơ + tiến độ trong storage (chỉ server ghi); quên mật khẩu: Nakama → ai-service `/internal/mail` → SMTP (Mailpit khi dev);
xóa tài khoản xóa storage + điểm hạng + ảnh S3.

```
 App ──AuthenticateEmail/Device, LinkEmail──▶ Nakama ──before/after hooks (account.ts)──▶ Postgres (users, storage)
     ──RPC get_profile / progress_sync / delete_account──▶ Nakama
     ──RPC (HTTP key) password_reset_* / app_config──▶ Nakama ──/internal/mail──▶ ai-service ──SMTP──▶ Mailpit / SES
```

## 4. Assembly Unity

| Assembly | Nội dung | Điều kiện |
|---|---|---|
| VeCuChiTay | Toàn bộ game (2D, AI, 3D, giao diện, bot offline, giao diện mạng trừu tượng) | luôn có |
| VeCuChiTay.Online | NakamaNetworkService, NakamaDuelSession | `NAKAMA_SDK` (tự bật khi có package Nakama) |
| VeCuChiTay.AR | ArExhibit (AR Foundation) | `AR_FOUNDATION` (tự bật khi có AR Foundation) |
| VeCuChiTay.MediaPipe | Nhận diện tay bằng camera điện thoại | `MEDIAPIPE_PLUGIN` (define thủ công) |
| VeCuChiTay.Editor / .AR.Editor | Menu AirDraw, chuyển model, cấu hình AR, manifest Android | Editor |

Các phần tùy chọn đăng ký vào game qua factory (`NetworkServiceFactory`, `ArExhibitFactory`,
`MobileCameraSourceFactory`) → thiếu package thì game vẫn biên dịch và chạy (bot offline, ẩn AR, dùng chạm).
