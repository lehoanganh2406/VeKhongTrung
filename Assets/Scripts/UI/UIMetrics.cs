using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Số đo giao diện phụ thuộc thiết bị:
    /// - CanvasScale: hệ số CanvasScaler (ScaleWithScreenSize, match 0 hoặc 1 theo tỉ lệ màn hình — AdaptiveCanvasScaler):
    ///   scale = 2^( lerp(log2(W/1920), log2(H/1080), match) ).
    /// - MinTouch: cạnh nút tối thiểu ~7 mm, không quá 10.5% chiều cao canvas (theo Screen.dpi, dự phòng 160 dpi) quy về đơn vị canvas,
    ///   để ngón tay trẻ em bấm dễ trên điện thoại.
    /// </summary>
    public static class UIMetrics
    {
        public static float Dpi => ScreenInfo.Dpi > 1f ? ScreenInfo.Dpi : GameConfig.FallbackDpi;

        /// <summary>Hệ số canvas (pixel / đơn vị) — cùng công thức AdaptiveCanvasScaler (match 0 hoặc 1 theo tỉ lệ).</summary>
        public static float CanvasScale => AdaptiveCanvasScaler.ScaleFor(ScreenInfo.Size);

        /// <summary>Đổi mm sang đơn vị canvas.</summary>
        public static float MmToUnits(float mm) => mm / 25.4f * Dpi / Mathf.Max(0.01f, CanvasScale);

        /// <summary>
        /// Cạnh nút tối thiểu (đơn vị canvas). Điện thoại màn chỉ cao ~65 mm nên chặn trên theo chiều cao canvas
        /// (MaxButtonFracOfHeight), nếu không nút phình to làm hộp bút/bảng tràn màn hình.
        /// </summary>
        public static float MinTouch
        {
            get
            {
                float cap = Mathf.Max(GameConfig.MinButtonUnits, CanvasSize.y * GameConfig.MaxButtonFracOfHeight);
                return Mathf.Clamp(MmToUnits(GameConfig.MinButtonMm), GameConfig.MinButtonUnits, cap);
            }
        }

        /// <summary>Kích thước canvas hiện tại (đơn vị canvas).</summary>
        public static Vector2 CanvasSize => ScreenInfo.Size / Mathf.Max(0.01f, CanvasScale);

        public static Vector2 AtLeast(Vector2 size) => new Vector2(Mathf.Max(size.x, MinTouch), Mathf.Max(size.y, MinTouch));
    }
}
