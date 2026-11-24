# Thành phần bên thứ ba

| Thành phần | Nguồn | Giấy phép | Dùng ở |
|---|---|---|---|
| Mô hình BlazeHand: `hand_detector.onnx`, `hand_landmarks_detector.onnx`, `hand_anchors.csv` | Google MediaPipe Hands, bản ONNX của Unity: huggingface.co/unity/inference-engine-blaze-hand (phiên bản 2.2.0) | Apache-2.0 | `Assets/Resources/AI/Hand/` — nhận diện bàn tay trong app (`Input/HandTracking/`) |
| Ảnh mẫu bàn tay `hand_sample.jpg` | Ảnh ví dụ của MediaPipe Hand Landmarker (storage.googleapis.com/mediapipe-tasks/hand_landmarker/woman_hands.jpg) | Ảnh ví dụ công khai của MediaPipe — chưa xác minh giấy phép riêng của ảnh; thay bằng ảnh tự chụp nếu cần | Chỉ dùng cho unit test (`Assets/Tests/EditMode/Data/`), KHÔNG đóng gói vào app |
| Dữ liệu Quick, Draw! | Google Creative Lab (quickdraw.withgoogle.com/data) | CC BY 4.0 | Train CNN (`ml/`), nét vẽ của bot |
| MediaPipe (Python) | google-ai-edge/mediapipe | Apache-2.0 | `PythonTracker/` (desktop) |
| Nakama | Heroic Labs | Apache-2.0 | `server/` |

Toán pre/post-processing BlazeHand viết lại theo mẫu "BlazeDetectionSample/Hand" của Unity (inference-engine-samples,
Apache-2.0), lấy mẫu ảnh trên CPU thay cho compute shader để chạy mọi thiết bị.
