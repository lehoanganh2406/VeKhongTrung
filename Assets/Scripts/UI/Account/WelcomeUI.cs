using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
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
}
