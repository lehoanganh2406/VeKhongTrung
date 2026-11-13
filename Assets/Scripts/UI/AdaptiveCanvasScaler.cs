using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Chọn Match của CanvasScaler (Scale With Screen Size, tham chiếu 1920x1080) theo tỉ lệ màn hình LÚC CHẠY:
    /// - Màn dài hơn 16:9 (điện thoại 19.5:9, 20:9): match = 1 (theo CHIỀU CAO) → canvas luôn cao 1080, rộng ≥ 1920.
    /// - Màn vuông hơn 16:9 (tablet 4:3, 16:10): match = 0 (theo CHIỀU RỘNG) → canvas luôn rộng 1920, cao ≥ 1080.
    /// Nhờ vậy vùng canvas không bao giờ nhỏ hơn 1920x1080 đơn vị → bố cục thiết kế cho 1920x1080 luôn vừa,
    /// phần dư được các anchor stretch / LayoutGroup lấp đầy.
    /// Khi giả lập thiết bị (ScreenInfo.Simulating) tự tính scaleFactor bằng đúng công thức đó.
    /// [ExecuteAlways]: đổi độ phân giải ở Game view / Device Simulator là thấy ngay.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasScaler))]
    public class AdaptiveCanvasScaler : MonoBehaviour
    {
        [Tooltip("Tỉ lệ ranh giới (rộng/cao) để đổi giữa match theo chiều rộng và chiều cao")]
        public float pivotAspect = 16f / 9f;
        CanvasScaler _scaler;

        /// <summary>Match cho một tỉ lệ màn hình.</summary>
        public static float MatchFor(float aspect, float pivotAspect = 16f / 9f) => aspect >= pivotAspect ? 1f : 0f;

        /// <summary>Hệ số scale canvas (pixel / đơn vị) cho kích thước màn hình (công thức của CanvasScaler).</summary>
        public static float ScaleFor(Vector2 screen)
        {
            Vector2 r = GameConfig.ReferenceResolution;
            float match = MatchFor(screen.x / Mathf.Max(1f, screen.y));
            float lw = Mathf.Log(Mathf.Max(1f, screen.x) / r.x, 2f);
            float lh = Mathf.Log(Mathf.Max(1f, screen.y) / r.y, 2f);
            return Mathf.Pow(2f, Mathf.Lerp(lw, lh, match));
        }

        void OnEnable()
        {
            _scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        void Update() => Apply();

        public void Apply()
        {
            if (_scaler == null) _scaler = GetComponent<CanvasScaler>();
            if (ScreenInfo.Simulating)
            {
                if (_scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize) _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                float s = ScaleFor(ScreenInfo.Size);
                if (!Mathf.Approximately(_scaler.scaleFactor, s)) _scaler.scaleFactor = s;
                return;
            }
            if (_scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            if (_scaler.referenceResolution != GameConfig.ReferenceResolution) _scaler.referenceResolution = GameConfig.ReferenceResolution;
            if (_scaler.screenMatchMode != CanvasScaler.ScreenMatchMode.MatchWidthOrHeight) _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            float m = MatchFor(ScreenInfo.Aspect, pivotAspect);
            if (!Mathf.Approximately(_scaler.matchWidthOrHeight, m)) _scaler.matchWidthOrHeight = m;
        }
    }
}
