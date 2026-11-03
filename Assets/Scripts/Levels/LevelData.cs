using System;

namespace VeCuChiTay.Levels
{
    // =====================================================================================
    // Định dạng JSON của chủ đề / màn chơi (Assets/Resources/Levels/*.json), đọc bằng JsonUtility.
    // Mỗi file = một ThemeData. Xem Tools/generate_levels.py để sinh/thêm màn.
    // =====================================================================================

    /// <summary>
    /// Một đoạn hình học, nối với các đoạn khác thành MỘT nét.
    /// type: "polyline" (points = x0,y0,x1,y1...), "arc" (cx, cy, rx, ry, start, end — độ; end &lt; start = theo
    /// chiều kim đồng hồ; hình tròn = 90 → 450), "bezier" (points = 3 hoặc 4 điểm điều khiển).
    /// </summary>
    [Serializable]
    public class SegmentData
    {
        public string type;
        public float[] points;
        public float cx, cy, rx, ry, start, end;
    }

    /// <summary>Một nét (vẽ một lần không nhấc tay) + gợi ý cho bé ("Vẽ đầu", "Vẽ thân"...).</summary>
    [Serializable]
    public class StrokeData
    {
        public string hint;
        public SegmentData[] segments;
    }

    /// <summary>
    /// Một màn chơi.
    /// type: "trace" (tô theo nét mẫu) hoặc "free" (tự viết, không có nét mẫu — kiểm tra bằng $P).
    /// source: lấy nét từ StrokeFont / ShapeLibrary, ví dụ "glyph:U:A", "glyph:L:ă", "glyph:D:5", "shape:S:star".
    ///         Nếu rỗng thì dùng mảng strokes (ghép từ polyline / arc / bezier).
    /// target: (màn "free") Id ký tự cần viết, ví dụ "U:A".
    /// difficulty: 1 (dễ) .. 3 (khó).
    /// </summary>
    [Serializable]
    public class LevelData
    {
        public string id;
        public string name;
        public string type = "trace";
        public string source;
        public string target;
        public int difficulty = 1;
        public string hint;
        public StrokeData[] strokes;
    }

    /// <summary>
    /// Một chủ đề: id, tên, màu thẻ (#RRGGBB), biểu tượng (cùng cú pháp với source, hoặc "level:&lt;id&gt;"),
    /// thứ tự hiển thị, danh sách màn.
    /// </summary>
    [Serializable]
    public class ThemeData
    {
        public string id;
        public string name;
        public string color = "#4FA3FF";
        public string icon;
        public int order;
        public string sticker;
        public LevelData[] levels;
    }
}
