using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    public class RegisterUI : AccountScreen
    {
        [SerializeField] InputField _name, _email, _password;
        [SerializeField] DwellButton _submit, _privacyCheck;
        [SerializeField] Image _checkBox, _checkTick;
        [SerializeField] Text _modeInfo;
        List<DwellButton> _avatars;
        string _avatar = "cat";
        Texture2D _pendingPhoto;   // ảnh đại diện tải lên — lưu sau khi tạo tài khoản xong (user id mới)
        bool _link, _consent;
        public event Action PrivacyClicked, Done;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Register", "Tạo tài khoản", true, new Vector2(0.15f, 0.03f), new Vector2(0.85f, 0.97f));
            _modeInfo = Info(_content, "ModeInfoText", "Bố mẹ giúp bé tạo tài khoản nhé!", 30);
            _name = FormWidgets.CreateInput(_content, "NameInput", "Tên của bé (3–20 chữ)", InputField.ContentType.Standard, 20);
            Info(_content, "AvatarLabel", "Chọn hình đại diện:", 30, UITheme.TextColor, TextAnchor.MiddleLeft, 50);
            _avatars = AvatarPicker(_content, "AvatarGrid", a => { _avatar = a; _pendingPhoto = null; }, t => _pendingPhoto = t);
            _email = FormWidgets.CreateInput(_content, "EmailInput", "Email của bố mẹ", InputField.ContentType.EmailAddress);
            _password = FormWidgets.CreateInput(_content, "PasswordInput", "Mật khẩu (ít nhất 8 ký tự)", InputField.ContentType.Password);
            BuildConsentRow();
            FormWidgets.CreateLink(_content, "PrivacyLink", "Xem Chính sách quyền riêng tư", () => PrivacyClicked?.Invoke());
            _error = FormWidgets.CreateError(_content);
            _submit = Button(_content, "SubmitButton", "Tạo tài khoản", Submit, KidPalette.Green);
            _nav.Set(Submit, _name, _email, _password);
        }

        /// <summary>
        /// Dòng ĐỒNG Ý của bố mẹ: cả dòng là một nút trắng; bên trái ô vuông — bấm → ô xanh lá + dấu tích trắng (vẽ bằng
        /// IconFactory "check", font không có ký tự ✓). Đây là bước phụ huynh xác nhận (thay câu hỏi phép nhân trước đây).
        /// </summary>
        void BuildConsentRow()
        {
            float h = Mathf.Max(110f, UIMetrics.MinTouch);
            _privacyCheck = UIFactory.CreateButton(_content, "PrivacyCheckButton", "Bố mẹ đồng ý cho bé tạo tài khoản và đã đọc Chính sách quyền riêng tư",
                new Vector2(600, h), ToggleConsent, 30);
            UIFactory.Element(_privacyCheck, -1, h);
            _privacyCheck.NormalColor = Color.white;
            _privacyCheck.HoverScale = 1.02f;
            float box = 72f;
            _checkBox = UIFactory.CreateImage(_privacyCheck.transform, "CheckBox", Color.white, KidArt.Get("CheckBox"));
            _checkBox.raycastTarget = false;
            UIFactory.Layout(_checkBox.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(26f, KidArt.CandyLip * 0.5f), new Vector2(box, box));
            _checkTick = UIFactory.CreateImage(_checkBox.transform, "Tick", Color.white, IconFactory.Get("check"));
            _checkTick.raycastTarget = false;
            UIFactory.Stretch(_checkTick.rectTransform, new Vector2(12, 12), new Vector2(-12, -12));
            foreach (var g in new Graphic[] { _checkBox, _checkTick })
            {
                UIFactory.Untheme(g);
            }
            if (_privacyCheck.Label != null && UIFactory.IsNew(_privacyCheck))
            {
                _privacyCheck.Label.alignment = TextAnchor.MiddleLeft;
                _privacyCheck.Label.rectTransform.offsetMin = new Vector2(26f + box + 22f, _privacyCheck.Label.rectTransform.offsetMin.y);
            }
            SetConsent(false);
        }

        void ToggleConsent() => SetConsent(!_consent);

        /// <summary>Ô "Bố mẹ đồng ý" đã đánh dấu chưa (đặt được — dùng cho ảnh chụp màn hình).</summary>
        public bool Consent { get => _consent; set => SetConsent(value); }

        void SetConsent(bool on)
        {
            _consent = on;
            if (_checkBox != null) _checkBox.color = on ? KidPalette.Green : Color.white;
            if (_checkTick != null) _checkTick.enabled = on;
            if (on) SetError(null);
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
            _pendingPhoto = null;
            SetPhotoIcon(_avatars.Find(b => b.name == "Avatar_" + AvatarPhoto.Id), link ? AvatarPhoto.Get() : null);
            if (link && AvatarPhoto.Has()) SelectAvatar(_avatars, AvatarPhoto.Id);
            SetConsent(false);
            _nav.FocusFirst();
        }

        public void Submit()
        {
            // Kiểm tra ngay trên máy; ô "Bố mẹ đồng ý" đã đánh dấu = phụ huynh xác nhận (không hỏi thêm câu đố)
            string err = AccountValidation.DisplayName(_name.text) ?? AccountValidation.Email(_email.text) ?? AccountValidation.Password(_password.text);
            if (err != null) { SetError(AccountErrors.Of(err)); return; }
            if (!_consent) { SetError("Bố mẹ hãy bấm vào ô vuông \"Bố mẹ đồng ý…\" để đánh dấu tích nhé."); return; }
            if (_link) Run(_submit, () => LinkThenAvatar(), Finish);
            else Run(_submit, () => Acc.RegisterEmailAsync(_email.text, _password.text, _name.text, _avatar), Finish);
        }

        void Finish()
        {
            if (_pendingPhoto != null) AvatarPhoto.Save(_pendingPhoto);   // tài khoản (user id) đã có → lưu ảnh tải lên
            _pendingPhoto = null;
            Done?.Invoke();
        }

        async Task LinkThenAvatar()
        {
            await Acc.LinkEmailAsync(_email.text, _password.text, _name.text);
            if (Acc.Profile != null && Acc.Profile.avatar != _avatar) await Acc.UpdateProfileAsync(null, _avatar);
        }
    }
}
