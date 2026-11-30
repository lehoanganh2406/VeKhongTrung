using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Shapes
{
    public enum ShapeType
    {
        Unknown,
        Line,
        Circle,
        Ellipse,
        Triangle,
        Quadrilateral,
        Rectangle,
        Square,
    }

    /// <summary>Kết quả nhận dạng: loại hình, độ tin cậy (0..1) và các điểm của hình chuẩn.</summary>
    public class ShapeResult
    {
        public ShapeType Type;
        public float Confidence;
        public List<Vector2> CleanPoints = new List<Vector2>();
        /// <summary>
        /// Đa giác tìm được bằng bộ dò GÓC theo độ cong (góc rõ, cạnh thẳng) — tin cậy cao: $P không được thay bằng
        /// hình tròn trịa (giọt nước, đám mây, chữ o...).
        /// </summary>
        public bool CornerPolygon;
        /// <summary>Các số đo trung gian (để debug/báo cáo).</summary>
        public string Debug = "";

        public bool IsRecognized => Type != ShapeType.Unknown;
        public string DisplayName => Type.ToVietnamese();

        public override string ToString() => $"{Type} ({Confidence:0.00}) {Debug}";
    }

    public static class ShapeTypeExt
    {
        public static string ToVietnamese(this ShapeType t)
        {
            switch (t)
            {
                case ShapeType.Line: return "Đường thẳng";
                case ShapeType.Circle: return "Hình tròn";
                case ShapeType.Ellipse: return "Hình ellipse";
                case ShapeType.Triangle: return "Tam giác";
                case ShapeType.Quadrilateral: return "Tứ giác";
                case ShapeType.Rectangle: return "Hình chữ nhật";
                case ShapeType.Square: return "Hình vuông";
                default: return "Không nhận ra";
            }
        }
    }
}
