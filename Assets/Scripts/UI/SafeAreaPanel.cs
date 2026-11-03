using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Panel co theo Screen.safeArea (tránh tai thỏ/notch, thanh điều hướng, góc bo của điện thoại).
    /// Đặt anchorMin/anchorMax = safeArea / kích thước màn hình; tự cập nhật khi xoay hoặc đổi kích thước.
    /// Mọi giao diện nên đặt bên trong panel này.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaPanel : MonoBehaviour
    {
        Rect _lastSafe;
        Vector2Int _lastScreen;
        RectTransform _rt;

        public static RectTransform Create(Transform canvas)
        {
            var rt = UIFactory.CreateRect(canvas, "SafeArea");
            rt.gameObject.AddComponent<SafeAreaPanel>().Apply();
            return rt;
        }

        void Awake() => _rt = (RectTransform)transform;

        void Update()
        {
            if (Screen.safeArea != _lastSafe || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) Apply();
        }

        public void Apply()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            _lastSafe = Screen.safeArea;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 min = _lastSafe.position, max = _lastSafe.position + _lastSafe.size;
            min.x /= Screen.width; max.x /= Screen.width;
            min.y /= Screen.height; max.y /= Screen.height;
            _rt.anchorMin = min;
            _rt.anchorMax = max;
            _rt.offsetMin = _rt.offsetMax = Vector2.zero;
        }
    }
}
