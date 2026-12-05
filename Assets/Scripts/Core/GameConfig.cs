using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Tất cả thông số chỉnh được của game đặt ở một chỗ.
    /// Đơn vị khoảng cách là "world unit" của camera orthographic
    /// (màn hình cao 2 * CameraSize đơn vị).
    /// Các trường để static (không const) để có thể đổi lúc chạy (ví dụ HoldDuration trên thanh công cụ).
    /// </summary>
    public static class GameConfig
    {
        // ---------------- Camera / hiển thị ----------------
        public static float CameraSize = 5f;
        /// <summary>Màu nền camera (dự phòng phía sau bầu trời SkyBackdrop).</summary>
        public static Color BackgroundColor = new Color(0.86f, 0.95f, 1f);
        public static Vector2 ReferenceResolution = new Vector2(1920, 1080);
        public static int TargetFrameRate = 60;

        // ---------------- Mạng / Input ----------------
        public static int UdpPort = 5052;
        /// <summary>Lề vùng hoạt động của camera điện thoại (giống --margin của tracker Python).</summary>
        public static float MobileCameraMargin = 0.1f;
        /// <summary>Nhận diện bàn tay trong app (BlazeHand / Inference Engine): ưu tiên GPU (compute shader), không có thì CPU.</summary>
        public static bool HandTrackingPreferGpu = true;
        /// <summary>Ngưỡng "có tay" khi đang BÁM THEO (thấp hơn ngưỡng phát hiện 0.5 → ít mất tay giữa chừng).</summary>
        public static float HandTrackPresence = 0.35f;
        /// <summary>Lỡ mất tay ngắn hơn chừng này (giây) → giữ nguyên tay + cử chỉ (không ngắt nét vẽ).</summary>
        public static float HandLostHold = 0.25f;
        /// <summary>Số khung để BẮT ĐẦU vẽ / để THÔI vẽ (vào nhanh, ra chậm → nét không đứt vì nhấp nháy).</summary>
        public static int HandDrawEnterFrames = 2, HandDrawExitFrames = 6;
        /// <summary>Quá thời gian này (giây) không có gói UDP thì chuyển sang chuột.</summary>
        public static float InputTimeout = 1.0f;
        /// <summary>Hệ số làm mượt hàm mũ (0..1) quy về 60 fps. Lớn = bám nhanh, nhỏ = mượt.</summary>
        public static float SmoothingAlpha = 0.35f;
        /// <summary>Vùng chết: dịch chuyển nhỏ hơn (world unit) bị bỏ qua để chống rung.</summary>
        public static float DeadZone = 0.025f;
        /// <summary>Dịch chuyển lớn hơn ngưỡng này thì bám ngay (alpha = 1) để không bị trễ khi vung tay nhanh.</summary>
        public static float FastMoveDistance = 1.2f;
        /// <summary>Cho phép kích hoạt nút bằng cách giữ chuột (không bấm) trên nút.</summary>
        public static bool DwellWithMouse = false;

        // ---------------- Vẽ ----------------
        public static float MinPointDistance = 0.05f;
        public static readonly Color[] Palette =
        {
            // Bút sáp trên giấy trắng (hộp bút màu bên trái chế độ Tự do)
            new Color(0.24f, 0.66f, 0.99f), // xanh dương
            new Color(0.95f, 0.3f, 0.32f),  // đỏ
            new Color(1f, 0.54f, 0.24f),    // cam
            new Color(1f, 0.76f, 0.1f),     // vàng
            new Color(0.25f, 0.75f, 0.42f), // xanh lá
            new Color(0.61f, 0.42f, 1f),    // tím
            new Color(1f, 0.44f, 0.65f),    // hồng
            new Color(0.17f, 0.18f, 0.26f), // mực (đen dịu)
        };
        public static readonly string[] PaletteNames = { "Xanh dương", "Đỏ", "Cam", "Vàng", "Xanh lá", "Tím", "Hồng", "Đen" };
        /// <summary>Số cột của BẢNG MÀU đầy đủ (nút "Bảng màu" trong hộp bút) — mỗi cột một sắc độ.</summary>
        public const int FullPaletteColumns = 12;
        /// <summary>
        /// BẢNG MÀU đầy đủ (60 màu, 5 hàng × 12): 12 sắc độ (đỏ → hồng tím) × 4 hàng sáng → tối
        /// (pastel, tươi nhạt, tươi, đậm) + hàng màu trung tính: trắng, xám, đen, các màu da và nâu.
        /// </summary>
        public static readonly Color[] FullPalette = BuildFullPalette();

        static Color[] BuildFullPalette()
        {
            var r = new System.Collections.Generic.List<Color>();
            float[,] rows = { { 0.3f, 1f }, { 0.6f, 1f }, { 0.88f, 0.96f }, { 0.9f, 0.6f } };   // (bão hòa, độ sáng)
            for (int row = 0; row < rows.GetLength(0); row++)
                for (int h = 0; h < FullPaletteColumns; h++)
                    r.Add(Color.HSVToRGB(h / (float)FullPaletteColumns, rows[row, 0], rows[row, 1]));
            string[] neutral = { "#FFFFFF", "#C8CDD6", "#8A93A3", "#4A5060", "#1E1F26", "#FBE0C8", "#F1C09A", "#D4945F",
                                 "#A86B3C", "#7A4A26", "#4E2F18", "#E9D8A6" };
            foreach (var hex in neutral)   // tự đọc #RRGGBB (không gọi API native → test ngoài Unity vẫn chạy)
            {
                int v = System.Convert.ToInt32(hex.Substring(1), 16);
                r.Add(new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f));
            }
            return r.ToArray();
        }
        public static readonly float[] BrushWidths = { 0.06f, 0.12f, 0.22f };
        public static readonly string[] BrushWidthNames = { "Mảnh", "Vừa", "Đậm" };
        /// <summary>Bán kính đầu cục tẩy (world): Nhỏ / Vừa / To / Rất to — chọn ở bảng cỡ tẩy cạnh nút Cục tẩy.</summary>
        public static readonly float[] EraserRadii = { 0.12f, 0.25f, 0.45f, 0.75f };
        public const int DefaultEraserSize = 1;
        /// <summary>Tô màu (Tự do): nét được làm dày thêm chừng này (world) khi tìm vùng kín → khe hở &lt; 2× giá trị vẫn bị bịt.</summary>
        public const float FillGapClose = 0.1f;

        // ------------------------------------------------------------------ Kiểm tra (ôn lại màn đã qua)
        /// <summary>Số câu mỗi bài kiểm tra (lấy ngẫu nhiên trong các màn đã có ≥ 1 sao, trộn mọi chủ đề).</summary>
        public const int QuizQuestions = 5;
        /// <summary>
        /// Chấm bài kiểm tra: bé vẽ TỪ TRÍ NHỚ (không có nét mờ, vẽ chỗ nào / to nhỏ tùy ý) → bức vẽ được co + dời cho khớp khung
        /// hình mẫu rồi chấm như màn tô nhưng dễ hơn: dung sai (× đường chéo), độ phủ tối thiểu mỗi nét, độ chính xác.
        /// </summary>
        public const float QuizTolerance = 0.1f, QuizCoverage = 0.7f, QuizPrecision = 0.65f;
        public static int DefaultColorIndex = 0;
        public static int DefaultWidthIndex = 1;
        /// <summary>Xòe bàn tay giữ bao lâu (giây) để xóa hết.</summary>
        public static float PalmClearHold = 1.0f;

        // ---------------- Giữ yên để nắn hình ----------------
        public static float HoldDuration = 3f;
        public static readonly float[] HoldDurationOptions = { 1.5f, 2f, 3f };
        public static float HoldRadius = 0.25f;
        /// <summary>Chỉ hiện vòng tiến trình sau khi đã giữ yên được chừng này giây (tránh nhấp nháy).</summary>
        public static float HoldShowDelay = 0.3f;
        /// <summary>Nét phải dài tối thiểu (world unit) mới được nắn.</summary>
        public static float HoldMinStrokeLength = 0.8f;

        // ---------------- Nhận dạng hình ----------------
        public static int RecognizerResample = 64;
        public static float LineStraightness = 0.9f;
        public static float ClosedGapRatio = 0.2f;
        public static float CircleMaxCV = 0.18f;
        public static float EllipseMinAspect = 1.25f;
        public static float EllipseMaxError = 0.12f;
        /// <summary>epsilon của Ramer–Douglas–Peucker tính theo đường chéo khung bao.</summary>
        public static float RdpEpsilonRatio = 0.08f;
        /// <summary>Đỉnh có góc lớn hơn (độ) bị coi là thẳng hàng và bị bỏ.</summary>
        public static float CollinearAngle = 155f;
        public static float RightAngleTolerance = 15f;
        public static float SquareMinRatio = 0.85f;
        public static float SquareMaxRatio = 1.15f;
        /// <summary>Sai số trung bình tối đa (theo đường chéo) để chấp nhận đa giác.</summary>
        public static float PolygonMaxError = 0.06f;
        /// <summary>Bộ dò góc theo độ cong: tỉ lệ độ cong tối đa nằm ở khúc GIỮA các cạnh (đa giác ≈ 0, hình tròn ≈ 0.6).</summary>
        public static float PolygonSideTurnMax = 0.3f;

        // ---------------- Nhận dạng chữ viết tay / $P ----------------
        /// <summary>Các nét cách nhau không quá chừng này (giây) được gom vào cùng một nhóm (một chữ).</summary>
        public static float StrokeGroupTimeout = 1.5f;
        /// <summary>
        /// Nét mới bắt đầu GẦN nhóm đang viết (trong khung bao nhóm nới thêm StrokeGroupNearRatio × cạnh lớn) vẫn thuộc nhóm
        /// nếu cách nét trước ≤ StrokeGroupMaxTimeout giây — vẽ bằng tay trên không chậm hơn (thả ngón, đưa tay sang nét sau).
        /// </summary>
        public static float StrokeGroupMaxTimeout = 4f;
        public static float StrokeGroupNearRatio = 0.35f;
        /// <summary>Số điểm resample của $P.</summary>
        public static int PDollarPoints = 32;
        /// <summary>Khoảng cách trung bình mỗi điểm (khung bao = 1) ứng với điểm số 0.</summary>
        public static float PDollarDistanceScale = 0.25f;
        /// <summary>Điểm $P tối thiểu để chấp nhận kết quả.</summary>
        public static float PDollarAccept = 0.72f;
        /// <summary>Dưới PDollarAccept nhưng ≥ ngưỡng này và bỏ xa ứng viên khác ≥ PDollarAcceptMargin → vẫn nhận.</summary>
        public static float PDollarAcceptLow = 0.66f;
        public static float PDollarAcceptMargin = 0.06f;
        /// <summary>Nối nét đứt cho nhận dạng hình học: khoảng hở &lt; tỉ lệ này × cạnh lớn nhất khung bao.</summary>
        public static float ChainGapRatio = 0.18f;
        /// <summary>Độ tin cậy tối thiểu của nhận dạng hình học (nhóm 1 nét) để dùng luôn kết quả.</summary>
        public static float GeometricAccept = 0.3f;
        /// <summary>Nhóm 1 nét: $P thắng hình học nếu điểm hình $P khác cao hơn điểm $P của hình học ít nhất chừng này.</summary>
        public static float PDollarOverGeometricMargin = 0.04f;
        /// <summary>Số lần vẽ gợi ý khi "Dạy mẫu" một ký tự.</summary>
        public static int TeachSamplesSuggested = 3;

        // ---------------- Làm đẹp ----------------
        public static float MorphDuration = 0.3f;
        public static float ShapeLabelDuration = 1.5f;

        // ---------------- Đồng hồ màn chơi (mặc định tắt, xem ChallengeTimerEnabled) ----------------
        public static float ChallengeTime = 30f;

        // ---------------- Bé tập vẽ (tự vẽ theo hình mẫu, bấm ✓ để chấm) — mảng theo độ khó Dễ / Vừa / Khó ----------------
        /// <summary>Bán kính "sát hình mẫu" (tỉ lệ đường chéo khung hình mẫu).</summary>
        public static readonly float[] TraceTolerance = { 0.06f, 0.048f, 0.036f };
        /// <summary>Mỗi nét mẫu phải được tô qua tối thiểu chừng này (thiếu nét / nửa nét = chưa xong).</summary>
        public static readonly float[] TraceCoverage = { 0.88f, 0.91f, 0.94f };
        /// <summary>Tỉ lệ mực của bé phải nằm sát hình mẫu (chặn tô nguệch ngoạc phủ kín cả vùng).</summary>
        public static readonly float[] TracePrecision = { 0.72f, 0.8f, 0.86f };
        /// <summary>Độ đậm của nét mẫu.</summary>
        public static readonly float[] GuideAlpha = { 0.85f, 0.55f, 0.28f };
        /// <summary>Độ dày nét mẫu (world unit) — thiết kế theo màn cao ~6 đơn vị.</summary>
        public static readonly float[] GuideWidth = { 0.32f, 0.24f, 0.16f };
        /// <summary>Đồng hồ đếm ngược (mặc định tắt cho trẻ em).</summary>
        public static bool ChallengeTimerEnabled = false;
        /// <summary>Kích thước nội dung màn chơi tối đa (world unit) — tránh chữ quá to trên tablet.</summary>
        public static float LevelMaxHeight = 7.2f;
        /// <summary>Điểm (0..100) cho 3 sao / 2 sao khi tô đạt (đạt luôn được ít nhất 1 sao).</summary>
        public static float KidStar3 = 85f, KidStar2 = 70f;
        /// <summary>Mỗi lần bấm ✓ khi bức vẽ chưa đạt trừ chừng này điểm (phạt nhẹ).</summary>
        public static float RetryPenalty = 4f;
        /// <summary>Điểm $P cho 3 sao / 2 sao ở màn tự viết.</summary>
        public static float FreeStar3 = 0.86f, FreeStar2 = 0.78f;
        public static readonly string[] Praises =
        {
            "Giỏi quá!", "Tuyệt vời!", "Xuất sắc!", "Bé làm tốt lắm!", "Siêu quá!", "Đẹp quá!", "Hoan hô!", "Cừ lắm!",
        };
        /// <summary>Tổng số sao cần để mở từng sticker con vật.</summary>
        public static readonly int[] StickerThresholds = { 3, 10, 20, 35, 50, 70, 95, 125, 160, 200 };
        /// <summary>Số nhãn dán tải lên từ máy giữ tối đa (đầy → xóa ảnh cũ nhất).</summary>
        public const int MaxUserStickers = 9;
        /// <summary>Cạnh dài tối đa (px) của ảnh nhãn dán tải lên (bộ chọn ảnh thu nhỏ trước khi trả về).</summary>
        public const int UserStickerMaxSize = 512;

        // ---------------- Di chuyển / phóng to (Tự do) ----------------
        /// <summary>Nhấn giữ yên bao lâu (giây) trên nét / nhãn thì "nhấc" nó lên để kéo đi.</summary>
        public const float LongPressTime = 0.45f;
        /// <summary>Lệch quá khoảng này (world) trong lúc giữ → coi là đang vẽ, không nhấc.</summary>
        public const float LongPressRadius = 0.12f;
        /// <summary>Khoảng hở (world, cộng nửa độ dày hai nét) vẫn coi hai nét là DÍNH NHAU → kéo cùng một hình.</summary>
        public const float MoveGroupGap = 0.06f;
        /// <summary>Chạm cách nét bao xa (world, cộng nửa độ dày) vẫn tính là chạm trúng nét.</summary>
        public const float PickTolerance = 0.12f;
        /// <summary>Cạnh dài nhỏ nhất / lớn nhất (world) của nhãn dán khi phóng to / thu nhỏ.</summary>
        public const float StickerMinSize = 0.5f, StickerMaxSize = 7f;
        /// <summary>Đường kính chấm kéo đổi cỡ ở góc khung nhãn đang chọn (world).</summary>
        public const float StickerHandleSize = 0.42f;
        /// <summary>Đường kính thùng rác góc dưới phải tờ giấy (world) — kéo nhãn / hình vào để xóa.</summary>
        public const float TrashSize = 0.95f;
        /// <summary>CHẠM 2 LẦN để chọn: lần chạm thứ hai phải tới trong khoảng này (giây) sau lần đầu…</summary>
        public const float DoubleTapTime = 0.4f;
        /// <summary>…và cách chỗ chạm đầu không quá khoảng này (world).</summary>
        public const float DoubleTapRadius = 0.4f;
        /// <summary>Cạnh dài nhỏ nhất (world) của HÌNH VẼ khi thu nhỏ; lớn nhất = cạnh dài tờ giấy.</summary>
        public const float ShapeMinSize = 0.3f;

        // ---------------- AI nhận dạng bức vẽ (CNN) ----------------
        /// <summary>Số lần suy luận tối đa mỗi giây khi đang vẽ.</summary>
        public static float AiMaxRatePerSecond = 5f;
        /// <summary>Xác suất tối thiểu để coi là AI "đoán ra" (đề đứng top-1).</summary>
        public static float AiRecognizeProb = 0.5f;
        /// <summary>Thời gian một lượt "AI đoán hình" / Thách đấu (giây).</summary>
        public static float AiRoundSeconds = 40f;
        /// <summary>AI đoán hình: AI nhận ra trước chừng này giây → 3 sao / 2 sao (còn lại 1 sao).</summary>
        public static float AiStar3Seconds = 12f, AiStar2Seconds = 25f;
        /// <summary>Thách đấu: thời gian vẽ (giây). Bản online lấy từ máy chủ (DRAWING_SEC trong server/nakama/src/config.ts — giữ bằng nhau);
        /// giá trị này dùng cho trận bot offline.</summary>
        public static float DuelDrawSeconds = 40f;
        /// <summary>Hệ số kéo dài thời gian vẽ của BOT (Dễ / Vừa / Khó) — dữ liệu bot là người vẽ chuột, bé vẽ bằng tay chậm hơn.</summary>
        public static float BotPaceEasy = 3.4f, BotPaceNormal = 2.8f, BotPaceHard = 2.2f;

        // ---------------- Thách đấu online (Nakama) ----------------
        /// <summary>
        /// Tìm trận: màn hình chỉ ĐẾM LÊN (1, 2, 3… giây, không giới hạn); ngầm chọn ngẫu nhiên một mốc trong
        /// [MatchmakingBotMin, MatchmakingBotMax] giây — chưa có người thật tới mốc đó thì ghép với máy (BOT).
        /// </summary>
        public static float MatchmakingBotMin = 10f, MatchmakingBotMax = 20f;
        /// <summary>Bấm "Đấu với bot" (offline): giả lập tìm ngắn ngẫu nhiên trong khoảng này (giây).</summary>
        public static float OfflineSearchMin = 1.5f, OfflineSearchMax = 3.5f;

        /// <summary>Mốc ghép BOT ngẫu nhiên cho một lần tìm trận.</summary>
        public static float RandomBotWait(System.Random rng = null)
        {
            double u = rng != null ? rng.NextDouble() : UnityEngine.Random.value;
            return MatchmakingBotMin + (float)u * Mathf.Max(0f, MatchmakingBotMax - MatchmakingBotMin);
        }
        /// <summary>Gửi nét vẽ theo lô mỗi chừng này giây.</summary>
        public static float StrokeBatchInterval = 0.1f;
        /// <summary>Đo ping mỗi chừng này giây khi đang trong trận (ghi log đánh giá).</summary>
        public static float PingInterval = 2f;

        // ---------------- Giao diện responsive / mobile ----------------
        /// <summary>DPI dùng khi Screen.dpi không xác định.</summary>
        public static float FallbackDpi = 160f;
        /// <summary>Cạnh nút tối thiểu (mm) cho ngón tay trẻ em (~44pt theo Apple HIG).</summary>
        public static float MinButtonMm = 7f;
        /// <summary>Nút không bao giờ to hơn tỉ lệ này của chiều cao canvas (tránh nút khổng lồ trên điện thoại).</summary>
        public static float MaxButtonFracOfHeight = 0.105f;
        /// <summary>Cạnh nút tối thiểu (đơn vị canvas 1920x1080) trên màn hình lớn.</summary>
        public static float MinButtonUnits = 72f;
        /// <summary>Cạnh nút mong muốn trên thanh công cụ (đơn vị canvas).</summary>
        public static float ToolbarButtonSize = 96f;
        /// <summary>Lề (world unit) giữa vùng vẽ nội dung và mép vùng chơi.</summary>
        public static float PlayAreaPadding = 0.4f;
        /// <summary>Số điểm tối đa một nét; vượt quá thì gộp bớt điểm (tiết kiệm bộ nhớ trên điện thoại).</summary>
        public static int MaxPointsPerStroke = 1200;
        /// <summary>FPS trung bình thấp hơn ngưỡng này (2 lần đo 5 giây liên tiếp) → tắt nhận diện tay, gợi ý dùng chạm.</summary>
        public static float MinFpsForHandTracking = 20f;

        // ---------------- Giao diện ----------------
        public static float DwellTime = 1f;
        public static int FontSizeSmall = 22, FontSizeNormal = 30, FontSizeLarge = 48, FontSizeHuge = 160;

        // ---------------- Đánh giá ----------------
        public static int RecognitionTestTrials = 20;
        public static float PerfLogInterval = 1f;
    }
}
