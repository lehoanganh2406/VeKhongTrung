using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hồ sơ: avatar, tên (sửa), cấp độ + thanh XP, thống kê trận, trạng thái tài khoản; khách → "Liên kết tài khoản";
    /// thành viên → đổi mật khẩu; Đăng xuất; Xóa tài khoản (xác nhận 2 bước: hộp thoại + gõ "XOA").
    /// Kiểu trẻ em: avatar con vật trong vòng tròn kẹo, thanh XP viên kẹo, thống kê là các Ô BIỂU TƯỢNG (trận, thắng, hòa,
    /// đấu bot, huy hiệu cấp) — ít chữ, số to.
    /// </summary>
    public class ProfileUI : AccountScreen
    {
        [SerializeField] Image _avatarImage, _xpFill;
        [SerializeField] InputField _name, _oldPassword, _newPassword;
        [SerializeField] Text _levelText, _statsText, _accountText, _syncText;
        [SerializeField] DwellButton _saveName, _link, _changePasswordToggle, _changePassword, _logout, _delete;
        [SerializeField] RectTransform _passwordSection;
        [SerializeField] Text[] _statValues = new Text[5];
        List<DwellButton> _avatars;
        public event Action LinkClicked, PrivacyClicked, SignedOut;

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Profile", "Hồ sơ của bé", true, new Vector2(0.14f, 0.03f), new Vector2(0.86f, 0.97f));
            // Avatar + tên
            var head = UIFactory.CreateRect(_content, "Header");
            UIFactory.Row(head, 24f, TextAnchor.MiddleLeft);
            UIFactory.Element(head, -1, 170f);
            var circle = UIFactory.CreateImage(head, "AvatarBackground", KidPalette.Blue, KidArt.Get("CandyCircle"));
            if (UIFactory.IsNew(circle)) circle.preserveAspect = true;
            UIFactory.Element(circle, 170f, 170f);
            _avatarImage = UIFactory.CreateImage(circle.transform, "AvatarImage", Color.white, AvatarIcons.Get("cat"));
            if (UIFactory.IsNew(_avatarImage)) _avatarImage.preserveAspect = true;
            UIFactory.Untheme(_avatarImage);
            UIFactory.Stretch(_avatarImage.rectTransform, new Vector2(16, 22), new Vector2(-16, -10));
            var col = UIFactory.CreateRect(head, "NameColumn");
            var v = UIFactory.GetOrAdd<VerticalLayoutGroup>(col.gameObject);
            if (UIFactory.IsNew(col)) { v.spacing = 10; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false; }
            UIFactory.Element(col, 600f, 160f, 1f);
            _name = FormWidgets.CreateInput(col, "NameInput", "Tên của bé", InputField.ContentType.Standard, 20, 80f);
            _levelText = Info(col, "LevelText", "Cấp 1", 34, UITheme.TextColor, TextAnchor.MiddleLeft, 40);
            var bar = UIFactory.CreateImage(col, "XpBar", KidPalette.Hex("#E7EEF6"), KidArt.Get("Pill"));
            if (UIFactory.IsNew(bar)) { bar.type = Image.Type.Sliced; bar.pixelsPerUnitMultiplier = 2.4f; }
            UIFactory.Element(bar, -1, 26f);
            _xpFill = UIFactory.CreateImage(bar.transform, "XpFill", KidPalette.Green, KidArt.Get("Pill"));
            if (UIFactory.IsNew(_xpFill)) { _xpFill.type = Image.Type.Sliced; _xpFill.pixelsPerUnitMultiplier = 2.4f; }
            UIFactory.Anchors(_xpFill.rectTransform, Vector2.zero, new Vector2(0.3f, 1f), Vector2.zero, Vector2.zero);
            _saveName = Button(_content, "SaveNameButton", "Lưu tên", SaveName, KidPalette.Blue, Mathf.Max(90f, UIMetrics.MinTouch));

            Info(_content, "AvatarLabel", "Đổi hình đại diện:", 30, UITheme.TextColor, TextAnchor.MiddleLeft, 50);
            _avatars = AvatarPicker(_content, "AvatarGrid", PickAvatar, PickPhoto);
            BuildStatTiles();
            _statsText = Info(_content, "StatsText", "", 26, UITheme.TextDim, TextAnchor.MiddleLeft, 40);
            _accountText = Info(_content, "AccountText", "", 30, UITheme.TextDim, TextAnchor.MiddleLeft, 70);
            _syncText = Info(_content, "SyncText", "", 26, UITheme.TextDim, TextAnchor.MiddleLeft, 50);
            _error = FormWidgets.CreateError(_content);

            _link = Button(_content, "LinkAccountButton", "Liên kết tài khoản (giữ tiến độ)", () => LinkClicked?.Invoke(), KidPalette.Green);
            _changePasswordToggle = Button(_content, "ChangePasswordToggleButton", "Đổi mật khẩu", () =>
                _passwordSection.gameObject.SetActive(!_passwordSection.gameObject.activeSelf));
            _passwordSection = UIFactory.CreateRect(_content, "PasswordSection");
            var pv = UIFactory.GetOrAdd<VerticalLayoutGroup>(_passwordSection.gameObject);
            if (UIFactory.IsNew(_passwordSection)) { pv.spacing = 16; pv.childControlWidth = pv.childControlHeight = true; pv.childForceExpandWidth = true; pv.childForceExpandHeight = false; }
            UIFactory.GetOrAdd<ContentSizeFitter>(_passwordSection.gameObject).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _oldPassword = FormWidgets.CreateInput(_passwordSection, "OldPasswordInput", "Mật khẩu hiện tại", InputField.ContentType.Password);
            _newPassword = FormWidgets.CreateInput(_passwordSection, "NewPasswordInput", "Mật khẩu mới (ít nhất 8 ký tự)", InputField.ContentType.Password);
            _changePassword = Button(_passwordSection, "ConfirmChangePasswordButton", "Lưu mật khẩu mới", ChangePassword, KidPalette.Blue);
            _passwordSection.gameObject.SetActive(false);
            _logout = Button(_content, "LogoutButton", "Đăng xuất", Logout);
            FormWidgets.CreateLink(_content, "PrivacyLink", "Chính sách quyền riêng tư", () => PrivacyClicked?.Invoke());
            _delete = Button(_content, "DeleteAccountButton", "Xóa tài khoản", DeleteAccount, KidPalette.TryAgain);
            _nav.Set(ChangePassword, _oldPassword, _newPassword);
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            if (Acc != null && Acc.HasServerSession) _ = RefreshFromServer();
        }

        async System.Threading.Tasks.Task RefreshFromServer()
        {
            try { await Acc.RefreshProfileAsync(); Refresh(); } catch (Exception) { /* offline: hiện hồ sơ đã lưu */ }
        }

        public void Refresh()
        {
            var acc = Acc;
            var p = acc != null ? acc.Profile : null;
            if (p == null) return;
            _name.text = p.displayName;
            _avatarImage.sprite = AvatarIcons.Current(p);
            _avatarImage.transform.parent.GetComponent<Image>().color = AvatarIcons.CurrentColor(p);
            var photo = AvatarPhoto.Get(p.userId);
            SetPhotoIcon(_avatars.Find(b => b.name == "Avatar_" + AvatarPhoto.Id), photo);
            SelectAvatar(_avatars, photo != null ? AvatarPhoto.Id : p.avatar);
            int lvXp = 50 * (p.level - 1) * (p.level - 1), next = Math.Max(lvXp + 1, p.nextLevelXp);
            _levelText.text = $"Cấp {p.level}   ·   {p.xp} XP   ·   Điểm hạng {p.rankPoints}";
            _xpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((p.xp - lvXp) / (float)(next - lvXp)), 1f);
            var st = p.stats ?? new ProfileStats();
            // Ô biểu tượng: số to (không dùng chữ "Thua" với trẻ)
            int[] vals = { st.played, st.won, st.draw, st.vsBot, p.level };
            for (int i = 0; i < _statValues.Length && i < vals.Length; i++)
                if (_statValues[i] != null) _statValues[i].text = vals[i].ToString();
            _statsText.text = $"Đã chơi {st.played} trận Thách đấu";
            bool guest = acc.IsGuest;
            _accountText.text = guest ? (acc.HasServerSession ? "Tài khoản khách — tiến độ chỉ ở máy này." : "Khách ngoại tuyến — sẽ đồng bộ khi có mạng.")
                                      : "Tài khoản: " + p.email;
            var sync = ProgressSync.Instance;
            _syncText.text = sync == null ? "" : SyncBadge.Describe(sync.Status);
            _link.gameObject.SetActive(guest);
            _changePasswordToggle.gameObject.SetActive(!guest && !string.IsNullOrEmpty(p.email));
            _delete.gameObject.SetActive(acc.HasServerSession);
            _saveName.Interactable = acc.HasServerSession;
        }

        static readonly (string id, string icon, string label, int color)[] Stats =
        {
            ("Played", "duel", "Trận", 1), ("Won", "trophy", "Thắng", 3), ("Draw", "star", "Hòa", 4),
            ("VsBot", "ai", "Đấu bot", 5), ("Badge", "gift", "Huy hiệu", 0),
        };

        /// <summary>Hàng 5 ô: biểu tượng tròn màu + số to + 1 từ.</summary>
        void BuildStatTiles()
        {
            var row = UIFactory.CreateRect(_content, "StatTiles");
            UIFactory.Row(row, 18f);
            UIFactory.Element(row, -1, 200f);
            for (int i = 0; i < Stats.Length; i++)
            {
                var s = Stats[i];
                var tile = UIFactory.CreateCard(row, "Stat_" + s.id, KidPalette.Bright[s.color]);
                UIFactory.Element(tile, 190f, 200f);
                if (UIFactory.IsNew(tile)) KidUI.PlayfulTilt(tile.transform, i + 1);
                var badge = UIFactory.CreateImage(tile.transform, "Icon", KidPalette.Bright[s.color], KidArt.Get("CandyCircle"));
                if (UIFactory.IsNew(badge)) badge.preserveAspect = true;
                UIFactory.Anchors(badge.rectTransform, new Vector2(0.06f, 0.42f), new Vector2(0.46f, 0.9f), Vector2.zero, Vector2.zero);
                var glyph = UIFactory.CreateImage(badge.transform, "Glyph", Color.white, IconFactory.Get(s.icon));
                if (UIFactory.IsNew(glyph)) glyph.preserveAspect = true;
                UIFactory.Anchors(glyph.rectTransform, new Vector2(0.22f, 0.26f), new Vector2(0.78f, 0.8f), Vector2.zero, Vector2.zero);
                UIFactory.Untheme(glyph);
                if (KidPalette.NeedsDarkText(KidPalette.Bright[s.color])) glyph.color = KidPalette.Ink;
                _statValues[i] = UIFactory.CreateText(tile.transform, "Value", "0", 56, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Anchors(_statValues[i].rectTransform, new Vector2(0.46f, 0.42f), new Vector2(0.96f, 0.92f), Vector2.zero, Vector2.zero);
                var label = UIFactory.CreateText(tile.transform, "Label", s.label, 28, UITheme.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Anchors(label.rectTransform, new Vector2(0.04f, 0.1f), new Vector2(0.96f, 0.4f), Vector2.zero, Vector2.zero);
            }
        }

        void SaveName() => Run(_saveName, () => Acc.UpdateProfileAsync(_name.text, null), () => { Refresh(); ToastHub.Show("Đã lưu tên!"); });

        /// <summary>Chọn con vật: bỏ ảnh tự tải lên (nếu có) + lưu con vật lên máy chủ.</summary>
        void PickAvatar(string a)
        {
            if (Acc == null) return;
            bool hadPhoto = AvatarPhoto.Has();
            AvatarPhoto.Clear();
            if (Acc.Profile != null && Acc.Profile.avatar == a) { Refresh(); if (hadPhoto) ToastHub.Show("Đã đổi hình đại diện!"); return; }
            if (!Acc.HasServerSession) { Refresh(); SetError(AccountErrors.Of("NOT_AVAILABLE")); return; }
            Run(null, () => Acc.UpdateProfileAsync(null, a), Refresh);
        }

        /// <summary>Ảnh từ thư viện máy → lưu trên máy theo tài khoản (máy chủ vẫn giữ con vật cho đối thủ thấy).</summary>
        void PickPhoto(Texture2D circle)
        {
            if (AvatarPhoto.Save(circle)) { Refresh(); ToastHub.Show("Đã đổi hình đại diện!"); }
            else SetError("Không lưu được ảnh — bé thử lại nhé.");
        }

        void ChangePassword() => Run(_changePassword, () => Acc.ChangePasswordAsync(_oldPassword.text, _newPassword.text), () =>
        {
            _oldPassword.text = _newPassword.text = "";
            _passwordSection.gameObject.SetActive(false);
            ToastHub.Show("Đã đổi mật khẩu!");
        });

        void Logout()
        {
            string msg = Acc.IsGuest ? "Đăng xuất tài khoản KHÁCH sẽ mất tiến độ trên máy này (chưa liên kết email).\nVẫn đăng xuất?"
                                     : "Đăng xuất khỏi tài khoản? Tiến độ đã được lưu trên máy chủ.";
            ConfirmDialog.Show(msg, () => Run(_logout, () => Acc.LogoutAsync(), () => SignedOut?.Invoke()));
        }

        /// <summary>Xóa tài khoản — xác nhận 2 bước: hộp thoại đồng ý → gõ chữ XOA.</summary>
        void DeleteAccount()
        {
            ConfirmDialog.Show("XÓA TÀI KHOẢN?\nHồ sơ, tiến độ, bức vẽ, lịch sử trận sẽ bị xóa VĨNH VIỄN.", () =>
                InputDialog.ShowPrompt("Để chắc chắn, hãy gõ chữ XOA rồi bấm Đồng ý.", "XOA", "XOA", () =>
                    Run(_delete, () => Acc.DeleteAccountAsync(), () => { ToastHub.Show("Đã xóa tài khoản."); SignedOut?.Invoke(); })));
        }
    }

    /// <summary>Thông báo dùng chung (toast) — GameScene đặt Target.</summary>
    public static class ToastHub
    {
        public static ToastUI Target;
        public static void Show(string message, float seconds = 2f, Color? color = null)
        {
            if (Target != null) Target.Show(message, seconds, color);
            else Debug.Log("[Toast] " + message);
        }
    }
}
