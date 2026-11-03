using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Đọc chuột/bàn phím. Ưu tiên Input Manager cũ (UnityEngine.Input).
    /// Nếu Project Settings chỉ bật Input System mới (Input Manager cũ bị tắt)
    /// thì tự dùng Input System để game không bị lỗi.
    /// </summary>
    public static class InputCompat
    {
        public static Vector2 MousePosition
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mousePosition;
#elif ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        public static bool MouseHeld
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButton(0);
#elif ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && m.leftButton.isPressed;
#else
                return false;
#endif
            }
        }

        public static bool MouseDown
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButtonDown(0);
#elif ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && m.leftButton.wasPressedThisFrame;
#else
                return false;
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
