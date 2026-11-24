using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VeCuChiTay.Account;
using VeCuChiTay.Levels;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Kiểm chứng backend Nakama THẬT trong app (cần stack Docker đang chạy, ServerConfig trỏ 127.0.0.1:7350).
    /// Chỉ chạy khi gọi tên: -testFilter VeCuChiTay.Tests.LiveServerTests
    /// </summary>
    [Explicit, Category("LiveServer")]
    public class LiveServerTests
    {
        static IEnumerator Await(Task t, float timeout = 20f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!t.IsCompleted)
            {
                if (Time.realtimeSinceStartup - t0 > timeout) Assert.Fail("Hết thời gian chờ máy chủ");
                yield return null;
            }
            if (t.IsFaulted) throw t.Exception.InnerException ?? t.Exception;
        }

        [UnityTest]
        public IEnumerator Guest_Link_Profile_Sync_Logout_Login_Delete()
        {
            UiTestUtil.IsolateData();   // không đụng phiên / tiến độ thật trên máy
            DeviceIds.Override = "sim-" + System.Guid.NewGuid();   // khách riêng — không dùng (và xóa) tài khoản khách thật của Editor
            AccountBackendFactory.Override = null;
            SessionStore.Clear();
            yield return UiTestUtil.LoadMain();
            var acc = AccountService.Instance;
            acc.ResetForTests(AccountBackendFactory.Create());
            Assert.AreEqual("NakamaAccountBackend", acc.Backend.GetType().Name, "Phải dùng backend Nakama thật (cần Nakama SDK)");

            var start = acc.StartupAsync();
            yield return Await(start);
            Assert.IsFalse(start.Result.Offline, "Không kết nối được máy chủ — chạy `make up` trước");
            Assert.IsNotNull(acc.Config?.min_version, "app_config (RPC bằng HTTP key) phải trả về");

            yield return Await(acc.PlayAsGuestAsync());
            Assert.AreEqual(AccountState.Guest, acc.State);
            Assert.IsTrue(acc.HasServerSession);
            string uid = acc.Session.userId;

            ProgressData.SaveIfBetter("upper_B", 2);
            yield return Await(ProgressSync.Instance.SyncNowAsync());
            Assert.AreEqual(SyncStatus.Synced, ProgressSync.Instance.Status, "Đồng bộ tiến độ khách");

            string tag = UnityEngine.Random.Range(100000, 999999).ToString();
            string email = $"unity.{tag}@sim.vecuchitay.test";
            yield return Await(acc.LinkEmailAsync(email, "matkhau123", "Bé Unity " + tag.Substring(0, 3)));
            Assert.AreEqual(AccountState.Member, acc.State);
            Assert.AreEqual(uid, acc.Session.userId, "Liên kết giữ nguyên user id");
            Assert.AreEqual(email, acc.Profile.email);

            yield return Await(acc.UpdateProfileAsync(null, "bird"));
            Assert.AreEqual("bird", acc.Profile.avatar);

            var bad = acc.UpdateProfileAsync("vcl", null);
            yield return new WaitUntil(() => bad.IsCompleted);
            Assert.IsTrue(bad.IsFaulted);
            Assert.AreEqual("NAME_PROFANE", (bad.Exception.InnerException as AccountException)?.Key);

            yield return Await(acc.RequestPasswordResetAsync(email));   // RPC bằng HTTP key (POST)

            yield return Await(acc.LogoutAsync());
            Assert.AreEqual(AccountState.SignedOut, acc.State);
            var wrong = acc.LoginEmailAsync(email, "saimatkhau");
            yield return new WaitUntil(() => wrong.IsCompleted);
            Assert.AreEqual(401, (wrong.Exception.InnerException as AccountException)?.Status);
            yield return Await(acc.LoginEmailAsync(email, "matkhau123"));
            Assert.AreEqual(uid, acc.Session.userId);
            yield return Await(ProgressSync.Instance.SyncNowAsync());
            Assert.AreEqual(2, ProgressData.GetStars("upper_B"), "Tiến độ tải về sau khi đăng nhập lại");

            yield return Await(acc.DeleteAccountAsync());
            Assert.AreEqual(AccountState.SignedOut, acc.State);
            var gone = acc.LoginEmailAsync(email, "matkhau123");
            yield return new WaitUntil(() => gone.IsCompleted);
            Assert.IsTrue(gone.IsFaulted, "Tài khoản đã xóa không đăng nhập được");
        }
    }
}
