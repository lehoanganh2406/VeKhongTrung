using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Kích thước màn hình, vùng an toàn (safe area) và DPI dùng cho MỌI tính toán bố cục (SafeAreaPanel, UIMetrics,
    /// AdaptiveCanvasScaler, PlayArea). Bình thường = Screen.*; khi chụp ảnh kiểm chứng có thể GIẢ LẬP một thiết bị
    /// (ví dụ 2532x1170 có tai thỏ) mà không cần đổi cửa sổ thật.
    /// </summary>
    public static class ScreenInfo
    {
        static bool _sim;
        static int _w, _h;
        static Rect _safe;
        static float _dpi;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _sim = false;

        public static bool Simulating => _sim;
        public static int Width => _sim ? _w : Screen.width;
        public static int Height => _sim ? _h : Screen.height;
        public static Rect SafeArea => _sim ? _safe : Screen.safeArea;
        public static float Dpi => _sim ? _dpi : Screen.dpi;
        public static Vector2 Size => new Vector2(Width, Height);
        public static float Aspect => Height > 0 ? Width / (float)Height : 16f / 9f;

        /// <summary>Giả lập thiết bị: kích thước (px), safe area (px, gốc dưới-trái), dpi.</summary>
        public static void Simulate(int width, int height, Rect safeArea, float dpi)
        {
            _sim = true;
            _w = width;
            _h = height;
            _safe = safeArea;
            _dpi = dpi;
        }

        public static void StopSimulation() => _sim = false;
    }
}
