using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Đọc con trỏ (chuột hoặc CHẠM) và bàn phím. Ưu tiên Input Manager cũ (UnityEngine.Input);
    /// nếu Project Settings chỉ bật Input System mới thì tự dùng Input System.
    ///
    /// "Pointer" = chạm đầu tiên nếu đang có ngón tay trên màn hình, ngược lại là chuột.
    /// PointerDown/PointerUp chỉ đúng trong frame bắt đầu/kết thúc.
    /// </summary>
    public static class InputCompat
    {
        static int _cacheFrame = -1;
        static Vector2 _pos;
        static bool _held, _down, _up, _isTouch;

        /// <summary>Thiết bị có màn hình cảm ứng (điện thoại/tablet).</summary>
        public static bool IsMobile => Application.isMobilePlatform;

        static void Refresh()
        {
            if (_cacheFrame == Time.frameCount) return;
            _cacheFrame = Time.frameCount;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                _isTouch = true;
                _pos = t.position;
                _down = t.phase == TouchPhase.Began;
                _up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                _held = !_up;
                return;
            }
            _isTouch = false;
            _pos = Input.mousePosition;
            _held = Input.GetMouseButton(0);
            _down = Input.GetMouseButtonDown(0);
            _up = Input.GetMouseButtonUp(0);
            // Trên mobile Input giả lập chuột bằng chạm; khi không chạm thì không coi là "giữ"
            if (IsMobile && Input.touchSupported) _held = _down = _up = false;
#elif ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed || ts != null && ts.primaryTouch.press.wasReleasedThisFrame)
            {
                var pt = ts.primaryTouch;
                _isTouch = true;
                _pos = pt.position.ReadValue();
                _down = pt.press.wasPressedThisFrame;
                _up = pt.press.wasReleasedThisFrame;
                _held = pt.press.isPressed;
                return;
            }
            _isTouch = false;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                _pos = m.position.ReadValue();
                _held = m.leftButton.isPressed;
                _down = m.leftButton.wasPressedThisFrame;
                _up = m.leftButton.wasReleasedThisFrame;
            }
            else
            {
                _held = _down = _up = false;
            }
#else
            _held = _down = _up = false;
#endif
        }

        /// <summary>Vị trí con trỏ (pixel màn hình).</summary>
        public static Vector2 PointerPosition { get { Refresh(); return _pos; } }
        public static bool PointerHeld { get { Refresh(); return _held; } }
        public static bool PointerDown { get { Refresh(); return _down; } }
        public static bool PointerUp { get { Refresh(); return _up; } }
        /// <summary>Con trỏ hiện tại đến từ ngón tay chạm màn hình.</summary>
        public static bool PointerIsTouch { get { Refresh(); return _isTouch; } }

        // Tên cũ (giữ tương thích)
        public static Vector2 MousePosition => PointerPosition;
        public static bool MouseHeld => PointerHeld;
        public static bool MouseDown => PointerDown;

        /// <summary>Số ngón tay đang chạm màn hình.</summary>
        public static int TouchCount
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.touchCount;
#elif ENABLE_INPUT_SYSTEM
                var ts = UnityEngine.InputSystem.Touchscreen.current;
                if (ts == null) return 0;
                int n = 0;
                foreach (var t in ts.touches) if (t.press.isPressed) n++;
                return n;
#else
                return 0;
#endif
            }
        }

        /// <summary>Vị trí ngón tay thứ i (pixel).</summary>
        public static Vector2 TouchPosition(int i)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return i < Input.touchCount ? Input.GetTouch(i).position : Vector2.zero;
#elif ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts == null) return Vector2.zero;
            int n = 0;
            foreach (var t in ts.touches) if (t.press.isPressed) { if (n == i) return t.position.ReadValue(); n++; }
            return Vector2.zero;
#else
            return Vector2.zero;
#endif
        }

        /// <summary>Lăn chuột theo trục dọc (dương = lăn lên).</summary>
        public static float ScrollDelta
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mouseScrollDelta.y;
#elif ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null ? m.scroll.ReadValue().y / 120f : 0f;
#else
                return 0f;
#endif
            }
        }

        /// <summary>Ký tự gõ trong frame này (desktop, Input Manager cũ). '\b' = xóa lùi, '\n' / '\r' = Enter.</summary>
        public static string InputString
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.inputString;
#else
                return "";
#endif
            }
        }

        /// <summary>Phím vừa nhấn trong frame này (hỗ trợ các phím game dùng).</summary>
        public static bool KeyDown(KeyCode key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#elif ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            switch (key)
            {
                case KeyCode.F1: return kb.f1Key.wasPressedThisFrame;
                case KeyCode.F2: return kb.f2Key.wasPressedThisFrame;
                case KeyCode.Escape: return kb.escapeKey.wasPressedThisFrame;
                case KeyCode.Space: return kb.spaceKey.wasPressedThisFrame;
                case KeyCode.Z: return kb.zKey.wasPressedThisFrame;
                default: return false;
            }
#else
            return false;
#endif
        }
    }
}
