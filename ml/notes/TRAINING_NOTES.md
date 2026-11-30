# Sổ tay huấn luyện CNN nhận dạng bức vẽ (phục vụ báo cáo)

## 1. Dữ liệu
- Nguồn: **Google Quick, Draw!** (giấy phép CC BY 4.0), file *simplified* ndjson theo từng category
  (`storage.googleapis.com/quickdraw_dataset/full/simplified/<category>.ndjson`).
- 40 category thân thiện trẻ em (xem `categories.json`, có tên tiếng Việt và emoji).
- Chỉ lấy các bức vẽ có `recognized = true`. Bộ tải đọc **stream** N dòng đầu mỗi file, không tải cả file
  (file đầy đủ ~2.6 GB; chỉ cần ~100 MB).
- Mỗi category: **4000** bức vẽ cho train/val/test (80/10/10, chia theo bức vẽ để không rò rỉ) +
  **200** bức vẽ khác dành cho BOT (không dùng để train).

## 2. Tiền xử lý — rasterizer dùng chung
`quickdraw_ml/rasterizer.py` (port y hệt sang C# `Assets/Scripts/AI/DrawingRasterizer.cs`, dùng chung trong ai-service):
khung bao → co đều giữ tỉ lệ vào vùng 24×24 (padding 2) của ảnh **28×28** → vẽ đoạn thẳng độ dày **1.6 px**
với khử răng cưa tuyến tính (`clamp(r + 0.5 − d, 0, 1)`), chồng nét lấy max. Kiểm chứng bằng file golden
`golden/rasterizer_golden.txt` (10 bức vẽ, gồm 3 bức Quick, Draw! thật): Python, C# và ai-service khớp sai số < 1e-5.

## 3. Tăng cường dữ liệu và "nét vẽ dang dở"
- Mỗi bức vẽ train sinh 2 mẫu: **đủ nét** và **dang dở** (giữ ngẫu nhiên 30–100% số nét đầu) → model đoán được
  khi bé đang vẽ (chế độ "AI đoán hình", Thách đấu).
- Augmentation nhẹ trên nét trước khi raster: xoay ±12°, co giãn từng trục 0.85–1.15, nghiêng ±0.15.
- Tổng: 256,000 ảnh train, 16 000 val (+16 000 val dang dở), 16 000 test (+16 000 test dang dở).

## 4. Mô hình
SketchCNN (398,568 tham số, ONNX 1558 KB):
```
[Conv3x3(32)+BN+ReLU+MaxPool] → [Conv3x3(64)+BN+ReLU+MaxPool] → [Conv3x3(128)+BN+ReLU+MaxPool]
→ Flatten(1152) → Linear(256) + ReLU + Dropout(0.3) → Linear(40)   (+ Softmax khi xuất ONNX)
```
Huấn luyện: Adam (lr tối đa 2e-3, weight decay 1e-4), OneCycle LR, label smoothing 0.05, batch 256, 12 epoch,
GPU Apple (MPS) ~26 s/epoch (tổng ~6.5 phút).

## 5. Quá trình train
| Epoch | Loss | Val top-1 | Val top-3 | Val dang dở top-1 | Giây |
|---|---|---|---|---|---|
| 1 | 1.903 | 82.8% | 94.3% | 70.0% | 32.6 |
| 2 | 1.142 | 86.3% | 95.8% | 75.1% | 25.1 |
| 3 | 1.011 | 88.7% | 97.0% | 78.8% | 26.8 |
| 4 | 0.937 | 90.3% | 97.5% | 80.4% | 25.8 |
| 5 | 0.891 | 90.6% | 97.8% | 80.7% | 25.6 |
| 6 | 0.854 | 91.0% | 97.8% | 81.0% | 26.4 |
| 7 | 0.822 | 91.5% | 97.9% | 81.7% | 26.9 |
| 8 | 0.786 | 91.5% | 98.0% | 82.4% | 25.5 |
| 9 | 0.749 | 91.8% | 98.2% | 82.7% | 26.6 |
| 10 | 0.712 | 91.9% | 98.2% | 83.0% | 27.2 |
| 11 | 0.683 | 92.1% | 98.2% | 83.3% | 26.6 |
| 12 | 0.666 | 92.0% | 98.2% | 83.3% | 25.9 |

## 6. Kết quả trên tập test (`output/metrics.json`, `output/confusion_matrix.png`)
| Chỉ số | Đủ nét | Dang dở (30–80% số nét) |
|---|---|---|
| Top-1 | **92.8%** | 83.2% |
| Top-3 | **98.4%** | 93.8% |

Lớp tốt nhất: bicycle 100%, ladder 99%, rainbow 99%, sailboat 98%, birthday_cake 98%, butterfly 98%, house 98%, star 98%.
Lớp khó nhất: dog 70%, bird 80%, cat 81%, pig 84%, duck 85%, elephant 86%, moon 86%, rabbit 90%.

Cặp hay nhầm nhất (thực tế → dự đoán):
| Thực tế | Dự đoán | Số lần |
|---|---|---|
| duck | bird | 44 |
| bird | duck | 41 |
| elephant | dog | 29 |
| dog | pig | 29 |
| dog | elephant | 27 |
| banana | moon | 26 |
| pig | dog | 25 |
| cat | pig | 23 |
| moon | banana | 22 |
| cat | dog | 20 |

Nhận xét: các con vật bốn chân / có cánh vẽ đơn giản (chó–heo–voi, vịt–chim) khó phân biệt ở 28×28;
đồ vật có hình dạng đặc trưng (nhà, cầu vồng, thang, xe đạp) gần như tuyệt đối.

## 7. Xuất model
- `output/model.onnx`: opset **15**, đầu vào `input` [1,1,28,28] float (0..1, 1 = nét), đầu ra `probs` [1,40].
  Toán tử: Conv, Relu, MaxPool, Flatten, Gemm, Softmax (BatchNorm được gộp vào Conv khi xuất) — đều được
  Unity Inference Engine hỗ trợ. Sai khác torch ↔ onnxruntime: 2.4e-07.
- `output/bot_strokes/<category>.json`: 200 bức vẽ người thật/đề, kèm confidence của model, thời điểm AI nhận ra
  và **thời gian vẽ tự sinh** (simplified không có thời gian: tốc độ bút 220–420 đơn vị/giây, nhấc bút 150–450 ms)
  → BOT "vẽ dần"; độ khó chọn theo confidence. AI nhận ra 85–100% bức vẽ của mỗi đề.

## 8. Tái lập
```bash
cd ml
python -m venv .venv && .venv/bin/pip install -r requirements.txt   # hoặc dùng Docker
.venv/bin/python -m quickdraw_ml all --per-class 4000 --epochs 12
bash scripts/copy_to_targets.sh
# Docker: docker compose -f docker-compose.ml.yml run --rm ml all
```


## Lần train 2 — nét vẽ bằng bàn tay trên không (cleaning + handnoise)
Vấn đề: model train trên nét chuột Quick, Draw! nhưng app vẽ bằng camera + AI bàn tay → nét rung, có "móc" ở đầu/cuối
(lúc chụm/thả ngón), đứt nét khi mất tay, chấm lạc. Đo bằng `python -m quickdraw_ml.evaluate_hand` (4000 bức test,
nét giả lập `handnoise.simulate`):

| Model / đầu vào | Nét gốc top-1 | Vẽ tay top-1 | Vẽ tay top-3 |
|---|---|---|---|
| Model cũ, nét thô | 92.4% | 77.3% | 92.6% |
| Model cũ + làm sạch nét | 92.1% | 85.5% | 96.0% |
| **Model mới + làm sạch nét** | **92.5%** | **91.3%** | **97.6%** |

- `cleaning.py` (port 1:1 `Assets/Scripts/Shapes/StrokeCleaner.cs`, golden `ml/golden/cleaning_golden.txt`): nối nét đứt
  (< 4% khung), bỏ chấm lạc (< 1.5%), lấy mẫu đều 1% + trung bình trượt ±2, cắt móc (góc > 95° đo giữa điểm i±4, trong
  min(15% độ dài nét, 8% khung) ở mỗi đầu), RDP ε = 2/256 khung. App (DrawingClassifier) và ai-service (scoring) đều làm sạch.
- Dataset: mỗi bức vẽ train 4 mẫu (đủ / dang dở / đủ + vẽ tay / dang dở + vẽ tay), tất cả qua cleaning. 12 epoch MPS ~52 s/epoch.
- Kết quả test chuẩn: top-1 93.2%, top-3 98.4%, dang dở top-1 83.9% (`output/metrics.json`, `output/hand_metrics.json`).
- Nhận dạng chữ/hình $P (Tự do) cũng làm sạch nét: test `HandDrawn_CleaningImprovesAccuracy` (móc, đứt nét, chấm lạc)
  90.7% → 94.3%.
