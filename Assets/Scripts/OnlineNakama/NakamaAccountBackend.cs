#if NAKAMA_SDK
// =====================================================================================================
// Backend TÀI KHOẢN qua Nakama Unity SDK (assembly VeCuChiTay.Online, chỉ biên dịch khi có SDK).
// Đăng ký vào AccountBackendFactory lúc khởi động. Phiên dùng chung với NakamaNetworkService (Thách đấu).
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Nakama;
using UnityEngine;
using UnityEngine.Networking;
using VeCuChiTay.Account;

namespace VeCuChiTay.Online
{
    /// <summary>Client Nakama dùng chung (tạo lại khi cấu hình máy chủ đổi).</summary>
    public static class NakamaShared
    {
        static IClient _client;
        static string _key;

        public static IClient Client
        {
            get
            {
                var c = ServerConfig.Current;
                string key = c + "|" + c.serverKey;
                if (_client == null || _key != key)
                {
                    _client = new Client(c.scheme, c.host, c.port, c.serverKey, UnityWebRequestAdapter.Instance) { Timeout = c.timeoutSeconds };
                    _key = key;
                }
                return _client;
            }
        }

        /// <summary>Phiên Nakama từ phiên tài khoản (null nếu chưa đăng nhập máy chủ).</summary>
        /// <summary>Phiên Nakama từ token tài khoản; token không phải JWT (header.payload.chữ ký) → null thay vì ném lỗi.</summary>
        public static ISession SessionFrom(AuthTokens t)
        {
            if (t == null || t.offline || string.IsNullOrEmpty(t.token) || t.token.Split('.').Length != 3) return null;
            try { return Session.Restore(t.token, t.refreshToken); }
            catch (Exception) { return null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _client = null; _key = null; }
    }

    public class NakamaAccountBackend : IAccountBackend
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => AccountBackendFactory.Factory = () => new NakamaAccountBackend();

        public bool SupportsOnline => true;
        static IClient C => NakamaShared.Client;

        static AuthTokens T(ISession s) => new AuthTokens
        {
            token = s.AuthToken, refreshToken = s.RefreshToken, userId = s.UserId, username = s.Username, created = s.Created,
            expiresAt = s.ExpireTime, refreshExpiresAt = s.RefreshExpireTime,
        };

        /// <summary>Đổi lỗi SDK / mạng thành AccountException (Key từ "KEY: mô tả" của server).</summary>
        /// <summary>Phiên Nakama cho lời gọi; token đã lưu không dùng được (hỏng / không phải JWT) → coi như phiên hết hạn (401).</summary>
        static ISession S(AuthTokens t) =>
            NakamaShared.SessionFrom(t) ?? throw new AccountException("SESSION_EXPIRED", 401, "invalid session token");

        static async Task<R> Wrap<R>(Func<Task<R>> f)
        {
            try { return await f(); }
            catch (ApiResponseException e) { throw new AccountException(AccountErrors.KeyOf(e.Message), (int)e.StatusCode, e.Message); }
            catch (AccountException) { throw; }
            catch (Exception e) { throw new AccountException("NETWORK", 0, e.GetType().Name); }
        }

        static async Task Wrap(Func<Task> f) => await Wrap(async () => { await f(); return true; });

        public Task<AuthTokens> AuthenticateDeviceAsync(string deviceId) => Wrap(async () => T(await C.AuthenticateDeviceAsync(deviceId, null, true)));

        public Task<AuthTokens> AuthenticateEmailAsync(string email, string password, bool create, Dictionary<string, string> vars) =>
            Wrap(async () => T(await C.AuthenticateEmailAsync(email, password, null, create, vars)));

        public Task<AuthTokens> AuthenticateGoogleAsync(string idToken) => Wrap(async () => T(await C.AuthenticateGoogleAsync(idToken, null, true)));
        public Task<AuthTokens> AuthenticateAppleAsync(string token) => Wrap(async () => T(await C.AuthenticateAppleAsync(token, null, true)));
        public Task LinkGoogleAsync(AuthTokens s, string idToken) => Wrap(() => C.LinkGoogleAsync(S(s), idToken));
        public Task LinkAppleAsync(AuthTokens s, string token) => Wrap(() => C.LinkAppleAsync(S(s), token));

        /// <summary>
        /// Liên kết email: SDK không gửi được vars (server cần vars.parent_ok) → gọi REST POST /v2/account/link/email.
        /// </summary>
        public async Task LinkEmailAsync(AuthTokens s, string email, string password, Dictionary<string, string> vars)
        {
            var c = ServerConfig.Current;
            var body = MiniJson.Serialize(new Dictionary<string, object> { ["email"] = email, ["password"] = password, ["vars"] = vars ?? new Dictionary<string, string>() });
            using (var req = new UnityWebRequest($"{c.scheme}://{c.host}:{c.port}/v2/account/link/email", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + s.token);
                req.timeout = c.timeoutSeconds;
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result == UnityWebRequest.Result.ConnectionError) throw new AccountException("NETWORK", 0, req.error);
                if (req.responseCode >= 200 && req.responseCode < 300) return;
                var err = MiniJson.ParseObject(req.downloadHandler.text);
                var msg = MiniJson.Str(err, "message", MiniJson.Str(err, "error"));
                throw new AccountException(AccountErrors.KeyOf(msg) ?? (req.responseCode == 409 ? "EMAIL_EXISTS" : null), (int)req.responseCode, msg);
            }
        }

        public Task<AuthTokens> RefreshAsync(AuthTokens s) => Wrap(async () => T(await C.SessionRefreshAsync(S(s))));

        public Task<string> RpcAsync(AuthTokens s, string id, string json) => Wrap(async () => (await C.RpcAsync(S(s), id, json)).Payload);

        public Task<string> RpcHttpKeyAsync(string id, string json) => Wrap(async () => (await C.RpcAsync(ServerConfig.Current.httpKey, id, json)).Payload);

        public Task LogoutAsync(AuthTokens s) => Wrap(() => C.SessionLogoutAsync(S(s)));
    }
}
#endif
