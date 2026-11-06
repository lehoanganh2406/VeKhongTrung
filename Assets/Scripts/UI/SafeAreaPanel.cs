using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Panel co theo Screen.safeArea (tránh tai thỏ/notch, thanh điều hướng, góc bo của điện thoại).
    /// Đặt anchorMin/anchorMax = safeArea / kích thước màn hình; tự cập nhật khi xoay hoặc đổi kích thước.
    /// [ExecuteAlways]: trong Editor, đổi tỉ lệ khung hình ở tab Game hoặc chọn máy trong Device Simulator
    /// là thấy bố cục co lại theo vùng an toàn ngay (không cần Play).
    /// Mọi giao diện nên đặt bên trong panel này.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaPanel : MonoBehaviour
    {
        [Tooltip("Tắt để tự đặt anchor bằng tay")]
        [SerializeField] bool applySafeArea = true;

        Rect _lastSafe;
        Vector2Int _lastScreen;
        RectTransform _rt;

        public static RectTransform Create(Transform canvas)
        {
            var rt = UIFactory.CreateRect(canvas, "SafeArea");
            UIFactory.GetOrAdd<SafeAreaPanel>(rt.gameObject).Apply();
            return rt;
        }

        void OnEnable()
        {
            _rt = (RectTransform)transform;
            _lastScreen = Vector2Int.zero;
            Apply();
        }

        void Update()
        {
            if (Screen.safeArea != _lastSafe || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) Apply();
        }

        public void Apply()
        {
            if (!applySafeArea) return;
            if (_rt == null) _rt = (RectTransform)transform;
            _lastSafe = Screen.safeArea;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0 || _lastSafe.width <= 0 || _lastSafe.height <= 0) return;
            Vector2 min = _lastSafe.position, max = _lastSafe.position + _lastSafe.size;
            min.x /= Screen.width; max.x /= Screen.width;
            min.y /= Screen.height; max.y /= Screen.height;
            // Tránh làm "bẩn" scene trong Editor khi giá trị không đổi
            if (_rt.anchorMin != min) _rt.anchorMin = min;
            if (_rt.anchorMax != max) _rt.anchorMax = max;
            if (_rt.offsetMin != Vector2.zero) _rt.offsetMin = Vector2.zero;
            if (_rt.offsetMax != Vector2.zero) _rt.offsetMax = Vector2.zero;
        }
    }
}
