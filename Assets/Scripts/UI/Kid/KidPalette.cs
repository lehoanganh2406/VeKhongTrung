using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Bảng màu "Thế giới bút màu trên bầu trời" (giá trị mặc định của UITheme; đổi trong Assets/Settings/UITheme.asset).
    /// Độ tương phản (WCAG 2.1): chữ #2B2D42 trên trắng 14:1, trên nền trời #BDE7FF 11:1; chữ trắng trên nút màu luôn
    /// có viền #2B2D42 dày (viền ↔ nền: cam 5.8:1, xanh dương 5.3:1, xanh lá 6.2:1, hồng 5.2:1, tím 4.0:1 — chữ nút là
    /// chữ lớn đậm, ngưỡng AA 3:1); nút sáng (vàng, trắng) tự dùng chữ tối.
    /// </summary>
    public static class KidPalette
    {
        /// <summary>"#RRGGBB" / "#RRGGBBAA" → Color (C# thuần, không gọi API native).</summary>
        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            float B(int i) => System.Convert.ToInt32(hex.Substring(i, 2), 16) / 255f;
            return new Color(B(0), B(2), B(4), hex.Length >= 8 ? B(6) : 1f);
        }

        public static readonly Color SkyTop = Hex("#BDE7FF");
        public static readonly Color SkyBottom = Hex("#EAF7FF");
        public static readonly Color Cloud = Color.white;

        public static readonly Color Orange = Hex("#FF8A3D");   // nút chính
        public static readonly Color Blue = Hex("#3DA9FC");
        public static readonly Color Green = Hex("#4CD07D");
        public static readonly Color Yellow = Hex("#FFD23F");
        public static readonly Color Pink = Hex("#FF6FA5");
        public static readonly Color Purple = Hex("#9B6BFF");

        public static readonly Color Ink = Hex("#2B2D42");      // chữ chính
        public static readonly Color InkSoft = Hex("#4A4E69");  // chữ phụ (trên trắng 8.6:1)
        public static readonly Color Paper = Color.white;

        public static readonly Color Correct = Hex("#4CD07D");
        public static readonly Color TryAgain = Hex("#FF6B6B");
        public static readonly Color Locked = Hex("#B8C0CC");
        public static readonly Color Gold = Hex("#FFC93C");

        /// <summary>Màu tươi (theme.bright): cam, xanh dương, xanh lá, vàng, hồng, tím, đỏ dịu.</summary>
        public static readonly Color[] Bright = { Orange, Blue, Green, Yellow, Pink, Purple, TryAgain };

        /// <summary>Màu đậm hơn cùng tông (viền, đáy nút kẹo).</summary>
        public static Color Darker(Color c, float k = 0.72f) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        public static Color Lighter(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);

        /// <summary>Độ chói tương đối WCAG.</summary>
        public static float Luminance(Color c)
        {
            float L(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * L(c.r) + 0.7152f * L(c.g) + 0.0722f * L(c.b);
        }

        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>Nền sáng (vàng, trắng, pastel) → chữ tối; nền màu đậm vừa → chữ trắng có viền.</summary>
        public static bool NeedsDarkText(Color background) => Luminance(background) > 0.55f;
    }
}
