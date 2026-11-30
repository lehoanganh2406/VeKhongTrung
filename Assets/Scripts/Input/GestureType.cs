namespace VeCuChiTay.Inputs
{
    /// <summary>Các cử chỉ tay mà tracker Python gửi sang.</summary>
    public enum GestureType
    {
        None,
        Draw,   // chỉ ngón trỏ duỗi
        Hover,  // ngón trỏ + ngón giữa
        Palm,   // xòe 5 ngón
        Fist,   // nắm tay
    }

    /// <summary>Nguồn input hiện tại.</summary>
    public enum InputSource
    {
        Mouse,
        Hand,
    }

    public static class GestureTypeExt
    {
        public static GestureType Parse(string s)
        {
            switch (s)
            {
                case "draw": return GestureType.Draw;
                case "hover": return GestureType.Hover;
                case "palm": return GestureType.Palm;
                case "fist": return GestureType.Fist;
                default: return GestureType.None;
            }
        }

        public static string ToVietnamese(this GestureType g)
        {
            switch (g)
            {
                case GestureType.Draw: return "Vẽ (chụm cái + trỏ)";
                case GestureType.Hover: return "Di chuyển (trỏ + giữa)";
                case GestureType.Palm: return "Xòe tay";
                case GestureType.Fist: return "Nắm tay";
                default: return "Không có";
            }
        }
    }
}
