using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Levels;
using static VeCuChiTay.Tests.UiTestUtil;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode: luồng tài khoản với máy chủ GIẢ (FakeAccountBackend) — khách → liên kết email (giữ tiến độ);
    /// đăng nhập sai mật khẩu; đăng xuất; mở lại app tự đăng nhập. Click giả lập qua EventSystem.
    /// </summary>
    public class AccountFlowTests
    {
        const string W = Ui + "WelcomeScreen/Welcome/Panel/FormScroll/Content/";
        const string L = Ui + "LoginScreen/Login/Panel/FormScroll/Content/";
        const string R = Ui + "RegisterScreen/Register/Panel/FormScroll/Content/";
        const string P = Ui + "ProfileScreen/Profile/Panel/FormScroll/Content/";

        [SetUp]
        public void Fresh() => FakeAccountBackend.Reset();

        static AccountService Acc => AccountService.Instance;

        IEnumerator LoginAs(string email, string password)
        {
            yield return Click(W + "LoginButton");
            Assert.IsTrue(Active(Ui + "LoginScreen/Login"), "Phải mở màn Đăng nhập");
            Type(L + "EmailInput", email);
            Type(L + "PasswordInput", password);
            yield return Click(L + "LoginButton");
            yield return WaitUntil(() => !Find(L + "LoginButton").GetComponent<VeCuChiTay.UI.DwellButton>().Loading, 5f, "Đăng nhập treo");
        }

        [UnityTest]
        public IEnumerator Guest_ThenLinkEmail_KeepsProgress()
        {
            yield return LoadMainAsGuest();
            Assert.AreEqual(AccountState.Guest, Acc.State);
            string guestId = Acc.Session.userId;
            ProgressData.SaveIfBetter("upper_A", 3);

            yield return Click(Ui + "MainMenuScreen/MainMenu/ProfileButton");
            Assert.IsTrue(Active(Ui + "ProfileScreen/Profile"), "Phải mở Hồ sơ");
            yield return Click(P + "LinkAccountButton");
            Assert.IsTrue(Active(Ui + "RegisterScreen/Register"), "Phải mở màn Liên kết");
            Type(R + "NameInput", "Bé Liên Kết");
            Type(R + "EmailInput", "lienket@nha.vn");
            Type(R + "PasswordInput", "matkhau123");
            // Chưa đánh dấu ô "Bố mẹ đồng ý" → báo lỗi, không tạo tài khoản
            yield return Click(R + "SubmitButton");
            Assert.AreEqual(AccountState.Guest, Acc.State, "Chưa tích ô đồng ý không được liên kết");
            var tick = GameObject.Find(R + "PrivacyCheckButton/CheckBox/Tick").GetComponent<UnityEngine.UI.Image>();
            Assert.IsFalse(tick.enabled, "Chưa bấm thì chưa có dấu tích");
            yield return Click(R + "PrivacyCheckButton");
            Assert.IsTrue(tick.enabled, "Bấm vào dòng đồng ý phải hiện dấu tích");
            yield return Click(R + "SubmitButton");
            Assert.IsFalse(VeCuChiTay.UI.InputDialog.Visible, "Không còn hỏi câu đố phụ huynh khi tạo tài khoản");
            yield return WaitUntil(() => Acc.State == AccountState.Member, 5f, "Liên kết email không thành công");
            Assert.AreEqual(guestId, Acc.Session.userId, "Liên kết phải giữ nguyên user id");
            Assert.AreEqual(3, ProgressData.GetStars("upper_A"), "Tiến độ khách phải còn nguyên");
            Assert.AreEqual("lienket@nha.vn", Acc.Profile.email);
            Assert.IsFalse(Active(Ui + "RegisterScreen/Register"));
        }

        [UnityTest]
        public IEnumerator Login_WrongPassword_ShowsFriendlyError()
        {
            FakeAccountBackend.AddMember("be@na.vn", "dungroi123", "Bé Na");
            FreshAccounts();
            yield return LoadMain();
            yield return LoginAs("be@na.vn", "saimatkhau");
            var err = Find(L + "ErrorText").GetComponent<Text>();
            Assert.IsTrue(err.gameObject.activeInHierarchy, "Phải hiện lỗi");
            StringAssert.Contains("chưa đúng", err.text);
            Assert.AreEqual(AccountState.SignedOut, Acc.State);
            Assert.IsTrue(Active(Ui + "LoginScreen/Login"));
        }

        [UnityTest]
        public IEnumerator Logout_ReturnsToWelcome_AndForgetsSession()
        {
            FakeAccountBackend.AddMember("be@bi.vn", "dungroi123", "Bé Bi");
            FreshAccounts();
            yield return LoadMain();
            yield return LoginAs("be@bi.vn", "dungroi123");
            yield return WaitUntil(() => Acc.State == AccountState.Member && Active(Ui + "MainMenuScreen/MainMenu"), 5f, "Không vào menu");
            yield return Click(Ui + "MainMenuScreen/MainMenu/ProfileButton");
            yield return Click(P + "LogoutButton");
            yield return Click(Overlay + "ConfirmDialog/ConfirmRoot/Panel/Buttons/YesButton");
            yield return WaitUntil(() => Acc.State == AccountState.SignedOut && Active(Ui + "WelcomeScreen/Welcome"), 5f, "Đăng xuất không về màn Chào mừng");
            Assert.IsNull(SessionStore.Load(), "Phiên đã lưu phải bị xóa");
        }

        [UnityTest]
        public IEnumerator Relaunch_WithSavedSession_GoesStraightToMenu()
        {
            FakeAccountBackend.AddMember("be@mit.vn", "dungroi123", "Bé Mít");
            FreshAccounts();
            yield return LoadMain();
            yield return LoginAs("be@mit.vn", "dungroi123");
            yield return WaitUntil(() => Acc.State == AccountState.Member, 5f, "Đăng nhập thất bại");
            string uid = Acc.Session.userId;

            // "Tắt app": quên phiên trong bộ nhớ, giữ file phiên mã hóa → mở lại
            FreshAccounts(clearStore: false);
            yield return LoadMain();
            yield return WaitUntil(() => Acc.State == AccountState.Member, 5f, "Không tự đăng nhập lại");
            Assert.AreEqual(uid, Acc.Session.userId);
            Assert.IsFalse(Active(Ui + "WelcomeScreen/Welcome"), "Có phiên hợp lệ thì không hiện màn Chào mừng");
            Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"));
            Assert.AreEqual("Bé Mít", Acc.Profile.displayName);
        }
    
        [UnityTest]
        public IEnumerator FirstLaunch_ShowsOnboarding_SkipThenNeverAgain()
        {
            FreshAccounts();
            OnboardingGate.Suppressed = false;
            VeCuChiTay.Core.GameSettings.Current.onboardingDone = false;
            yield return LoadMain();
            yield return Click(W + "PlayGuestButton");
            yield return WaitUntil(() => Active(Ui + "OnboardingScreen/Onboarding"), 5f, "Lần đầu phải hiện hướng dẫn");
            yield return Click(Ui + "OnboardingScreen/Onboarding/Panel/Buttons/NextButton");
            StringAssert.Contains("2 / 3", Find(Ui + "OnboardingScreen/Onboarding/Panel/PageText").GetComponent<Text>().text);
            yield return Click(Ui + "OnboardingScreen/Onboarding/Panel/Buttons/SkipButton");
            Assert.IsFalse(Active(Ui + "OnboardingScreen/Onboarding"));
            Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"), "Bỏ qua → menu chính");
            // Mở lại app: không hiện nữa
            FreshAccounts(clearStore: false);
            OnboardingGate.Suppressed = false;
            yield return LoadMain();
            Assert.IsFalse(Active(Ui + "OnboardingScreen/Onboarding"), "Đã xem rồi thì không hiện lại");
            OnboardingGate.Suppressed = true;
        }

        [UnityTest]
        public IEnumerator AppOlderThanMinVersion_ShowsUpdateRequired()
        {
            FakeAccountBackend.MinVersion = "99.0.0";
            FreshAccounts();
            yield return LoadMain();
            Assert.IsTrue(Active(Ui + "UpdateRequiredScreen/UpdateRequired"), "App cũ hơn min_version phải hiện màn Cần cập nhật");
            Assert.IsFalse(Active(Ui + "WelcomeScreen/Welcome"));
            StringAssert.Contains("99.0.0", Find(Ui + "UpdateRequiredScreen/UpdateRequired/Panel/DetailText").GetComponent<Text>().text);
        }
}
}
