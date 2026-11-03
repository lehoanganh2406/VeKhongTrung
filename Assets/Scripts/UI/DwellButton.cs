using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nút bấm cho điều khiển bằng tay: giữ con trỏ trên nút GameConfig.DwellTime giây thì kích hoạt
    /// (vòng tiến trình hiện quanh con trỏ). Bấm chuột trái cũng kích hoạt ngay.
    ///
    /// Chống kích hoạt lặp: sau khi kích hoạt (hoặc khi nút vừa xuất hiện dưới con trỏ),
    /// con trỏ phải rời khỏi nút rồi quay lại mới được dwell tiếp.
    /// </summary>
    public class DwellButton : MonoBehaviour
    {
        static readonly List<DwellButton> All = new List<DwellButton>();
        static int _lastClickFrame = -1;

        /// <summary>Phát ra khi bất kỳ nút nào được kích hoạt (dùng cho âm thanh).</summary>
        public static event Action<DwellButton> AnyClicked;

        /// <summary>Xóa trạng thái static mỗi lần vào Play (cần khi tắt Domain Reload).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            AnyClicked = null;
            _lastClickFrame = -1;
        }

        public bool Interactable = true;
        public bool Selected;
        public Color NormalColor = UITheme.ButtonNormal;
        public Color HoverColor = UITheme.ButtonHover;
        public Color SelectedColor = UITheme.ButtonSelected;

        public RectTransform Rect { get; private set; }
        public Text Label { get; private set; }
        public Image Background { get; private set; }

        Action _onClick;
        float _timer;
        bool _requireExit;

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
        }

        void OnDisable()
        {
            All.Remove(this);
            _timer = 0f;
        }

        public static bool AnyContains(Vector2 screenPos)
        {
            foreach (var b in All)
                if (b != null && b.Rect != null && b.isActiveAndEnabled && UIHitTest.Contains(b.Rect, screenPos)) return true;
            return false;
        }

        void Update()
        {
            var input = HandInput.Instance;
            if (input == null || Rect == null) return;

            bool over = input.PointerVisible && UIHitTest.Contains(Rect, input.ScreenPosition);
            bool mouseOver = UIHitTest.Contains(Rect, InputCompat.MousePosition);

            if (!Interactable)
            {
                _timer = 0f;
                ApplyColor(false);
                return;
            }

            // 1) Bấm chuột: kích hoạt ngay
            if (InputCompat.MouseDown && mouseOver)
            {
                Click();
                ApplyColor(true);
                return;
            }

            // 2) Dwell: giữ con trỏ trên nút
            bool dwellAllowed = input.Source == InputSource.Hand || GameConfig.DwellWithMouse;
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
            ApplyColor(over || mouseOver);
        }

        public void Click()
        {
            // Mỗi frame chỉ một nút được kích hoạt (tránh nút mới hiện ra nhận luôn cú bấm cũ)
            if (Time.frameCount == _lastClickFrame) return;
            _lastClickFrame = Time.frameCount;
            _timer = 0f;
            _requireExit = true;
            AnyClicked?.Invoke(this);
            _onClick?.Invoke();
        }

        void ApplyColor(bool hover)
        {
            if (Background == null) return;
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
