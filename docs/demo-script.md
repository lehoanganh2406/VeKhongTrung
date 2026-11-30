# Kịch bản demo 5 phút

Chuẩn bị: server đang chạy (`make up` trên EC2 hoặc máy local), 2 điện thoại Android đã cài bản build (địa chỉ máy chủ trong
`Assets/Resources/ServerConfig.json` lúc build; bản Development đổi được ở Cài đặt → Máy chủ (bản thử)); máy 1 chưa từng mở app,
máy 2 đã có tài khoản email; laptop mở Mailpit http://localhost:8025 (dev), 1 laptop mở Unity/Nakama console. Sạc đầy, tắt thông báo.

| Thời gian | Nội dung | Thao tác | Ý chấm |
|---|---|---|---|
| 0:00–0:30 | Giới thiệu + app thật | Máy 1 mở app: Splash (phiên bản, kiểm tra máy chủ) → hướng dẫn 3 trang (bỏ qua) → Chào mừng → **Chơi ngay** (khách "Bé Mèo 42") → menu lưới; nói: Unity 2D/3D, AI tự train, AR, Cloud, Docker | Mobile, Cloud |
| 0:30–1:15 | Deep learning trên máy | **Tự do**: vẽ con mèo → nhãn "AI đoán: con mèo 87%" thay đổi khi vẽ; viết chữ "A" rồi giữ yên → nắn thành chữ chuẩn. Nhấn F1 (desktop) cho thấy ms suy luận | DL, 2D |
| 1:15–1:45 | AI đoán hình | Đề "Vẽ: cái ô" → AI đoán trúng sau vài giây, sao + pháo giấy | DL |
| 1:45–3:00 | Thách đấu online | Hai máy cùng bấm **Thách đấu → Tìm trận**: sảnh 3D, ghép trận, đếm 3-2-1, vẽ cùng đề, thấy nét đối thủ realtime ở khung nhỏ; hết 40 giây server chấm → màn ăn mừng 3D (nhân vật nhảy, cúp xoay) → bảng kết quả (AI nhận ra lúc mấy giây, điểm hạng +25/−10) → Bảng xếp hạng | Cloud, 3D, DL |
| 3:00–3:30 | Bot | Một máy tìm trận một mình → đồng hồ đếm lên, sau mốc ngẫu nhiên 10–20 s ghép bot (tên + avatar như người) | Cloud, DL |
| 3:30–4:15 | AR | **Bộ sưu tập 3D** → vuốt xoay bức vẽ → **Xem trong AR** → quét sàn → chạm đặt tượng, chụm phóng to, chụp ảnh | AR, 3D, Mobile |
| 4:15–4:35 | Tài khoản | Máy 1 (khách, vừa có sao + bức vẽ) → avatar góc trái → Hồ sơ (cấp, XP, thống kê trận vừa đấu) → **Liên kết tài khoản** (cổng phụ huynh "a × b") → email + mật khẩu → vẫn giữ tiến độ. Máy 2 Đăng xuất → Đăng nhập email đó → sao + bộ sưu tập đồng bộ về (chấm xanh cạnh avatar). (Tùy thời gian: Quên mật khẩu → mã 6 số hiện trong Mailpit) | Cloud |
| 4:35–4:45 | Docker / Cloud | Laptop: `docker compose ps` (4 dịch vụ healthy), Nakama console (leaderboard rank_points, storage profile / progress / match_history), `make test-full` chạy nền | Docker, Cloud |
| 4:45–5:00 | Kết | Tắt Wi-Fi một máy → Thách đấu tự chuyển bot offline, chấm bằng AI trên máy | Mobile, DL |

Phương án dự phòng: mất mạng hội trường → "Chơi ngay" vẫn vào được (khách offline, tự lên máy chủ khi có mạng), Thách đấu dùng bot offline; AR không quét được → demo XR Simulation trong Editor.
