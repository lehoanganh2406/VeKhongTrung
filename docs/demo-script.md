# Kịch bản demo 5 phút

Chuẩn bị: server đang chạy (`make up` trên EC2 hoặc máy local), 2 điện thoại Android đã cài bản build (Cài đặt → Máy chủ
Thách đấu = IP:7350), 1 laptop mở Unity/Nakama console. Sạc đầy, tắt thông báo.

| Thời gian | Nội dung | Thao tác | Ý chấm |
|---|---|---|---|
| 0:00–0:30 | Giới thiệu | Mở app, menu lưới chế độ; nói: Unity 2D/3D, AI tự train, AR, Cloud, Docker | Tổng quan |
| 0:30–1:15 | Deep learning trên máy | **Tự do**: vẽ con mèo → nhãn "AI đoán: con mèo 87%" thay đổi khi vẽ; viết chữ "A" rồi giữ yên → nắn thành chữ chuẩn. Nhấn F1 (desktop) cho thấy ms suy luận | DL, 2D |
| 1:15–1:45 | AI đoán hình | Đề "Vẽ: cái ô" → AI đoán trúng sau vài giây, sao + pháo giấy | DL |
| 1:45–3:00 | Thách đấu online | Hai máy cùng bấm **Thách đấu → Tìm trận**: sảnh 3D, ghép trận, đếm 3-2-1, vẽ cùng đề, thấy nét đối thủ realtime ở khung nhỏ; hết 20 giây server chấm → màn ăn mừng 3D (nhân vật nhảy, cúp xoay) → bảng kết quả (AI nhận ra lúc mấy giây, điểm hạng +25/−10) → Bảng xếp hạng | Cloud, 3D, DL |
| 3:00–3:30 | Bot | Một máy tìm trận một mình → sau 10s ghép bot (tên + avatar như người) | Cloud, DL |
| 3:30–4:15 | AR | **Bộ sưu tập 3D** → vuốt xoay bức vẽ → **Xem trong AR** → quét sàn → chạm đặt tượng, chụm phóng to, chụp ảnh | AR, 3D, Mobile |
| 4:15–4:45 | Docker / Cloud | Laptop: `docker compose ps` (4 dịch vụ healthy), Nakama console (leaderboard rank_points, storage match_history), `curl /health` ai-service | Docker, Cloud |
| 4:45–5:00 | Kết | Tắt Wi-Fi một máy → Thách đấu tự chuyển bot offline, chấm bằng AI trên máy | Mobile, DL |

Phương án dự phòng: mất mạng hội trường → dùng bot offline; AR không quét được → demo XR Simulation trong Editor.
