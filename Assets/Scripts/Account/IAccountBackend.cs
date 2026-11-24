using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Giao tiếp máy chủ tài khoản. Bản thật: NakamaAccountBackend (assembly VeCuChiTay.Online, cần Nakama SDK).
    /// Không có SDK: OfflineAccountBackend (chỉ khách cục bộ). Test: backend giả qua AccountBackendFactory.Override.
    /// Lỗi ném AccountException (Key + Status).
    /// </summary>
    public interface IAccountBackend
    {
        bool SupportsOnline { get; }
        Task<AuthTokens> AuthenticateDeviceAsync(string deviceId);
        Task<AuthTokens> AuthenticateEmailAsync(string email, string password, bool create, Dictionary<string, string> vars);
        Task<AuthTokens> AuthenticateGoogleAsync(string idToken);
        Task<AuthTokens> AuthenticateAppleAsync(string identityToken);
        Task LinkEmailAsync(AuthTokens session, string email, string password, Dictionary<string, string> vars);
        Task LinkGoogleAsync(AuthTokens session, string idToken);
        Task LinkAppleAsync(AuthTokens session, string identityToken);
        Task<AuthTokens> RefreshAsync(AuthTokens session);
        Task<string> RpcAsync(AuthTokens session, string id, string json);
        Task<string> RpcHttpKeyAsync(string id, string json);
        Task LogoutAsync(AuthTokens session);
    }

    public static class AccountBackendFactory
    {
        /// <summary>Assembly Online (Nakama) đăng ký lúc khởi động.</summary>
        public static Func<IAccountBackend> Factory;
        /// <summary>Test PlayMode thay bằng backend giả.</summary>
        public static Func<IAccountBackend> Override;

        public static IAccountBackend Create() => Override?.Invoke() ?? Factory?.Invoke() ?? new OfflineAccountBackend();

        // Project tắt domain reload: backend giả của test không được sống sang lần Play thật kế tiếp
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverride() => Override = null;
    }

    /// <summary>Không có Nakama SDK: chỉ chơi khách cục bộ, mọi thao tác mạng báo NOT_AVAILABLE.</summary>
    public class OfflineAccountBackend : IAccountBackend
    {
        public bool SupportsOnline => false;
        static Task<T> NA<T>() => Task.FromException<T>(new AccountException("NOT_AVAILABLE", 0, "offline"));
        static Task NA() => Task.FromException(new AccountException("NOT_AVAILABLE", 0, "offline"));
        public Task<AuthTokens> AuthenticateDeviceAsync(string deviceId) => NA<AuthTokens>();
        public Task<AuthTokens> AuthenticateEmailAsync(string e, string p, bool c, Dictionary<string, string> v) => NA<AuthTokens>();
        public Task<AuthTokens> AuthenticateGoogleAsync(string t) => NA<AuthTokens>();
        public Task<AuthTokens> AuthenticateAppleAsync(string t) => NA<AuthTokens>();
        public Task LinkEmailAsync(AuthTokens s, string e, string p, Dictionary<string, string> v) => NA();
        public Task LinkGoogleAsync(AuthTokens s, string t) => NA();
        public Task LinkAppleAsync(AuthTokens s, string t) => NA();
        public Task<AuthTokens> RefreshAsync(AuthTokens s) => NA<AuthTokens>();
        public Task<string> RpcAsync(AuthTokens s, string id, string json) => NA<string>();
        public Task<string> RpcHttpKeyAsync(string id, string json) => NA<string>();
        public Task LogoutAsync(AuthTokens s) => Task.CompletedTask;
    }
}
