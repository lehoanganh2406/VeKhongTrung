using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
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
}
