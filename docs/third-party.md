# Thành phần bên thứ ba

| Thành phần | Nguồn | Giấy phép | Dùng ở |
|---|---|---|---|
| Mô hình BlazeHand: `hand_detector.onnx`, `hand_landmarks_detector.onnx`, `hand_anchors.csv` | Google MediaPipe Hands, bản ONNX của Unity: huggingface.co/unity/inference-engine-blaze-hand (phiên bản 2.2.0) | Apache-2.0 | `Assets/Resources/AI/Hand/` — nhận diện bàn tay trong app (`Input/HandTracking/`) |
| Ảnh mẫu bàn tay `hand_sample.jpg` | Ảnh ví dụ của MediaPipe Hand Landmarker (storage.googleapis.com/mediapipe-tasks/hand_landmarker/woman_hands.jpg) | Ảnh ví dụ công khai của MediaPipe — chưa xác minh giấy phép riêng của ảnh; thay bằng ảnh tự chụp nếu cần | Chỉ dùng cho unit test (`Assets/Tests/EditMode/Data/`), KHÔNG đóng gói vào app |
| Dữ liệu Quick, Draw! | Google Creative Lab (quickdraw.withgoogle.com/data) | CC BY 4.0 | Train CNN (`ml/`), nét vẽ của bot |
| MediaPipe (Python) | google-ai-edge/mediapipe | Apache-2.0 | `PythonTracker/` (desktop) |
| Nakama | Heroic Labs | Apache-2.0 | `server/` |
| Font **Baloo 2** (bản ExtraBold) | The Baloo 2 Project Authors — github.com/EkType/Baloo2, tải từ Google Fonts | SIL OFL 1.1 (`Assets/Fonts/Baloo2-OFL.txt`) | `Assets/Fonts/Baloo2-ExtraBold.ttf` — tiêu đề, chữ trên nút |
| Font **Nunito** (bản Bold) | The Nunito Project Authors — github.com/googlefonts/nunito, tải từ Google Fonts | SIL OFL 1.1 (`Assets/Fonts/Nunito-OFL.txt`) | `Assets/Fonts/Nunito-Bold.ttf` — chữ nội dung |

Hai font là font biến thiên (variable) trên Google Fonts; bản tĩnh ExtraBold (Baloo 2, wght 800) và Bold (Nunito, wght 700)
được tách bằng `fontTools.varLib.instancer` (Unity Text cũ chỉ đọc bản mặc định của font biến thiên). OFL cho phép sửa đổi
và đóng gói kèm app; cả hai không có "Reserved Font Name" nên giữ nguyên tên.
Linh vật **Bi Bút Chì**, avatar con vật, nút/thẻ/biểu tượng là hình GỐC vẽ bằng code (`Assets/Scripts/UI/Kid/`), không dùng
nhân vật hay hình có bản quyền.

Toán pre/post-processing BlazeHand viết lại theo mẫu "BlazeDetectionSample/Hand" của Unity (inference-engine-samples,
Apache-2.0), lấy mẫu ảnh trên CPU thay cho compute shader để chạy mọi thiết bị.

**Ảnh "Hình mẫu" Thách đấu** (`Assets/Resources/AI/Samples/<id>.png`, 40 ảnh 256×256): ảnh PNG của bộ **Noto Emoji**
(Google, https://github.com/googlefonts/noto-emoji, thẻ v2.047, thư mục `png/512`) — phần ảnh theo **Apache License 2.0**
(phông chữ của bộ này mới là OFL). Đã thu nhỏ từ 512 px; tên tệp = id đề trong `categories.json`.
