using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Số đo giao diện phụ thuộc thiết bị:
    /// - CanvasScale: hệ số CanvasScaler (ScaleWithScreenSize, match 0.5) tính lại theo công thức của Unity:
    ///   scale = 2^( lerp(log2(W/1920), log2(H/1080), 0.5) ).
    /// - MinTouch: cạnh nút tối thiểu ~9 mm (theo Screen.dpi, dự phòng 160 dpi) quy về đơn vị canvas,
    ///   để ngón tay trẻ em bấm dễ trên điện thoại.
    /// </summary>
    public static class UIMetrics
    {
        public static float Dpi => Screen.dpi > 1f ? Screen.dpi : GameConfig.FallbackDpi;

        public static float CanvasScale
        {
            get
            {
                Vector2 r = GameConfig.ReferenceResolution;
                float lw = Mathf.Log(Mathf.Max(1, Screen.width) / r.x, 2f);
                float lh = Mathf.Log(Mathf.Max(1, Screen.height) / r.y, 2f);
                return Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
            }
        }

        /// <summary>Đổi mm sang đơn vị canvas.</summary>
        public static float MmToUnits(float mm) => mm / 25.4f * Dpi / Mathf.Max(0.01f, CanvasScale);

        /// <summary>Cạnh nút tối thiểu (đơn vị canvas).</summary>
        public static float MinTouch => Mathf.Max(GameConfig.MinButtonUnits, MmToUnits(GameConfig.MinButtonMm));

        /// <summary>Kích thước canvas hiện tại (đơn vị canvas).</summary>
        public static Vector2 CanvasSize => new Vector2(Screen.width, Screen.height) / Mathf.Max(0.01f, CanvasScale);

        public static Vector2 AtLeast(Vector2 size) => new Vector2(Mathf.Max(size.x, MinTouch), Mathf.Max(size.y, MinTouch));
    }
}
