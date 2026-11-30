using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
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
}
