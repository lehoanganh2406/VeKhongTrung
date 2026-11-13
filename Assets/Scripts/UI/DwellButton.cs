using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nút bấm dùng được cho cả bàn tay (camera), chuột và CHẠM:
    /// - Bàn tay: giữ con trỏ trên nút GameConfig.DwellTime giây thì kích hoạt (vòng tiến trình quanh con trỏ).
    /// - Chuột/chạm: qua EventSystem (IPointerClickHandler) → chỉ object TRÊN CÙNG nhận cú bấm (nút bị Cài đặt,
    ///   hộp thoại, panel khác che thì không), kéo để cuộn ScrollRect thì không kích hoạt.
    ///   Scene không có EventSystem → dùng kiểm tra hình chữ nhật như cũ.
    /// - Hiệu ứng nảy (scale) khi nhấn/kích hoạt.
    ///
    /// Chống kích hoạt lặp: sau khi kích hoạt (hoặc khi nút vừa xuất hiện dưới con trỏ),
    /// con trỏ phải rời khỏi nút rồi quay lại mới được dwell tiếp.
    /// </summary>
    [ExecuteAlways]
    public class DwellButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler, IPointerClickHandler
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
        /// <summary>Nếu đặt: nút chỉ nhận con trỏ khi con trỏ nằm trong vùng này (danh sách cuộn).</summary>
        public RectTransform ClipRect;
        /// <summary>Có đổi màu nền theo trạng thái không (tắt cho nút dạng ô màu).</summary>
        public bool TintBackground = true;

        // Màu: mặc định lấy từ theme (đổi UITheme.asset là mọi nút đổi theo); đặt màu riêng → dùng màu riêng.
        [SerializeField] bool _customNormal, _customHover, _customSelected;
        [Tooltip("Màu riêng nhưng là một màu của theme (ví dụ Bright3) → đổi theme là đổi theo")]
        [SerializeField] ThemeColor _normalRole;
        [SerializeField] Color _normalColor = Color.white, _hoverColor = Color.white, _selectedColor = Color.white;
        [SerializeField] Image _background;
        [SerializeField] Text _label;
        [SerializeField] Image _icon;

        public Color NormalColor
        {
            get => !_customNormal ? UITheme.ButtonNormal : _normalRole != ThemeColor.None ? UITheme.Get(_normalRole) : _normalColor;
            set { _normalColor = value; _normalRole = UITheme.RoleOf(value); _customNormal = true; RefreshEditorColor(); }
        }

        /// <summary>Màu khi trỏ vào: riêng nếu đã đặt; nút màu riêng → sáng hơn 30%; còn lại theo theme.</summary>
        public Color HoverColor
        {
            get => _customHover ? _hoverColor : _customNormal ? Color.Lerp(NormalColor, Color.white, 0.3f) : UITheme.ButtonHover;
            set { _hoverColor = value; _customHover = true; }
        }

        public Color SelectedColor
        {
            get => _customSelected ? _selectedColor : UITheme.ButtonSelected;
            set { _selectedColor = value; _customSelected = true; }
        }

        /// <summary>Bỏ màu riêng, quay về màu theme.</summary>
        public void UseThemeColors()
        {
            _customNormal = _customHover = _customSelected = false;
            _normalRole = ThemeColor.None;
            RefreshEditorColor();
        }

        public RectTransform Rect => (RectTransform)transform;
        public Text Label => _label;
        public Image Background => _background;
        public Image Icon { get => _icon; set => _icon = value; }

        Action _onClick;
        float _timer;
        bool _requireExit;
        bool _pressed;
        bool _pointerOver;   // chuột đang ở trên nút (EventSystem)
        float _bounce;   // 0..1, giảm dần → hiệu ứng nảy

        public void Setup(Image bg, Text label, Action onClick)
        {
            _background = bg;
            _label = label;
            _onClick = onClick;
            RefreshEditorColor();
        }

        /// <summary>Trong Editor (chưa Play): tô màu nền ngay để xem trước.</summary>
        void RefreshEditorColor()
        {
            if (!Application.isPlaying && _background != null) ApplyColor(false);
        }

        public void SetOnClick(Action onClick) => _onClick = onClick;

        public void SetLabel(string text)
        {
            if (Label != null) Label.text = text;
        }

        string _labelBeforeLoading;
        bool _interactableBeforeLoading;
        public bool Loading { get; private set; }

        /// <summary>
        /// Trạng thái đang xử lý (gọi máy chủ): không bấm được (chống bấm 2 lần), nhãn "Đang xử lý…"; tắt → trả lại.
        /// </summary>
        public void SetLoading(bool loading, string text = "Đang xử lý…")
        {
            if (loading == Loading) return;
            Loading = loading;
            if (loading)
            {
                _labelBeforeLoading = Label != null ? Label.text : null;
                _interactableBeforeLoading = Interactable;
                Interactable = false;
                if (Label != null && !string.IsNullOrEmpty(_labelBeforeLoading)) Label.text = text;
            }
            else
            {
                Interactable = _interactableBeforeLoading;
                if (Label != null && _labelBeforeLoading != null) Label.text = _labelBeforeLoading;
            }
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
            {
                UIThemeAsset.Changed += RefreshEditorColor;
                RefreshEditorColor();
                return;
            }
            if (!All.Contains(this)) All.Add(this);
            _timer = 0f;
            _requireExit = true;
            _pressed = false;
            transform.localScale = Vector3.one;
        }

        void OnDisable()
        {
            UIThemeAsset.Changed -= RefreshEditorColor;
            All.Remove(this);
            _timer = 0f;
            _pressed = false;
            _pointerOver = false;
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

        // ------------------------------------------------------------------ EventSystem (chuột / chạm)

        public void OnPointerEnter(PointerEventData e) => _pointerOver = true;
        public void OnPointerExit(PointerEventData e) { _pointerOver = false; _pressed = false; }

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) return;
            _pressed = true;
            _bounce = 0.5f;
        }

        public void OnPointerUp(PointerEventData e) => _pressed = false;

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable || SuppressRelease) return;
            if (e != null && e.button != PointerEventData.InputButton.Left) return;
            Click();
        }

        /// <summary>Con trỏ bàn tay / điểm màn hình đang trỏ vào CHÍNH nút này (không bị gì che).</summary>
        bool IsTopAt(Vector2 screenPos)
        {
            if (!UIRaycast.Available) return Hit(screenPos);
            return UIRaycast.TopButton(screenPos) == this;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            UpdateBounce();
            var input = HandInput.Instance;
            if (input == null || Rect == null) return;
            if (UIRaycast.Available) { UpdateWithEventSystem(input); return; }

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

        void UpdateWithEventSystem(HandInput input)
        {
            if (!Interactable)
            {
                _timer = 0f;
                _pressed = false;
                ApplyColor(false);
                return;
            }
            // Dwell: giữ con trỏ bàn tay trên nút (chỉ với nguồn camera) — chỉ nút trên cùng
            bool dwellAllowed = input.SupportsDwell || GameConfig.DwellWithMouse;
            bool over = dwellAllowed && input.PointerVisible && IsTopAt(input.ScreenPosition);
            if (!over)
            {
                _requireExit = false;
                _timer = 0f;
            }
            else if (!_requireExit)
            {
                _timer += Time.unscaledDeltaTime;
                CursorView.ReportProgress(_timer / GameConfig.DwellTime, UITheme.DwellRing);
                if (_timer >= GameConfig.DwellTime) Click();
            }
            ApplyColor(over || _pointerOver);
        }

        public void Click()
        {
            // Nút chưa gắn hành động (ví dụ object thừa từ prefab cũ) không được "nuốt" cú bấm của nút khác
            if (_onClick == null) return;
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
            if (this == null || Background == null || !TintBackground && Interactable) return;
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
