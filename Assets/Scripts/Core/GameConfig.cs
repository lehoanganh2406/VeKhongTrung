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
        public static Color BackgroundColor = new Color(0.08f, 0.09f, 0.13f);
        public static Vector2 ReferenceResolution = new Vector2(1920, 1080);
        public static int TargetFrameRate = 60;

        // ---------------- Mạng / Input ----------------
        public static int UdpPort = 5052;
        /// <summary>Lề vùng hoạt động của camera điện thoại (giống --margin của tracker Python).</summary>
        public static float MobileCameraMargin = 0.1f;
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
            new Color(1f, 1f, 1f),          // trắng
            new Color(1f, 0.32f, 0.32f),    // đỏ
            new Color(1f, 0.82f, 0.2f),     // vàng
            new Color(0.3f, 0.85f, 0.4f),   // xanh lá
            new Color(0.3f, 0.6f, 1f),      // xanh dương
        };
        public static readonly string[] PaletteNames = { "Trắng", "Đỏ", "Vàng", "Lá", "Lam" };
        public static readonly float[] BrushWidths = { 0.06f, 0.12f, 0.22f };
        public static readonly string[] BrushWidthNames = { "Mảnh", "Vừa", "Đậm" };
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

        // ---------------- Nhận dạng chữ viết tay / $P ----------------
        /// <summary>Các nét cách nhau không quá chừng này (giây) được gom vào cùng một nhóm (một chữ).</summary>
        public static float StrokeGroupTimeout = 1.5f;
        /// <summary>Số điểm resample của $P.</summary>
        public static int PDollarPoints = 32;
        /// <summary>Khoảng cách trung bình mỗi điểm (khung bao = 1) ứng với điểm số 0.</summary>
        public static float PDollarDistanceScale = 0.25f;
        /// <summary>Điểm $P tối thiểu để chấp nhận kết quả.</summary>
        public static float PDollarAccept = 0.72f;
        /// <summary>Độ tin cậy tối thiểu của nhận dạng hình học (nhóm 1 nét) để dùng luôn kết quả.</summary>
        public static float GeometricAccept = 0.3f;
        /// <summary>Nhóm 1 nét: $P thắng hình học nếu điểm hình $P khác cao hơn điểm $P của hình học ít nhất chừng này.</summary>
        public static float PDollarOverGeometricMargin = 0.04f;
        /// <summary>Số lần vẽ gợi ý khi "Dạy mẫu" một ký tự.</summary>
        public static int TeachSamplesSuggested = 3;

        // ---------------- Làm đẹp ----------------
        public static float MorphDuration = 0.3f;
        public static float ShapeLabelDuration = 1.5f;

        // ---------------- Vẽ theo mẫu ----------------
        public static float ChallengeTime = 30f;
        public static int CountdownSeconds = 3;
        public static float TemplateSize = 6f;
        public static float AccuracyWeight = 0.7f;
        public static float CoverageWeight = 0.3f;
        /// <summary>Khoảng cách trung bình bằng tỉ lệ này * kích thước mẫu thì accuracy = 0.</summary>
        public static float AccuracyTolerance = 0.12f;
        /// <summary>Điểm mẫu coi là "được tô" nếu cách nét người chơi không quá tỉ lệ này * kích thước mẫu.</summary>
        public static float CoverageRadiusRatio = 0.05f;
        public static float HeatGreenRatio = 0.03f;
        public static float HeatYellowRatio = 0.07f;
        public static float Star3 = 85f, Star2 = 65f, Star1 = 40f;
        public static float DashLength = 0.22f, DashGap = 0.16f;

        // ---------------- Bé tập vẽ (tô từng nét) — chỉ số mảng theo độ khó Dễ / Vừa / Khó ----------------
        /// <summary>Khoảng cách trung bình tối đa (tỉ lệ kích thước màn) để một nét được tính là đúng.</summary>
        public static readonly float[] TraceTolerance = { 0.075f, 0.055f, 0.04f };
        /// <summary>Tỉ lệ nét mẫu phải được tô qua tối thiểu.</summary>
        public static readonly float[] TraceCoverage = { 0.62f, 0.72f, 0.82f };
        /// <summary>Độ đậm của nét mẫu.</summary>
        public static readonly float[] GuideAlpha = { 0.85f, 0.55f, 0.28f };
        /// <summary>Độ dày nét mẫu (world unit) — thiết kế theo màn cao ~6 đơn vị.</summary>
        public static readonly float[] GuideWidth = { 0.32f, 0.24f, 0.16f };
        /// <summary>Có hiện số thứ tự nét không.</summary>
        public static readonly bool[] ShowStrokeNumbers = { true, true, false };
        /// <summary>Đồng hồ đếm ngược (mặc định tắt cho trẻ em).</summary>
        public static bool ChallengeTimerEnabled = false;
        /// <summary>Kích thước nội dung màn chơi tối đa (world unit) — tránh chữ quá to trên tablet.</summary>
        public static float LevelMaxHeight = 7.2f;
        /// <summary>Điểm (0..100) cho 3 sao / 2 sao khi tô xong (xong màn luôn được ít nhất 1 sao).</summary>
        public static float KidStar3 = 78f, KidStar2 = 55f;
        /// <summary>Mỗi lần vẽ lại một nét trừ chừng này điểm (phạt nhẹ).</summary>
        public static float RetryPenalty = 4f;
        /// <summary>Điểm $P cho 3 sao / 2 sao ở màn tự viết.</summary>
        public static float FreeStar3 = 0.86f, FreeStar2 = 0.78f;
        public static readonly string[] Praises =
        {
            "Giỏi quá!", "Tuyệt vời!", "Xuất sắc!", "Bé làm tốt lắm!", "Siêu quá!", "Đẹp quá!", "Hoan hô!", "Cừ lắm!",
        };
        public static readonly string[] Encourages = { "Thử lại nét này nhé!", "Gần đúng rồi, cố lên!", "Bé vẽ lại nhé!" };
        /// <summary>Tổng số sao cần để mở từng sticker con vật.</summary>
        public static readonly int[] StickerThresholds = { 3, 10, 20, 35, 50, 70, 95, 125, 160, 200 };

        // ---------------- AI nhận dạng bức vẽ (CNN) ----------------
        /// <summary>Số lần suy luận tối đa mỗi giây khi đang vẽ.</summary>
        public static float AiMaxRatePerSecond = 5f;
        /// <summary>Xác suất tối thiểu để coi là AI "đoán ra" (đề đứng top-1).</summary>
        public static float AiRecognizeProb = 0.5f;
        /// <summary>Thời gian một lượt "AI đoán hình" / Thách đấu (giây).</summary>
        public static float AiRoundSeconds = 20f;

        // ---------------- Thách đấu online (Nakama) ----------------
        /// <summary>Phải trùng NAKAMA_SERVER_KEY của server (server/.env).</summary>
        public static string NakamaServerKey = "defaultkey";
        public static int NetworkTimeoutSeconds = 10;
        /// <summary>Chờ tìm người chơi bao lâu trước khi ghép với BOT.</summary>
        public static float MatchmakingWaitSeconds = 10f;
        /// <summary>Gửi nét vẽ theo lô mỗi chừng này giây.</summary>
        public static float StrokeBatchInterval = 0.1f;
        /// <summary>Đo ping mỗi chừng này giây khi đang trong trận (ghi log đánh giá).</summary>
        public static float PingInterval = 2f;

        // ---------------- Giao diện responsive / mobile ----------------
        /// <summary>DPI dùng khi Screen.dpi không xác định.</summary>
        public static float FallbackDpi = 160f;
        /// <summary>Cạnh nút tối thiểu (mm) cho ngón tay trẻ em.</summary>
        public static float MinButtonMm = 9f;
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
