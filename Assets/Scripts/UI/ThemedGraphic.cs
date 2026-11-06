using UnityEngine;
using UnityEngine.UI;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Cho một Text/Image đi theo theme: lưu VAI TRÒ màu (Accent, Panel, Bright2...) và vai trò cỡ chữ
    /// thay vì giá trị cố định. Trong Editor áp dụng ngay khi bật và mỗi lần sửa UITheme.asset;
    /// khi đang chơi: GameScene áp dụng một lượt cho mọi object (kể cả đang ẩn) lúc khởi động, UIFactory áp dụng
    /// ngay khi Instantiate prefab khuôn — đều TRƯỚC khi code điền màu dữ liệu; sau đó chỉ áp dụng khi theme đổi
    /// (không ghi đè màu/cỡ chữ mà code đặt lúc chạy).
    /// UIFactory tự gắn component này khi màu truyền vào trùng một màu của theme.
    /// Muốn giữ màu riêng cho một chữ: đặt Color = None.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class ThemedGraphic : MonoBehaviour
    {
        public ThemeColor color = ThemeColor.None;
        [Tooltip("Text: dùng font của theme")]
        public bool themeFont = true;
        public ThemeFontSize fontSize = ThemeFontSize.Keep;
        [Tooltip("Cỡ chữ gốc khi Font Size = Custom (nhân với fontScale của theme)")]
        public int baseSize;

        void OnEnable()
        {
            UIThemeAsset.Changed += Apply;
            if (!Application.isPlaying) Apply();
        }

        void OnDisable() => UIThemeAsset.Changed -= Apply;

        /// <summary>Áp theme cho mọi ThemedGraphic dưới root (kể cả object đang ẩn).</summary>
        public static void ApplyAll(GameObject root)
        {
            if (root == null) return;
            foreach (var tg in root.GetComponentsInChildren<ThemedGraphic>(true)) tg.Apply();
        }

        public void Apply()
        {
            if (this == null) return;
            var g = GetComponent<Graphic>();
            if (g == null) return;
            if (color != ThemeColor.None)
            {
                var c = UITheme.Get(color);
                if (g.color != c) g.color = c;
            }
            if (g is Text t)
            {
                if (themeFont)
                {
                    var f = UIFactory.DefaultFont;
                    if (f != null && t.font != f) t.font = f;
                }
                int size = UITheme.FontSize(fontSize, baseSize);
                if (size > 0 && t.fontSize != size)
                {
                    t.fontSize = size;
                    if (t.resizeTextForBestFit) t.resizeTextMaxSize = size;
                }
            }
        }
    }
}
