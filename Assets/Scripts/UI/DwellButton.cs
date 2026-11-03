using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nút bấm dùng được cho cả bàn tay (camera), chuột và CHẠM:
    /// - Bàn tay: giữ con trỏ trên nút GameConfig.DwellTime giây thì kích hoạt (vòng tiến trình quanh con trỏ).
    /// - Chuột/chạm: nhấn xuống trên nút rồi THẢ ra cũng trên nút → kích hoạt (giống nút điện thoại;
    ///   nếu kéo đi để cuộn danh sách thì không kích hoạt).
    /// - Hiệu ứng nảy (scale) khi nhấn/kích hoạt.
    ///
    /// Chống kích hoạt lặp: sau khi kích hoạt (hoặc khi nút vừa xuất hiện dưới con trỏ),
    /// con trỏ phải rời khỏi nút rồi quay lại mới được dwell tiếp.
    /// </summary>
    public class DwellButton : MonoBehaviour
    {
        static readonly List<DwellButton> All = new List<DwellButton>();
        static int _lastClickFrame = -1;
        /// <summary>Khi đang kéo để cuộn: bỏ qua cú thả hiện tại.</summary>
        public static bool SuppressRelease;

        /// <summary>Phát ra khi bất kỳ nút nào được kích hoạt (dùng cho âm thanh).</summary>
        public static event Action<DwellButton> AnyClicked;

        /// <summary>Xóa trạng thái static mỗi lần vào Play (cần khi tắt Domain Reload).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            AnyClicked = null;
            _lastClickFrame = -1;
            SuppressRelease = false;
        }

        public bool Interactable = true;
        public bool Selected;
        public Color NormalColor = UITheme.ButtonNormal;
        public Color HoverColor = UITheme.ButtonHover;
        public Color SelectedColor = UITheme.ButtonSelected;
        /// <summary>Nếu đặt: nút chỉ nhận con trỏ khi con trỏ nằm trong vùng này (danh sách cuộn).</summary>
        public RectTransform ClipRect;
        /// <summary>Có đổi màu nền theo trạng thái không (tắt cho nút dạng ô màu).</summary>
        public bool TintBackground = true;

        public RectTransform Rect { get; private set; }
        public Text Label { get; private set; }
        public Image Background { get; private set; }
        public Image Icon { get; set; }

        Action _onClick;
        float _timer;
        bool _requireExit;
        bool _pressed;
        float _bounce;   // 0..1, giảm dần → hiệu ứng nảy

        public void Setup(Image bg, Text label, Action onClick)
        {
            Background = bg;
            Label = label;
            Rect = (RectTransform)transform;
            _onClick = onClick;
        }

        public void SetOnClick(Action onClick) => _onClick = onClick;

        public void SetLabel(string text)
        {
            if (Label != null) Label.text = text;
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            _timer = 0f;
            _requireExit = true;
            _pressed = false;
            transform.localScale = Vector3.one;
        }

        void OnDisable()
        {
            All.Remove(this);
            _timer = 0f;
            _pressed = false;
        }

        bool Hit(Vector2 screenPos)
        {
            if (Rect == null) return false;
            if (ClipRect != null && !UIHitTest.Contains(ClipRect, screenPos)) return false;
            return UIHitTest.Contains(Rect, screenPos);
        }

        public static bool AnyContains(Vector2 screenPos)
        {
            foreach (var b in All)
                if (b != null && b.isActiveAndEnabled && b.Hit(screenPos)) return true;
            return false;
        }

        void Update()
        {
            UpdateBounce();
            var input = HandInput.Instance;
            if (input == null || Rect == null) return;

            bool over = input.PointerVisible && Hit(input.ScreenPosition);
            Vector2 pointer = InputCompat.PointerPosition;
            bool pointerOver = Hit(pointer);

            if (!Interactable)
            {
                _timer = 0f;
                _pressed = false;
                ApplyColor(false);
                return;
            }

            // 1) Chuột/chạm: nhấn xuống trên nút, thả ra trên nút → kích hoạt
            if (InputCompat.PointerDown && pointerOver)
            {
                _pressed = true;
                _bounce = 0.5f;
            }
            if (_pressed && InputCompat.PointerUp)
            {
                _pressed = false;
                if (pointerOver && !SuppressRelease) Click();
            }
            if (_pressed && !InputCompat.PointerHeld && !InputCompat.PointerUp) _pressed = false;

            // 2) Dwell: giữ con trỏ bàn tay trên nút (chỉ với nguồn camera)
            bool dwellAllowed = input.SupportsDwell || GameConfig.DwellWithMouse;
            if (!over)
            {
                _requireExit = false;
                _timer = 0f;
            }
            else if (dwellAllowed && !_requireExit)
            {
                _timer += Time.unscaledDeltaTime;
                CursorView.ReportProgress(_timer / GameConfig.DwellTime, UITheme.DwellRing);
                if (_timer >= GameConfig.DwellTime) Click();
            }
            ApplyColor(over || pointerOver);
        }

        public void Click()
        {
            // Mỗi frame chỉ một nút được kích hoạt (tránh nút mới hiện ra nhận luôn cú bấm cũ)
            if (Time.frameCount == _lastClickFrame) return;
            _lastClickFrame = Time.frameCount;
            _timer = 0f;
            _requireExit = true;
            _bounce = 1f;
            AnyClicked?.Invoke(this);
            _onClick?.Invoke();
        }

        /// <summary>Nảy: scale = 1 + 0.12·sin(π·b)·b, b giảm dần về 0 trong ~0.25s.</summary>
        void UpdateBounce()
        {
            if (_bounce <= 0f && !_pressed) return;
            _bounce = Mathf.Max(0f, _bounce - Time.unscaledDeltaTime * 4f);
            float s = _pressed ? 0.92f : 1f + 0.12f * Mathf.Sin(Mathf.PI * _bounce) * _bounce;
            transform.localScale = new Vector3(s, s, 1f);
        }

        void ApplyColor(bool hover)
        {
            if (Background == null || !TintBackground && Interactable) return;
            Color c = !Interactable ? UITheme.ButtonDisabled
                : Selected ? SelectedColor
                : hover ? HoverColor
                : NormalColor;
            // Khi đang dwell: sáng dần theo tiến trình
            if (Interactable && _timer > 0f)
                c = Color.Lerp(c, Color.white, 0.25f * Mathf.Clamp01(_timer / GameConfig.DwellTime));
            Background.color = c;
        }
    }
}
