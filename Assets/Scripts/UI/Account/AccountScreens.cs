using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Khung chung cho các màn tài khoản: nền BẦU TRỜI phủ kín (cả vùng tai thỏ), bảng trắng co giãn theo màn hình, tiêu đề chữ mực, nút
    /// quay lại, nội dung trong vùng cuộn (VerticalLayoutGroup → màn thấp / bàn phím mở vẫn xem hết), ô lỗi, đẩy lên
    /// khi bàn phím che (KeyboardAvoider). Run(): nút chuyển trạng thái "Đang xử lý…", lỗi → câu tiếng Việt.
    /// </summary>
    public abstract class AccountScreen : MonoBehaviour
    {
        [SerializeField] protected RectTransform _root, _panel, _content;
        [SerializeField] protected Text _title, _error;
        [SerializeField] protected MascotView _mascot;
        protected FormNavigator _nav;
        public event Action BackClicked;
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        protected void BuildFrame(Transform parent, string rootName, string title, bool back, Vector2 min, Vector2 max)
        {
            _root = UIFactory.CreateRect(parent, rootName);
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            var stg = sky.GetComponent<ThemedGraphic>(); if (stg != null) stg.color = ThemeColor.None;
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            _panel = panel.rectTransform;
            UIFactory.Fraction(_panel, min, max);
            UIHitTest.Register(_panel);
            UIFactory.GetOrAdd<KeyboardAvoider>(_panel.gameObject);
            float btn = Mathf.Max(104f, UIMetrics.MinTouch);
            _title = KidUI.Title(_panel, "TitleText", title, 62);
            UIFactory.TopStretch(_title.rectTransform, -24, 96, btn + 40f);
            if (back)
            {
                var b = KidUI.RoundButton(_panel, "BackButton", "back", KidPalette.Blue, btn, () => BackClicked?.Invoke());
                UIFactory.Place(b.Rect, new Vector2(0f, 1f), new Vector2(24, -20), Vector2.one * btn);
            }
            // Bi Bút Chì đứng cạnh bảng (bên trái, ngoài bảng — chỉ hiện khi còn chỗ)
            _mascot = MascotView.Create(_root, "Mascot", 320f, null);
            UIFactory.Layout(_mascot.Rect, new Vector2(min.x, 0f), new Vector2(min.x, 0f), new Vector2(1f, 0f), new Vector2(-16f, 30f), new Vector2(213f, 320f));
            var scroll = ScrollArea.Create(_panel, "FormScroll");
            UIFactory.Stretch(scroll.Viewport, new Vector2(50, 30), new Vector2(-50, -130));
            scroll.ConfigureList(22f, new RectOffset(10, 10, 10, 30));
            _content = scroll.Content;
            _nav = UIFactory.GetOrAdd<FormNavigator>(_root.gameObject);
            _root.gameObject.SetActive(false);
        }

        protected Text Info(Transform parent, string name, string text, int size = 32, Color? color = null, TextAnchor align = TextAnchor.MiddleCenter, float height = 70f)
        {
            var t = UIFactory.CreateText(parent, name, text, size, color ?? UITheme.TextDim, align);
            UIFactory.Element(t, -1, height);
            return t;
        }

        protected DwellButton Button(Transform parent, string name, string label, Action onClick, Color? color = null, float height = 0f)
        {
            float h = height > 0 ? height : Mathf.Max(110f, UIMetrics.MinTouch);
            var b = UIFactory.CreateButton(parent, name, label, new Vector2(600, h), onClick, 38);
            if (color.HasValue && UIFactory.IsNew(b)) b.NormalColor = color.Value;
            UIFactory.Element(b, -1, h);
            return b;
        }

        public virtual void Show()
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetError(null);
            ScrollTop();
            if (isActiveAndEnabled) StartCoroutine(ScrollTopNextFrame());
            if (_mascot != null) _mascot.gameObject.SetActive(_panel.anchorMin.x >= 0.14f);
            if (!was) UITween.PopIn(_panel, 0f, UITween.Appear);
        }

        public virtual void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        /// <summary>Về đầu form (dựng lại layout trước: ContentSizeFitter đổi chiều cao làm lệch vị trí cuộn).</summary>
        void ScrollTop()
        {
            if (_content == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _content.GetComponentInParent<ScrollArea>()?.ScrollToTop();
        }

        System.Collections.IEnumerator ScrollTopNextFrame()
        {
            yield return null;
            ScrollTop();
        }

        protected void SetError(string msg) => FormWidgets.SetError(_error, msg);

        /// <summary>Chạy thao tác mạng: khóa nút, hiện lỗi thân thiện, gọi onOk khi thành công.</summary>
        protected async void Run(DwellButton btn, Func<Task> action, Action onOk)
        {
            if (btn != null && btn.Loading) return;
            SetError(null);
            btn?.SetLoading(true);
            try
            {
                await action();
                btn?.SetLoading(false);
                onOk?.Invoke();
            }
            catch (Exception e)
            {
                btn?.SetLoading(false);
                SetError(AccountErrors.Friendly(e));
            }
        }

        protected static AccountService Acc => AccountService.Instance;

        /// <summary>Lưới chọn avatar (5 cột).</summary>
        protected List<DwellButton> AvatarPicker(Transform parent, string name, Action<string> picked)
        {
            var grid = UIFactory.CreateRect(parent, name);
            var g = UIFactory.GetOrAdd<GridLayoutGroup>(grid.gameObject);
            float cell = Mathf.Max(128f, UIMetrics.MinTouch);
            if (UIFactory.IsNew(grid))
            {
                g.cellSize = new Vector2(cell, cell);
                g.spacing = new Vector2(18, 18);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = 5;
                g.childAlignment = TextAnchor.UpperCenter;
            }
            UIFactory.Element(grid, -1, cell * 2 + 14);
            var list = new List<DwellButton>();
            foreach (var id in AvatarIcons.Ids)
            {
                string a = id;
                // Nút tròn kẹo màu riêng + avatar con vật (ảnh màu → không tô lại biểu tượng); đang chọn = xanh lá
                var b = KidUI.RoundButton(grid, "Avatar_" + id, "user", AvatarIcons.ColorOf(id), cell, null);
                b.ContrastIcon = false;
                if (b.Icon != null)
                {
                    b.Icon.sprite = AvatarIcons.Get(id);
                    b.Icon.color = Color.white;
                    if (UIFactory.IsNew(b)) { var irt = b.Icon.rectTransform; irt.anchorMin = new Vector2(0.1f, 0.14f); irt.anchorMax = new Vector2(0.9f, 0.92f); }
                }
                b.NormalColor = AvatarIcons.ColorOf(id);
                b.SetOnClick(() => { foreach (var x in list) x.Selected = x == b; picked(a); });
                list.Add(b);
            }
            return list;
        }

        protected static void SelectAvatar(List<DwellButton> list, string id)
        {
            foreach (var b in list) b.Selected = b.name == "Avatar_" + id;
        }
    }

    // ================================================================================================ Splash

    /// <summary>
    /// Màn khởi động: Bi Bút Chì (nghiêng như đang viết) chạy từ trái sang phải VẼ RA logo tên game — chữ hiện dần ngay sau
    /// ngòi bút (RectMask2D mở rộng theo bút) kèm nét gạch chân màu cam — rồi nhảy lên vui mừng. Dưới: vòng tải, trạng thái
    /// (đang kết nối / ngoại tuyến), phiên bản. Giảm chuyển động → hiện ngay logo đầy đủ.
    /// </summary>
    public class SplashUI : MonoBehaviour
    {
        const float DrawTime = 1.6f;
        [SerializeField] RectTransform _root, _ring, _mask, _underline;
        [SerializeField] Text _status, _version;
        [SerializeField] MascotView _pen;
        float _start = -100f;
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "Splash");
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            var stg = sky.GetComponent<ThemedGraphic>(); if (stg != null) stg.color = ThemeColor.None;
            // Vùng chữ: mặt nạ mở rộng dần theo bút
            var area = UIFactory.CreateRect(_root, "LogoArea");
            UIFactory.Fraction(area, new Vector2(0.08f, 0.42f), new Vector2(0.92f, 0.72f));
            _mask = UIFactory.CreateRect(area, "LogoMask");
            UIFactory.GetOrAdd<RectMask2D>(_mask.gameObject);
            UIFactory.Layout(_mask, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 0f));
            var name = KidUI.RainbowTitle(_mask, "AppNameText", "Vẽ Cử Chỉ Tay", 170);
            UIFactory.Layout(name.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1600f, 0f));
            var under = UIFactory.CreateImage(_mask, "Underline", KidPalette.Orange, KidArt.Get("Pill"));
            _underline = under.rectTransform;
            if (UIFactory.IsNew(under)) under.type = Image.Type.Sliced;
            UIFactory.Layout(_underline, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(120f, 6f), new Vector2(1360f, 26f));
            var tagline = KidUI.Title(_root, "TaglineText", "Bé vẽ cùng AI", 56);
            UIFactory.Fraction(tagline.rectTransform, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.4f));
            _pen = MascotView.Create(area, "Pen", 300f, null);
            UIFactory.Layout(_pen.Rect, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.06f), new Vector2(0f, 0f), new Vector2(200f, 300f));
            var ring = UIFactory.CreateImage(_root, "LoadingRing", KidPalette.Blue, RenderUtil.Ring);
            _ring = ring.rectTransform;
            UIFactory.Place(_ring, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(110, 110));
            ring.type = Image.Type.Filled;
            ring.fillAmount = 0.75f;
            _status = UIFactory.CreateText(_root, "StatusText", "Đang khởi động…", 34, UITheme.TextDim);
            UIFactory.Fraction(_status.rectTransform, new Vector2(0.1f, 0.06f), new Vector2(0.9f, 0.14f));
            _version = UIFactory.CreateText(_root, "VersionText", "", 26, UITheme.TextDim, TextAnchor.LowerRight);
            UIFactory.Layout(_version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24, 16), new Vector2(500, 50));
            _version.text = BuildInfo.Label;
            _root.gameObject.SetActive(false);
        }

        public void Show(string status = null)
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetStatus(status ?? "Đang khởi động…");
            if (!was) { _start = Time.realtimeSinceStartup; if (_pen != null) _pen.SetMood(MascotMood.Happy); }
        }

        public void SetStatus(string s) { if (_status != null) _status.text = s; }
        public void Hide() => _root.gameObject.SetActive(false);

        void Update()
        {
            if (!Visible) return;
            if (_ring != null) _ring.Rotate(0f, 0f, -240f * Time.unscaledDeltaTime);
            if (_mask == null || _pen == null) return;
            var area = (RectTransform)_mask.parent;
            float w = area.rect.width;
            float t = Time.realtimeSinceStartup - _start;
            float k = UITween.ReduceMotion ? 1f : Mathf.Clamp01(t / DrawTime);
            float e = Ease.InOutSine(k);
            _mask.sizeDelta = new Vector2(w * e, 0f);
            // Bút nghiêng 35° chạy theo mép chữ, nhấp nhô như đang viết; viết xong → đứng thẳng, nhảy mừng
            bool writing = k < 1f;
            float bob = writing ? Mathf.Sin(t * 26f) * 14f : 0f;
            _pen.Rect.anchoredPosition = new Vector2(Mathf.Min(w * e + 30f, w + 40f), area.rect.height * 0.18f + bob);
            _pen.Rect.localEulerAngles = new Vector3(0, 0, writing ? 35f : 0f);
            if (!writing && _pen.Mood != MascotMood.Cheer) _pen.SetMood(MascotMood.Cheer);
        }
    }

    // ================================================================================================ Chào mừng

    public class WelcomeUI : AccountScreen
    {
        [SerializeField] DwellButton _guest, _google, _apple;
        [SerializeField] Text _message;
        public event Action LoginClicked, RegisterClicked, PrivacyClicked, Entered;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Welcome", "Chào bé!", false, new Vector2(0.24f, 0.04f), new Vector2(0.76f, 0.96f));
            _message = Info(_content, "MessageText", "Bé vẽ bằng ngón tay, AI đoán xem bé vẽ gì!", 34, UITheme.TextColor);
            _guest = Button(_content, "PlayGuestButton", "Chơi ngay", PlayGuest, UITheme.Primary, Mathf.Max(130f, UIMetrics.MinTouch));
            Button(_content, "LoginButton", "Đăng nhập", () => LoginClicked?.Invoke());
            Button(_content, "RegisterButton", "Tạo tài khoản (cần bố mẹ)", () => RegisterClicked?.Invoke(), KidPalette.Purple);
            _google = Button(_content, "GoogleButton", "Đăng nhập với Google", Google, new Color(0.92f, 0.3f, 0.25f));
            _apple = Button(_content, "AppleButton", "Đăng nhập với Apple", Apple, new Color(0.1f, 0.1f, 0.12f));
            _error = FormWidgets.CreateError(_content);
            Info(_content, "GuestNoteText", "Chơi ngay: tiến độ lưu trên máy này. Tạo tài khoản để không mất tiến độ khi đổi máy.", 26);
            FormWidgets.CreateLink(_content, "PrivacyLink", "Chính sách quyền riêng tư", () => PrivacyClicked?.Invoke());
#if GOOGLE_SIGNIN
            _google.gameObject.SetActive(true);
#else
            _google.gameObject.SetActive(false);
#endif
#if APPLE_SIGNIN
            _apple.gameObject.SetActive(Application.platform == RuntimePlatform.IPhonePlayer || Application.isEditor);
#else
            _apple.gameObject.SetActive(false);
#endif
        }

        public void Show(string message)
        {
            Show();
            if (!string.IsNullOrEmpty(message)) SetError(message);
        }

        void PlayGuest() => Run(_guest, () => Acc.PlayAsGuestAsync(), () => Entered?.Invoke());

        void Google()
        {
#if GOOGLE_SIGNIN
            Run(_google, async () => await Acc.SignInGoogleAsync(await SocialSignIn.GoogleIdTokenAsync(), false), () => Entered?.Invoke());
#endif
        }

        void Apple()
        {
#if APPLE_SIGNIN
            Run(_apple, async () => await Acc.SignInAppleAsync(await SocialSignIn.AppleIdentityTokenAsync(), false), () => Entered?.Invoke());
#endif
        }
    }

    // ================================================================================================ Đăng nhập

    public class LoginUI : AccountScreen
    {
        [SerializeField] InputField _email, _password;
        [SerializeField] DwellButton _submit;
        public event Action ForgotClicked, RegisterClicked, LoggedIn;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Login", "Đăng nhập", true, new Vector2(0.2f, 0.04f), new Vector2(0.8f, 0.96f));
            _email = FormWidgets.CreateInput(_content, "EmailInput", "Email của bố mẹ", InputField.ContentType.EmailAddress);
            _password = FormWidgets.CreateInput(_content, "PasswordInput", "Mật khẩu", InputField.ContentType.Password);
            _error = FormWidgets.CreateError(_content);
            _submit = Button(_content, "LoginButton", "Đăng nhập", Submit, KidPalette.Green);
            FormWidgets.CreateLink(_content, "ForgotPasswordLink", "Quên mật khẩu?", () => ForgotClicked?.Invoke());
            FormWidgets.CreateLink(_content, "RegisterLink", "Chưa có tài khoản? Tạo mới", () => RegisterClicked?.Invoke());
            _nav.Set(Submit, _email, _password);
        }

        public void Show(string message)
        {
            Show();
            _password.text = "";
            if (!string.IsNullOrEmpty(message)) SetError(message);
            _nav.FocusFirst();
        }

        public void Submit() => Run(_submit, () => Acc.LoginEmailAsync(_email.text, _password.text), () => { _password.text = ""; LoggedIn?.Invoke(); });
    }

    // ================================================================================================ Đăng ký / Liên kết

    public class RegisterUI : AccountScreen
    {
        [SerializeField] InputField _name, _email, _password;
        [SerializeField] DwellButton _submit, _privacyCheck;
        [SerializeField] Text _modeInfo;
        List<DwellButton> _avatars;
        string _avatar = "cat";
        bool _link;
        public event Action PrivacyClicked, Done;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Register", "Tạo tài khoản", true, new Vector2(0.15f, 0.03f), new Vector2(0.85f, 0.97f));
            _modeInfo = Info(_content, "ModeInfoText", "Bố mẹ giúp bé tạo tài khoản nhé!", 30);
            _name = FormWidgets.CreateInput(_content, "NameInput", "Tên của bé (3–20 chữ)", InputField.ContentType.Standard, 20);
            Info(_content, "AvatarLabel", "Chọn hình đại diện:", 30, UITheme.TextColor, TextAnchor.MiddleLeft, 50);
            _avatars = AvatarPicker(_content, "AvatarGrid", a => _avatar = a);
            _email = FormWidgets.CreateInput(_content, "EmailInput", "Email của bố mẹ", InputField.ContentType.EmailAddress);
            _password = FormWidgets.CreateInput(_content, "PasswordInput", "Mật khẩu (ít nhất 8 ký tự)", InputField.ContentType.Password);
            _privacyCheck = Button(_content, "PrivacyCheckButton", "Bố mẹ đã đọc Chính sách quyền riêng tư", TogglePrivacy, KidPalette.Hex("#E7EEF6"), 90f);
            FormWidgets.CreateLink(_content, "PrivacyLink", "Xem Chính sách quyền riêng tư", () => PrivacyClicked?.Invoke());
            _error = FormWidgets.CreateError(_content);
            _submit = Button(_content, "SubmitButton", "Tạo tài khoản", Submit, KidPalette.Green);
            _nav.Set(Submit, _name, _email, _password);
        }

        void TogglePrivacy()
        {
            _privacyCheck.Selected = !_privacyCheck.Selected;
            // Đã đánh dấu = nút xanh lá (font Baloo/Nunito không có ký tự ✓)
            _privacyCheck.SetLabel(_privacyCheck.Selected ? "Bố mẹ ĐÃ ĐỌC Chính sách quyền riêng tư" : "Bố mẹ đã đọc Chính sách quyền riêng tư");
        }

        /// <summary>link = true: khách liên kết email (giữ tiến độ).</summary>
        public void Show(bool link)
        {
            _link = link;
            Show();
            _title.text = link ? "Liên kết tài khoản" : "Tạo tài khoản";
            _modeInfo.text = link ? "Thêm email để giữ tiến độ của bé khi đổi máy." : "Bố mẹ giúp bé tạo tài khoản nhé!";
            _submit.SetLabel(link ? "Liên kết tài khoản" : "Tạo tài khoản");
            var p = Acc != null ? Acc.Profile : null;
            _name.text = link && p != null ? p.displayName : "";
            _avatar = link && p != null && !string.IsNullOrEmpty(p.avatar) ? p.avatar : "cat";
            SelectAvatar(_avatars, _avatar);
            _password.text = "";
            _nav.FocusFirst();
        }

        public void Submit()
        {
            // Kiểm tra ngay trên máy trước khi hỏi bố mẹ
            string err = AccountValidation.DisplayName(_name.text) ?? AccountValidation.Email(_email.text) ?? AccountValidation.Password(_password.text);
            if (err != null) { SetError(AccountErrors.Of(err)); return; }
            if (!_privacyCheck.Selected) { SetError("Bố mẹ hãy đọc và đánh dấu Chính sách quyền riêng tư trước nhé."); return; }
            InputDialog.ShowParentGate(() =>
            {
                if (_link) Run(_submit, () => LinkThenAvatar(), () => Done?.Invoke());
                else Run(_submit, () => Acc.RegisterEmailAsync(_email.text, _password.text, _name.text, _avatar), () => Done?.Invoke());
            });
        }

        async Task LinkThenAvatar()
        {
            await Acc.LinkEmailAsync(_email.text, _password.text, _name.text);
            if (Acc.Profile != null && Acc.Profile.avatar != _avatar) await Acc.UpdateProfileAsync(null, _avatar);
        }
    }

    // ================================================================================================ Quên mật khẩu

    public class ForgotPasswordUI : AccountScreen
    {
        [SerializeField] RectTransform _step1, _step2, _step3;
        [SerializeField] InputField _email, _code, _newPassword;
        [SerializeField] DwellButton _send, _confirm;
        [SerializeField] Text _sentInfo;
        public event Action BackToLogin;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "ForgotPassword", "Quên mật khẩu", true, new Vector2(0.2f, 0.04f), new Vector2(0.8f, 0.96f));
            _step1 = Step("Step1_Email");
            Info(_step1, "HelpText", "Nhập email đã đăng ký. Chúng tôi sẽ gửi mã 6 số (hiệu lực 15 phút).", 30);
            _email = FormWidgets.CreateInput(_step1, "EmailInput", "Email của bố mẹ", InputField.ContentType.EmailAddress);
            _send = Button(_step1, "SendCodeButton", "Gửi mã", SendCode, KidPalette.Green);

            _step2 = Step("Step2_Code");
            _sentInfo = Info(_step2, "SentInfoText", "", 30);
            _code = FormWidgets.CreateInput(_step2, "CodeInput", "Mã 6 số trong email", InputField.ContentType.IntegerNumber, 6);
            _newPassword = FormWidgets.CreateInput(_step2, "NewPasswordInput", "Mật khẩu mới (ít nhất 8 ký tự)", InputField.ContentType.Password);
            _confirm = Button(_step2, "ConfirmButton", "Đổi mật khẩu", Confirm, KidPalette.Green);
            FormWidgets.CreateLink(_step2, "ResendLink", "Gửi lại mã", SendCode);

            _step3 = Step("Step3_Done");
            Info(_step3, "DoneText", "Đã đổi mật khẩu! Bố mẹ đăng nhập bằng mật khẩu mới nhé.", 34, KidPalette.Green);
            Button(_step3, "BackToLoginButton", "Đăng nhập", () => BackToLogin?.Invoke(), KidPalette.Blue);
            _error = FormWidgets.CreateError(_content);
            _nav.Set(Confirm, _code, _newPassword);
        }

        RectTransform Step(string name)
        {
            var r = UIFactory.CreateRect(_content, name);
            var v = UIFactory.GetOrAdd<VerticalLayoutGroup>(r.gameObject);
            if (UIFactory.IsNew(r))
            {
                v.spacing = 22f;
                v.childControlWidth = v.childControlHeight = true;
                v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;
            }
            var fit = UIFactory.GetOrAdd<ContentSizeFitter>(r.gameObject);
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return r;
        }

        void ShowStep(int n)
        {
            _step1.gameObject.SetActive(n == 1);
            _step2.gameObject.SetActive(n == 2);
            _step3.gameObject.SetActive(n == 3);
        }

        public void Show(string email)
        {
            Show();
            if (!string.IsNullOrEmpty(email)) _email.text = email;
            _code.text = _newPassword.text = "";
            ShowStep(1);
        }

        void SendCode() => Run(_send, () => Acc.RequestPasswordResetAsync(_email.text), () =>
        {
            _sentInfo.text = "Đã gửi mã tới " + _email.text.Trim() + ". Kiểm tra hộp thư (cả mục Spam) nhé.";
            ShowStep(2);
        });

        void Confirm() => Run(_confirm, () => Acc.ConfirmPasswordResetAsync(_email.text, _code.text, _newPassword.text), () => ShowStep(3));

        public string Email => _email != null ? _email.text : "";
    }

    // ================================================================================================ Chính sách quyền riêng tư

    public class PrivacyUI : AccountScreen
    {
        public const string PolicyText =
            "<b>Chính sách quyền riêng tư — Vẽ Cử Chỉ Tay</b>\n\n" +
            "<b>1. Dữ liệu chúng tôi lưu</b>\n• Tên hiển thị và hình đại diện bé chọn.\n• Email của bố mẹ (chỉ khi tạo tài khoản) để đăng nhập và lấy lại mật khẩu.\n" +
            "• Tiến độ chơi (số sao, sticker), bức vẽ trong Bộ sưu tập, kết quả trận Thách đấu, điểm hạng.\n" +
            "• Hình ảnh camera chỉ xử lý trên máy để nhận diện bàn tay, KHÔNG gửi đi đâu.\n\n" +
            "<b>2. Chúng tôi KHÔNG</b>\n• Không có trò chuyện (chat) tự do giữa người chơi.\n• Không hiển thị quảng cáo, không bán dữ liệu.\n" +
            "• Không thu thập vị trí, danh bạ, ảnh trong máy.\n\n" +
            "<b>3. Người chơi khác thấy gì</b>\nChỉ tên hiển thị, hình đại diện, bức vẽ trong trận và điểm hạng.\n\n" +
            "<b>4. Quyền của bố mẹ</b>\n• Xem, sửa tên/hình đại diện trong màn Hồ sơ.\n• Xóa tài khoản bất kỳ lúc nào: Hồ sơ > Xóa tài khoản. Mọi dữ liệu (hồ sơ, tiến độ, bức vẽ, lịch sử trận) bị xóa vĩnh viễn.\n\n" +
            "<b>5. Bảo mật</b>\nMật khẩu được mã hóa một chiều (bcrypt) trên máy chủ; ứng dụng không lưu mật khẩu. Kết nối máy chủ dùng HTTPS khi phát hành.\n\n" +
            "<b>6. Liên hệ</b>\nMọi câu hỏi về dữ liệu của bé, bố mẹ vui lòng liên hệ nhà phát triển qua email trong trang cửa hàng ứng dụng.";

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Privacy", "Quyền riêng tư", true, new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.96f));
            var t = UIFactory.CreateText(_content, "PolicyText", PolicyText, 30, UITheme.TextColor, TextAnchor.UpperLeft);
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var fit = UIFactory.GetOrAdd<ContentSizeFitter>(t.gameObject);
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
