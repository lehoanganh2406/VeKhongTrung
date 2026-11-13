using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;
using VeCuChiTay.ThreeD;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Dịch vụ TÀI KHOẢN (sống xuyên scene, GameBootstrap tạo):
    /// - Phiên: khôi phục từ SessionStore lúc mở app, tự làm mới token khi sắp hết hạn; refresh token cũng hết hạn →
    ///   SessionExpired (app đưa về màn Đăng nhập kèm thông báo).
    /// - Khách (device id) → Liên kết email giữ nguyên tiến độ; Email (đăng ký có cổng phụ huynh) ; Google/Apple (#if).
    /// - Offline-first: "Chơi ngay" khi mất mạng → khách cục bộ; có mạng lại thì tự đăng nhập khách bằng device id.
    /// - Không lưu mật khẩu ở bất kỳ đâu.
    /// </summary>
    public class AccountService : MonoBehaviour
    {
        public static AccountService Instance { get; private set; }

        public AccountState State { get; private set; } = AccountState.Unknown;
        public PlayerProfile Profile { get; private set; }
        public AuthTokens Session { get; private set; }
        public AppConfig Config { get; private set; }
        public IAccountBackend Backend { get; private set; }
        /// <summary>Lần gọi máy chủ gần nhất thành công?</summary>
        public bool Online { get; private set; }
        public bool IsGuest => State == AccountState.Guest;
        public bool IsMember => State == AccountState.Member;
        public bool SignedIn => State == AccountState.Guest || State == AccountState.Member;
        public bool HasServerSession => Session != null && !Session.offline;

        public event Action StateChanged;
        public event Action ProfileChanged;
        /// <summary>Phiên hết hạn hẳn (không làm mới được) — tham số: câu thông báo.</summary>
        public event Action<string> SessionExpired;

        public static string AppVersion => Application.version;

        public void Init(IAccountBackend backend)
        {
            Instance = this;
            Backend = backend ?? new OfflineAccountBackend();
        }

        /// <summary>Test PlayMode: thay backend + xóa phiên.</summary>
        public void ResetForTests(IAccountBackend backend)
        {
            Backend = backend;
            Session = null;
            Profile = null;
            SetState(AccountState.Unknown);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void SetState(AccountState s)
        {
            State = s;
            StateChanged?.Invoke();
        }

        void SetProfile(PlayerProfile p)
        {
            Profile = p;
            if (p != null && !string.IsNullOrEmpty(p.displayName) && GameSettings.Current.playerName != p.displayName)
            {
                GameSettings.Current.playerName = p.displayName;   // Thách đấu hiển thị tên tài khoản
                GameSettings.Current.Save();
            }
            ProfileChanged?.Invoke();
        }

        // ------------------------------------------------------------------ khởi động

        public class StartupResult
        {
            public bool SignedIn;
            public bool NeedUpdate;
            public bool Offline;
            public string Message;
        }

        /// <summary>Splash: kiểm tra kết nối + phiên bản, khôi phục phiên đăng nhập.</summary>
        public async Task<StartupResult> StartupAsync()
        {
            var r = new StartupResult();
            // 1) Cấu hình + phiên bản tối thiểu
            try
            {
                var json = await WithTimeout(Backend.RpcHttpKeyAsync("app_config", "{}"));
                Config = JsonUtility.FromJson<AppConfig>(json);
                Online = true;
                if (Config != null && AccountValidation.CompareVersion(AppVersion, Config.min_version) < 0) { r.NeedUpdate = true; return r; }
            }
            catch (Exception) { Online = false; r.Offline = true; }

            // 2) Phiên đã lưu
            var saved = SessionStore.Load();
            if (saved == null) { SetState(AccountState.SignedOut); return r; }
            Session = saved;
            var cached = LoadCachedProfile();
            if (saved.offline)
            {
                SetProfile(cached ?? OfflineGuestProfile());
                SetState(AccountState.Guest);
                r.SignedIn = true;
                if (Online) _ = UpgradeOfflineGuestAsync();
                return r;
            }
            if (!Online)
            {
                // Mất mạng: vẫn vào bằng phiên + hồ sơ đã lưu (offline-first)
                SetProfile(cached ?? OfflineGuestProfile());
                SetState(cached != null && !cached.guest ? AccountState.Member : AccountState.Guest);
                r.SignedIn = true;
                return r;
            }
            try
            {
                await EnsureFreshAsync();
                await RefreshProfileAsync();
                SetState(Profile.guest ? AccountState.Guest : AccountState.Member);
                r.SignedIn = true;
            }
            catch (AccountException e) when (e.Key == "SESSION_EXPIRED" || e.Status == 401)
            {
                Forget();
                r.Message = AccountErrors.Of("SESSION_EXPIRED");
            }
            catch (Exception)
            {
                SetProfile(cached ?? OfflineGuestProfile());
                SetState(cached != null && !cached.guest ? AccountState.Member : AccountState.Guest);
                r.SignedIn = true;
                r.Offline = true;
            }
            return r;
        }

        static async Task<T> WithTimeout<T>(Task<T> t, int seconds = 6)
        {
            var done = await Task.WhenAny(t, Task.Delay(seconds * 1000));
            if (done != t) throw new TimeoutException();
            return await t;
        }

        // ------------------------------------------------------------------ đăng nhập / đăng ký

        /// <summary>"Chơi ngay": khách theo device id; mất mạng → khách cục bộ, đồng bộ sau.</summary>
        public async Task PlayAsGuestAsync()
        {
            try
            {
                await Adopt(await Backend.AuthenticateDeviceAsync(DeviceIds.Get()));
            }
            catch (Exception e) when (IsNetwork(e))
            {
                Session = new AuthTokens { offline = true, userId = "local-" + DeviceIds.Get() };
                SessionStore.Save(Session);
                SetProfile(LoadCachedProfile() ?? OfflineGuestProfile());
                SetState(AccountState.Guest);
            }
        }

        /// <summary>Khách cục bộ → khách trên server khi có mạng lại (cùng device id → cùng tài khoản).</summary>
        public async Task<bool> UpgradeOfflineGuestAsync()
        {
            if (Session == null || !Session.offline) return HasServerSession;
            try
            {
                await Adopt(await Backend.AuthenticateDeviceAsync(DeviceIds.Get()));
                return true;
            }
            catch (Exception) { return false; }
        }

        public async Task LoginEmailAsync(string email, string password)
        {
            Check(AccountValidation.Email(email));
            if (string.IsNullOrEmpty(password)) throw new AccountException("UNAUTHORIZED", 401, "empty");
            await Adopt(await Backend.AuthenticateEmailAsync(email.Trim().ToLowerInvariant(), password, false, null));
        }

        /// <summary>Đăng ký email (đã qua cổng phụ huynh trong app).</summary>
        public async Task RegisterEmailAsync(string email, string password, string displayName, string avatar)
        {
            Check(AccountValidation.Email(email));
            Check(AccountValidation.Password(password));
            Check(AccountValidation.DisplayName(displayName));
            var vars = new Dictionary<string, string> { ["display_name"] = displayName.Trim(), ["avatar"] = avatar ?? "cat", ["parent_ok"] = "true" };
            await Adopt(await Backend.AuthenticateEmailAsync(email.Trim().ToLowerInvariant(), password, true, vars));
        }

        /// <summary>Khách nâng cấp thành tài khoản email — giữ nguyên tiến độ (cùng user id).</summary>
        public async Task LinkEmailAsync(string email, string password, string displayName = null)
        {
            Check(AccountValidation.Email(email));
            Check(AccountValidation.Password(password));
            if (!string.IsNullOrEmpty(displayName)) Check(AccountValidation.DisplayName(displayName));
            if (!HasServerSession && !await UpgradeOfflineGuestAsync()) throw new AccountException("NETWORK", 0, "offline");
            await EnsureFreshAsync();
            await Backend.LinkEmailAsync(Session, email.Trim().ToLowerInvariant(), password, new Dictionary<string, string> { ["parent_ok"] = "true" });
            if (!string.IsNullOrEmpty(displayName) && Profile != null && displayName.Trim() != Profile.displayName)
                await UpdateProfileAsync(displayName.Trim(), null);
            await RefreshProfileAsync();
            SetState(AccountState.Member);
        }

        public async Task SignInGoogleAsync(string idToken, bool link)
        {
            if (link && HasServerSession) { await EnsureFreshAsync(); await Backend.LinkGoogleAsync(Session, idToken); await RefreshProfileAsync(); SetState(AccountState.Member); }
            else await Adopt(await Backend.AuthenticateGoogleAsync(idToken));
        }

        public async Task SignInAppleAsync(string identityToken, bool link)
        {
            if (link && HasServerSession) { await EnsureFreshAsync(); await Backend.LinkAppleAsync(Session, identityToken); await RefreshProfileAsync(); SetState(AccountState.Member); }
            else await Adopt(await Backend.AuthenticateAppleAsync(identityToken));
        }

        async Task Adopt(AuthTokens t)
        {
            bool sameUser = Session != null && Session.userId == t.userId;
            Session = t;
            SessionStore.Save(t);
            Online = true;
            if (!sameUser && Profile != null && Profile.userId != null && Profile.userId != t.userId && !Profile.userId.StartsWith("local-"))
                ClearLocalData();   // đổi sang tài khoản khác → không trộn tiến độ
            await RefreshProfileAsync();
            SetState(Profile != null && !Profile.guest ? AccountState.Member : AccountState.Guest);
        }

        // ------------------------------------------------------------------ mật khẩu

        public Task RequestPasswordResetAsync(string email)
        {
            Check(AccountValidation.Email(email));
            return Backend.RpcHttpKeyAsync("password_reset_request", MiniJson.Serialize(new Dictionary<string, object> { ["email"] = email.Trim() }));
        }

        public Task ConfirmPasswordResetAsync(string email, string code, string newPassword)
        {
            Check(AccountValidation.Email(email));
            Check(AccountValidation.Password(newPassword));
            return Backend.RpcHttpKeyAsync("password_reset_confirm", MiniJson.Serialize(new Dictionary<string, object>
                { ["email"] = email.Trim(), ["code"] = (code ?? "").Trim(), ["new_password"] = newPassword }));
        }

        public async Task ChangePasswordAsync(string oldPassword, string newPassword)
        {
            Check(AccountValidation.Password(newPassword));
            await CallAsync("change_password", MiniJson.Serialize(new Dictionary<string, object> { ["old_password"] = oldPassword ?? "", ["new_password"] = newPassword }));
        }

        // ------------------------------------------------------------------ hồ sơ

        public async Task<PlayerProfile> RefreshProfileAsync()
        {
            var json = await CallAsync("get_profile", "{}");
            var p = JsonUtility.FromJson<PlayerProfile>(json);
            SaveCachedProfile(p);
            SetProfile(p);
            return p;
        }

        public async Task UpdateProfileAsync(string displayName, string avatar)
        {
            var body = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(displayName)) { Check(AccountValidation.DisplayName(displayName)); body["display_name"] = displayName.Trim(); }
            if (!string.IsNullOrEmpty(avatar)) body["avatar"] = avatar;
            var p = JsonUtility.FromJson<PlayerProfile>(await CallAsync("update_profile", MiniJson.Serialize(body)));
            SaveCachedProfile(p);
            SetProfile(p);
        }

        // ------------------------------------------------------------------ đăng xuất / xóa

        public async Task LogoutAsync()
        {
            if (HasServerSession) { try { await Backend.LogoutAsync(Session); } catch (Exception) { } }
            Forget();
            ClearLocalData();
        }

        /// <summary>Xóa tài khoản (bước xác nhận 2 lần do giao diện đảm nhiệm).</summary>
        public async Task DeleteAccountAsync()
        {
            await CallAsync("delete_account", "{\"confirm\":\"XOA\"}");
            Forget();
            ClearLocalData();
        }

        void Forget()
        {
            Session = null;
            SessionStore.Clear();
            PlayerPrefs.DeleteKey(ProfileCacheKey);
            Profile = null;
            SetState(AccountState.SignedOut);
            ProfileChanged?.Invoke();
        }

        /// <summary>Tiến độ + bộ sưu tập cục bộ thuộc về tài khoản đang đăng nhập → xóa khi đăng xuất / đổi tài khoản.</summary>
        static void ClearLocalData()
        {
            ProgressData.ResetAll();
            CollectionStore.ClearLocal();
        }

        // ------------------------------------------------------------------ gọi RPC có tự làm mới phiên

        /// <summary>Token sắp hết hạn → làm mới; refresh token hết hạn / bị từ chối → SessionExpired.</summary>
        public async Task EnsureFreshAsync()
        {
            if (Session == null) throw new AccountException("SESSION_EXPIRED", 401, "no session");
            if (Session.offline) throw new AccountException("NETWORK", 0, "offline guest");
            if (!Session.IsExpired()) return;
            var used = Session;
            if (used.RefreshExpired) { Expire(used); throw new AccountException("SESSION_EXPIRED", 401, "refresh expired"); }
            try
            {
                var t = await Backend.RefreshAsync(used);
                if (!ReferenceEquals(Session, used)) return;   // đã đăng nhập/đăng xuất trong lúc chờ
                Session = t;
                SessionStore.Save(t);
            }
            catch (AccountException e) when (e.Status == 401)
            {
                Expire(used);
                throw new AccountException("SESSION_EXPIRED", 401, "refresh rejected");
            }
        }

        /// <summary>Phiên `used` bị từ chối hẳn. Chỉ đăng xuất nếu đó vẫn là phiên hiện tại (tránh race: một lượt đồng bộ
        /// của phiên cũ trả lỗi sau khi người dùng đã đăng nhập lại / đổi tài khoản).</summary>
        void Expire(AuthTokens used)
        {
            if (!ReferenceEquals(Session, used)) return;
            Forget();
            SessionExpired?.Invoke(AccountErrors.Of("SESSION_EXPIRED"));
        }

        public async Task<string> CallAsync(string rpc, string json)
        {
            await EnsureFreshAsync();
            var used = Session;
            try
            {
                var r = await Backend.RpcAsync(used, rpc, json);
                Online = true;
                return r;
            }
            catch (AccountException e) when (e.Status == 401 && e.Key == null)
            {
                Expire(used);
                throw new AccountException("SESSION_EXPIRED", 401, "unauthorized");
            }
            catch (Exception e) when (IsNetwork(e)) { Online = false; throw; }
        }

        static bool IsNetwork(Exception e) => e is AccountException a ? a.Status == 0 : (e is TimeoutException || e is OperationCanceledException || e.GetType().Name.Contains("Http"));

        static void Check(string key)
        {
            if (key != null) throw new AccountException(key, 400, key);
        }

        // ------------------------------------------------------------------ hồ sơ lưu đệm (chơi offline)

        const string ProfileCacheKey = "airdraw_profile_cache";

        static void SaveCachedProfile(PlayerProfile p)
        {
            if (p == null) return;
            PlayerPrefs.SetString(ProfileCacheKey, JsonUtility.ToJson(p));
            PlayerPrefs.Save();
        }

        static PlayerProfile LoadCachedProfile()
        {
            var s = PlayerPrefs.GetString(ProfileCacheKey, "");
            if (string.IsNullOrEmpty(s)) return null;
            try { return JsonUtility.FromJson<PlayerProfile>(s); } catch (Exception) { return null; }
        }

        static PlayerProfile OfflineGuestProfile() => new PlayerProfile
        {
            userId = "local-" + DeviceIds.Get(), guest = true, avatar = "cat",
            displayName = string.IsNullOrEmpty(GameSettings.Current.playerName) ? "Bé" : GameSettings.Current.playerName,
        };
    }
}
