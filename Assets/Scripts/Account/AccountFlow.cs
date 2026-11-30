using System;
using System.Threading.Tasks;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.UI;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Luồng màn hình tài khoản: Splash (kiểm tra kết nối + phiên bản) → phiên hợp lệ: vào thẳng Menu; chưa đăng nhập:
    /// Chào mừng (Khách / Đăng nhập / Đăng ký / Google / Apple). Nối các màn Đăng nhập, Đăng ký (cổng phụ huynh),
    /// Quên mật khẩu, Hồ sơ (liên kết, đăng xuất, xóa), Quyền riêng tư. Phiên hết hạn → Đăng nhập kèm thông báo.
    /// ESC / nút Back Android: lùi một màn.
    /// </summary>
    public class AccountFlow : MonoBehaviour
    {
        AccountService _acc;
        GameFlow _flow;
        MainMenuUI _menu;
        SplashUI _splash;
        WelcomeUI _welcome;
        LoginUI _login;
        RegisterUI _register;
        ForgotPasswordUI _forgot;
        ProfileUI _profile;
        PrivacyUI _privacy;

        /// <summary>Gọi khi vào Menu lần đầu (Phase 3: Onboarding / Cần cập nhật).</summary>
        public Func<bool> BeforeMenu;
        public Action NeedUpdate;

        public void Init(AccountService acc, GameFlow flow, MainMenuUI menu, SplashUI splash, WelcomeUI welcome, LoginUI login,
            RegisterUI register, ForgotPasswordUI forgot, ProfileUI profile, PrivacyUI privacy)
        {
            _acc = acc; _flow = flow; _menu = menu; _splash = splash; _welcome = welcome; _login = login;
            _register = register; _forgot = forgot; _profile = profile; _privacy = privacy;

            welcome.LoginClicked += () => login.Show(null);
            welcome.RegisterClicked += () => register.Show(false);
            welcome.PrivacyClicked += () => privacy.Show();
            welcome.Entered += EnterGame;
            login.BackClicked += () => { login.Hide(); if (!_acc.SignedIn) welcome.Show(); };
            login.ForgotClicked += () => forgot.Show(null);
            login.RegisterClicked += () => { login.Hide(); register.Show(false); };
            login.LoggedIn += () => { login.Hide(); welcome.Hide(); EnterGame(); };
            register.BackClicked += () => register.Hide();
            register.PrivacyClicked += () => privacy.Show();
            register.Done += () =>
            {
                bool wasLink = _profile.Visible;
                register.Hide();
                welcome.Hide();
                ToastHub.Show(wasLink ? "Đã liên kết tài khoản — tiến độ của bé được giữ nguyên!" : "Tạo tài khoản thành công!", 2.5f);
                if (wasLink) profile.Refresh(); else EnterGame();
            };
            forgot.BackClicked += () => forgot.Hide();
            forgot.BackToLogin += () => { forgot.Hide(); login.Show(null); };
            privacy.BackClicked += () => privacy.Hide();
            profile.BackClicked += () => profile.Hide();
            profile.LinkClicked += () => register.Show(true);
            profile.PrivacyClicked += () => privacy.Show();
            profile.SignedOut += () => { profile.Hide(); _flow.ShowMainMenu(); welcome.Show(null); };
            menu.ProfileClicked += () => profile.Show();

            acc.SessionExpired += msg => { HideAll(); _flow.ShowMainMenu(); welcome.Show(); login.Show(msg); };
            acc.ProfileChanged += RefreshMenuProfile;
            AvatarPhoto.Changed += RefreshMenuProfile;
            var sync = ProgressSync.Instance;
            if (sync != null) sync.StatusChanged += s => _menu.SetSync(SyncBadge.Describe(s), SyncBadge.ColorOf(s));
        }

        void OnDestroy() => AvatarPhoto.Changed -= RefreshMenuProfile;

        void HideAll()
        {
            foreach (var s in new AccountScreen[] { _welcome, _login, _register, _forgot, _profile, _privacy }) s.Hide();
        }

        void RefreshMenuProfile()
        {
            var p = _acc.Profile;
            if (p == null) { _menu.SetProfile(IconFactory.Get("user"), UITheme.ButtonNormal, "Bé"); return; }
            _menu.SetProfile(AvatarIcons.Current(p), AvatarIcons.CurrentColor(p), p.displayName);
            if (_profile.Visible) _profile.Refresh();
        }

        /// <summary>Khởi động: Splash → (Cần cập nhật) → Menu hoặc Chào mừng.</summary>
        /// <summary>Đã xong khởi động (đang ở Menu hoặc màn Chào mừng / Cần cập nhật).</summary>
        public bool Started { get; private set; }

        public async void Begin()
        {
            Started = false;
            _flow.ShowMainMenu();
            _splash.Show("Đang kết nối máy chủ…");
            var t0 = Time.realtimeSinceStartup;
            AccountService.StartupResult r;
            try { r = await _acc.StartupAsync(); }
            catch (Exception e) { r = new AccountService.StartupResult { Offline = true, Message = e.Message }; Debug.LogWarning("[Account] " + e); }
            if (this == null) return;
            // Hiện logo tối thiểu 0.8 giây cho mượt
            while (Time.realtimeSinceStartup - t0 < 0.8f) await Task.Yield();
            if (this == null || _splash == null) return;   // dừng Play / đổi scene trong lúc chờ → UI đã bị hủy
            if (r.NeedUpdate) { _splash.Hide(); NeedUpdate?.Invoke(); Started = true; return; }
            _splash.Hide();
            if (r.SignedIn) EnterGame();
            else _welcome.Show(r.Offline ? "Chưa kết nối được máy chủ — bé vẫn có thể \"Chơi ngay\"." : r.Message);
            if (r.SignedIn && r.Offline) ToastHub.Show("Đang ngoại tuyến — tiến độ lưu trên máy, tự đồng bộ khi có mạng.", 3f);
            Started = true;
        }

        public void EnterGame()
        {
            HideAll();
            RefreshMenuProfile();
            if (BeforeMenu != null && BeforeMenu()) return;   // Onboarding lần đầu
            _flow.ShowMainMenu();
            Greet();
        }

        public void Greet()
        {
            var p = _acc.Profile;
            if (p != null) ToastHub.Show($"Chào {p.displayName}!", 1.8f);
        }

        /// <summary>Có màn tài khoản đang mở? (GameFlow không xử lý ESC khi đó).</summary>
        public bool AnyVisible => _welcome.Visible || _login.Visible || _register.Visible || _forgot.Visible || _profile.Visible || _privacy.Visible || _splash.Visible;

        void Update()
        {
            if (_acc == null || !InputCompat.KeyDown(KeyCode.Escape) || InputDialog.Visible) return;
            if (_privacy.Visible) _privacy.Hide();
            else if (_forgot.Visible) _forgot.Hide();
            else if (_register.Visible) _register.Hide();
            else if (_login.Visible) { _login.Hide(); if (!_acc.SignedIn) _welcome.Show(); }
            else if (_profile.Visible) _profile.Hide();
        }
    }
}

namespace VeCuChiTay.Account
{
    /// <summary>Test / chụp ảnh tự động: không hiện Onboarding chặn luồng.</summary>
    public static class OnboardingGate
    {
        public static bool Suppressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Suppressed = false;
    }
}
