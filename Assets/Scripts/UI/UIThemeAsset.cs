using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>Một sprite có tên (biểu tượng "home", "trash"... hoặc hình sinh từ nét "theme_animals").</summary>
    [Serializable]
    public struct NamedSprite
    {
        public string name;
        public Sprite sprite;
    }

    /// <summary>
    /// Chủ đề giao diện (Assets/Settings/UITheme.asset): màu, font, cỡ chữ, sprite (nền nút, biểu tượng).
    /// Đổi trong Inspector → mọi Text/Image có ThemedGraphic và mọi DwellButton cập nhật ngay (cả khi chưa Play).
    /// Thay hình: kéo file PNG của bạn vào ô sprite tương ứng (hoặc ghi đè file trong Assets/Art/UI).
    ///
    /// Theme đang dùng = UIThemeAsset.Active (do UIThemeBinder trên Canvas của scene đặt). Không có theme
    /// (ví dụ scene cũ) → dùng giá trị mặc định trong UIThemeDefaults + sprite vẽ bằng code.
    /// </summary>
    [CreateAssetMenu(menuName = "AirDraw/UI Theme", fileName = "UITheme")]
    public class UIThemeAsset : ScriptableObject
    {
        [Header("Màu giao diện")]
        public Color panel = UIThemeDefaults.Panel;
        public Color overlay = UIThemeDefaults.Overlay;
        public Color buttonNormal = UIThemeDefaults.ButtonNormal;
        public Color buttonHover = UIThemeDefaults.ButtonHover;
        public Color buttonSelected = UIThemeDefaults.ButtonSelected;
        public Color buttonDisabled = UIThemeDefaults.ButtonDisabled;
        public Color text = UIThemeDefaults.Text;
        public Color textDim = UIThemeDefaults.TextDim;
        public Color accent = UIThemeDefaults.Accent;
        public Color dwellRing = UIThemeDefaults.DwellRing;
        [Tooltip("Nút chính (Chơi tiếp, Bé tập vẽ...)")]
        public Color primary = UIThemeDefaults.Primary;
        [Tooltip("Chữ trên nút màu (có viền tối); nút màu sáng tự dùng màu chữ chính")]
        public Color buttonText = UIThemeDefaults.ButtonText;
        [Tooltip("Màu tươi: thẻ menu, thẻ chủ đề, nút nhấn mạnh, pháo giấy (7 màu)")]
        public Color[] bright = (Color[])UIThemeDefaults.Bright.Clone();

        [Header("Chữ")]
        [Tooltip("Font nội dung (Nunito, Assets/Fonts). Để trống = font có sẵn của Unity (LegacyRuntime.ttf)")]
        public Font font;
        [Tooltip("Font tiêu đề + chữ trên nút (Baloo 2, Assets/Fonts). Để trống = dùng font nội dung")]
        public Font titleFont;
        [Tooltip("Nhân mọi cỡ chữ không thuộc 4 cỡ chuẩn bên dưới")]
        [Range(0.5f, 2f)] public float fontScale = 1f;
        public int fontSmall = 26, fontNormal = 34, fontLarge = 52, fontHuge = 160;

        [Header("Sprite (Assets/Art/UI)")]
        public Sprite white;
        [Tooltip("Nền nút / panel bo góc (9-slice: đặt Border trong Sprite Editor)")]
        public Sprite roundedRect;
        public Sprite circle, ring, star, triangle;
        [Tooltip("Biểu tượng theo tên (home, trash, camera...) và hình sinh từ nét (theme_..., sticker_..., glyph_...)")]
        public List<NamedSprite> icons = new List<NamedSprite>();

        Dictionary<string, Sprite> _lookup;

        static UIThemeAsset _active;

        /// <summary>Phát ra khi theme đang dùng thay đổi (đổi asset hoặc sửa giá trị trong Inspector).</summary>
        public static event Action Changed;

        public static UIThemeAsset Active
        {
            get => _active;
            set
            {
                if (ReferenceEquals(_active, value)) return;
                _active = value;
                RaiseChanged();
            }
        }

        /// <summary>Truy cập an toàn (không gọi API native, dùng được cả trong constructor).</summary>
        internal static UIThemeAsset ActiveOrNull => ReferenceEquals(_active, null) ? null : _active;

        public Sprite FindSprite(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            switch (name)
            {
                case "White": return white;
                case "RoundedRect": return roundedRect;
                case "Circle": return circle;
                case "Ring": return ring;
                case "Star": return star;
                case "Triangle": return triangle;
            }
            if (_lookup == null)
            {
                _lookup = new Dictionary<string, Sprite>();
                foreach (var e in icons)
                    if (!string.IsNullOrEmpty(e.name) && e.sprite != null) _lookup[e.name] = e.sprite;
            }
            return _lookup.TryGetValue(name, out var s) ? s : null;
        }

        /// <summary>Thêm/ghi đè biểu tượng theo tên (dùng bởi trình sinh scene).</summary>
        public void SetIcon(string name, Sprite sprite)
        {
            int i = icons.FindIndex(e => e.name == name);
            if (i >= 0) icons[i] = new NamedSprite { name = name, sprite = sprite };
            else icons.Add(new NamedSprite { name = name, sprite = sprite });
            _lookup = null;
        }

        public Color Get(ThemeColor role)
        {
            switch (role)
            {
                case ThemeColor.Panel: return panel;
                case ThemeColor.Overlay: return overlay;
                case ThemeColor.ButtonNormal: return buttonNormal;
                case ThemeColor.ButtonHover: return buttonHover;
                case ThemeColor.ButtonSelected: return buttonSelected;
                case ThemeColor.ButtonDisabled: return buttonDisabled;
                case ThemeColor.Text: return text;
                case ThemeColor.TextDim: return textDim;
                case ThemeColor.Accent: return accent;
                case ThemeColor.DwellRing: return dwellRing;
                case ThemeColor.Primary: return primary;
                case ThemeColor.ButtonText: return buttonText;
            }
            int b = role - ThemeColor.Bright0;
            if (b >= 0 && bright != null && b < bright.Length) return bright[b];
            return Color.white;
        }

        void OnValidate()
        {
            _lookup = null;
            if (ReferenceEquals(this, _active)) RaiseChanged();
        }

        static void RaiseChanged()
        {
#if UNITY_EDITOR
            // Không sửa object khác ngay trong OnValidate (Unity cảnh báo) → để sang khung hình editor kế tiếp
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall -= InvokeChanged;
                UnityEditor.EditorApplication.delayCall += InvokeChanged;
                return;
            }
#endif
            InvokeChanged();
        }

        static void InvokeChanged() => Changed?.Invoke();
    }

    /// <summary>Vai trò màu trong theme (ThemedGraphic lưu vai trò thay vì màu cố định).</summary>
    public enum ThemeColor
    {
        None = 0,
        Panel, Overlay, ButtonNormal, ButtonHover, ButtonSelected, ButtonDisabled,
        Text, TextDim, Accent, DwellRing, Primary, ButtonText,
        Bright0 = 100, Bright1, Bright2, Bright3, Bright4, Bright5, Bright6,
    }

    /// <summary>Vai trò cỡ chữ: 4 cỡ chuẩn lấy từ theme; Custom = cỡ gốc × fontScale.</summary>
    public enum ThemeFontSize { Keep = 0, Small, Normal, Large, Huge, Custom }

    /// <summary>
    /// Giá trị mặc định (khi không có UITheme.asset) = bảng màu trẻ em "Thế giới bút màu trên bầu trời" (KidPalette):
    /// bảng/thẻ trắng, chữ #2B2D42, nút xanh dương, nút chính cam, chọn = xanh lá, khóa #B8C0CC.
    /// </summary>
    public static class UIThemeDefaults
    {
        public static readonly Color Panel = Color.white;
        public static readonly Color Overlay = new Color(0.17f, 0.2f, 0.32f, 0.55f);
        public static readonly Color ButtonNormal = KidPalette.Blue;
        public static readonly Color ButtonHover = KidPalette.Lighter(KidPalette.Blue, 0.2f);
        public static readonly Color ButtonSelected = KidPalette.Green;
        public static readonly Color ButtonDisabled = KidPalette.Locked;
        public static readonly Color Text = KidPalette.Ink;
        public static readonly Color TextDim = KidPalette.InkSoft;
        public static readonly Color Accent = KidPalette.Orange;
        public static readonly Color DwellRing = KidPalette.Orange;
        public static readonly Color Primary = KidPalette.Orange;
        public static readonly Color ButtonText = Color.white;
        public static readonly Color[] Bright = (Color[])KidPalette.Bright.Clone();
    }
}
