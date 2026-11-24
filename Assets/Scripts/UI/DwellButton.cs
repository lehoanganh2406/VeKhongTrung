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
    /// - Nút "kẹo dẻo": nhấn → mặt nút lún xuống (squash: rộng ra, thấp xuống), thả → nảy lên (dao động tắt dần);
    ///   hover/chạm → phóng to 1.05. Chữ/biểu tượng tự đổi màu theo độ sáng nền (AutoContrast): nền màu vừa → trắng
    ///   có viền mực; nền sáng (vàng, trắng) → chữ mực #2B2D42, tắt viền.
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
        /// <summary>Nếu đặt: nút chỉ nhận con trỏ khi con trỏ nằm trong vùng này (danh sách cuộn).</summary>
        public RectTransform ClipRect;
        /// <summary>Có đổi màu nền theo trạng thái không (tắt cho nút dạng ô màu).</summary>
        public bool TintBackground = true;
        /// <summary>Tự đổi màu chữ (và biểu tượng nếu ContrastIcon) theo độ sáng nền nút.</summary>
        public bool AutoContrast = true;
        /// <summary>Biểu tượng là mặt nạ trắng (tô lại được). Tắt cho ảnh màu (avatar, hình xem trước).</summary>
        public bool ContrastIcon = true;
        /// <summary>Phóng to nhẹ khi trỏ vào (thẻ, nút lớn).</summary>
        public float HoverScale = 1.05f;
        /// <summary>
        /// &gt; 0: thao tác nguy hiểm (xóa hết, làm lại, thoát) — chuột/chạm phải GIỮ đủ số giây này (vòng tiến trình chạy
        /// quanh nút), bấm nhanh không làm gì. Bàn tay (dwell) vốn đã phải giữ.
        /// </summary>
        public float HoldSeconds;
        float _holdTimer;
        Image _holdRing;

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

        /// <summary>RectTransform của nút (null nếu object không phải UI — ví dụ prefab cũ chưa sinh lại; không ném lỗi).</summary>
        public RectTransform Rect => transform as RectTransform;
        public Text Label => _label;
        public Image Background => _background;
        public Image Icon { get => _icon; set => _icon = value; }

        Action _onClick;
        float _timer;
        bool _requireExit;
        bool _pressed;
        bool _pointerOver;   // chuột đang ở trên nút (EventSystem)
        float _bounce;   // 0..1, giảm dần → hiệu ứng nảy
        float _hoverAmount;   // 0..1 → phóng to HoverScale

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
            _bounce = 0f;
            _holdTimer = 0f;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_pressed) _bounce = 1f;   // thả ra → nảy lên
            _pressed = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable) return;
            if (e != null && e.button != PointerEventData.InputButton.Left) return;
            if (HoldSeconds > 0f) return;   // nút "giữ để làm": kích hoạt trong Update khi giữ đủ lâu
            Click();
        }

        /// <summary>Giữ chuột/chạm trên nút "giữ để làm": vòng tiến trình đầy → kích hoạt.</summary>
        void UpdateHold()
        {
            if (HoldSeconds <= 0f) return;
            if (_pressed && Interactable)
            {
                _holdTimer += Time.unscaledDeltaTime;
                if (_holdRing == null) _holdRing = CreateHoldRing();
                _holdRing.enabled = true;
                _holdRing.fillAmount = Mathf.Clamp01(_holdTimer / HoldSeconds);
                if (_holdTimer >= HoldSeconds)
                {
                    _pressed = false;
                    _holdTimer = 0f;
                    _holdRing.enabled = false;
                    Click();
                }
            }
            else
            {
                _holdTimer = 0f;
                if (_holdRing != null && _holdRing.enabled) _holdRing.enabled = false;
            }
        }

        Image CreateHoldRing()
        {
            var go = new GameObject("HoldRing", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = KidArt.Get("RingFill");
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.color = KidPalette.Orange;
            img.raycastTarget = false;
            img.preserveAspect = true;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-14, -14); rt.offsetMax = new Vector2(14, 14);
            return img;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            UpdateBounce(_pointerOver || _timer > 0f);
            UpdateHold();
            var input = HandInput.Instance;
            if (input == null || Rect == null) return;
            UpdateWithEventSystem(input);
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
            // Chỉ nút TRÊN CÙNG tại vị trí con trỏ (UIRaycast qua EventSystem) — nút bị panel khác che thì không nhận
            bool over = dwellAllowed && input.PointerVisible && UIRaycast.TopButton(input.ScreenPosition) == this;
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

        /// <summary>
        /// Lún/nảy kiểu kẹo dẻo: đang nhấn → (1.06, 0.88); thả → dao động tắt dần sin(2.5π·k)·(1−k) quanh 1 trong ~0.35s
        /// (chiều dọc ngược pha chiều ngang → "dẻo"); trỏ vào → phóng to dần tới HoverScale. Giảm chuyển động → bỏ qua.
        /// </summary>
        void UpdateBounce(bool hover)
        {
            float dt = Time.unscaledDeltaTime;
            _hoverAmount = Mathf.MoveTowards(_hoverAmount, hover && Interactable ? 1f : 0f, dt * 8f);
            if (_bounce <= 0f && !_pressed && _hoverAmount <= 0f)
            {
                if (transform.localScale != Vector3.one && !UITween.ReduceMotion && _wasAnimating) transform.localScale = Vector3.one;
                _wasAnimating = false;
                return;
            }
            _wasAnimating = true;
            if (UITween.ReduceMotion) { transform.localScale = Vector3.one; return; }
            float h = 1f + (HoverScale - 1f) * _hoverAmount;
            Vector3 s;
            if (_pressed) s = new Vector3(1.06f, 0.88f, 1f);
            else
            {
                _bounce = Mathf.Max(0f, _bounce - dt / 0.35f);
                float k = 1f - _bounce;
                float w = _bounce > 0f ? Mathf.Sin(k * Mathf.PI * 2.5f) * _bounce * 0.12f : 0f;
                s = new Vector3(h - w * 0.6f, h + w, 1f);
            }
            transform.localScale = s;
        }

        bool _wasAnimating;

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
            ApplyContrast(Interactable ? (Selected ? SelectedColor : NormalColor) : UITheme.ButtonDisabled);
        }

        /// <summary>Chữ/biểu tượng theo độ sáng nền: nền sáng → mực #2B2D42 (không viền), còn lại → trắng có viền mực.</summary>
        void ApplyContrast(Color bg)
        {
            if (!AutoContrast || !TintBackground) return;
            bool dark = KidPalette.NeedsDarkText(bg);
            var fg = dark ? KidPalette.Ink : UITheme.ButtonText;
            if (_label != null)
            {
                if (_label.color != fg) _label.color = fg;
                var o = _label.GetComponent<Outline>();
                if (o != null && o.enabled == dark) o.enabled = !dark;
            }
            if (_icon != null && ContrastIcon && _icon.color != fg) _icon.color = fg;
        }
    }
}
