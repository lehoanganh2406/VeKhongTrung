using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using VeCuChiTay.Account;

namespace VeCuChiTay.Tests
{
    /// <summary>Máy chủ tài khoản GIẢ trong bộ nhớ (PlayMode test, không cần Nakama). Trạng thái tĩnh → sống qua nạp lại scene.</summary>
    public class FakeAccountBackend : IAccountBackend
    {
        public class User { public string id, email, password, name, avatar = "cat", deviceId; public bool guest; }
        public static readonly List<User> Users = new List<User>();
        static readonly Dictionary<string, string> Tokens = new Dictionary<string, string>();
        static int _seq;
        public static bool NetworkDown;
        public static string MinVersion = "0.0.1";

        public static void Reset() { Users.Clear(); Tokens.Clear(); NetworkDown = false; MinVersion = "0.0.1"; }

        public static User AddMember(string email, string password, string name)
        {
            var u = new User { id = "u" + (++_seq), email = email, password = password, name = name };
            Users.Add(u);
            return u;
        }

        public bool SupportsOnline => true;

        static void Net() { if (NetworkDown) throw new AccountException("NETWORK", 0, "down"); }

        static AuthTokens Issue(User u, bool created)
        {
            var t = Guid.NewGuid().ToString("N");
            Tokens[t] = u.id;
            return new AuthTokens { token = t, refreshToken = "r" + t, userId = u.id, username = u.id, created = created,
                expiresAt = AuthTokens.Now + 3600, refreshExpiresAt = AuthTokens.Now + 86400 };
        }

        static User Who(AuthTokens s)
        {
            if (s == null || s.token == null || !Tokens.TryGetValue(s.token, out var id)) throw new AccountException(null, 401, "bad token");
            return Users.First(u => u.id == id);
        }

        public Task<AuthTokens> AuthenticateDeviceAsync(string deviceId)
        {
            Net();
            var u = Users.FirstOrDefault(x => x.deviceId == deviceId);
            bool created = u == null;
            if (created) Users.Add(u = new User { id = "g" + (++_seq), deviceId = deviceId, guest = true, name = "Bé Khách " + _seq });
            return Task.FromResult(Issue(u, created));
        }

        public Task<AuthTokens> AuthenticateEmailAsync(string email, string password, bool create, Dictionary<string, string> vars)
        {
            Net();
            var u = Users.FirstOrDefault(x => x.email == email);
            if (u != null)
            {
                if (u.password != password) throw new AccountException(null, 401, "Invalid credentials.");
                return Task.FromResult(Issue(u, false));
            }
            if (!create) throw new AccountException(null, 404, "User account not found.");
            if (vars == null || !vars.TryGetValue("parent_ok", out var ok) || ok != "true") throw new AccountException("PARENT_CONSENT_REQUIRED", 400, "");
            var name = vars["display_name"];
            if (Users.Any(x => string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase))) throw new AccountException("NAME_TAKEN", 409, "");
            var m = AddMember(email, password, name);
            m.avatar = vars.TryGetValue("avatar", out var a) ? a : "cat";
            return Task.FromResult(Issue(m, true));
        }

        public Task<AuthTokens> AuthenticateGoogleAsync(string t) => throw new AccountException("NOT_AVAILABLE", 0, "");
        public Task<AuthTokens> AuthenticateAppleAsync(string t) => throw new AccountException("NOT_AVAILABLE", 0, "");
        public Task LinkGoogleAsync(AuthTokens s, string t) => throw new AccountException("NOT_AVAILABLE", 0, "");
        public Task LinkAppleAsync(AuthTokens s, string t) => throw new AccountException("NOT_AVAILABLE", 0, "");

        public Task LinkEmailAsync(AuthTokens s, string email, string password, Dictionary<string, string> vars)
        {
            Net();
            var u = Who(s);
            if (Users.Any(x => x.email == email)) throw new AccountException(null, 409, "Email already in use.");
            if (vars == null || !vars.TryGetValue("parent_ok", out var ok) || ok != "true") throw new AccountException("PARENT_CONSENT_REQUIRED", 400, "");
            u.email = email; u.password = password; u.guest = false;
            return Task.CompletedTask;
        }

        public Task<AuthTokens> RefreshAsync(AuthTokens s) { Net(); return Task.FromResult(Issue(Who(s), false)); }

        public Task<string> RpcAsync(AuthTokens s, string id, string json)
        {
            Net();
            var u = Who(s);
            var req = MiniJson.ParseObject(json);
            switch (id)
            {
                case "get_profile": return Task.FromResult(Profile(u));
                case "update_profile":
                    var n = MiniJson.Str(req, "display_name", null);
                    if (n != null)
                    {
                        if (Users.Any(x => x != u && string.Equals(x.name, n, StringComparison.OrdinalIgnoreCase))) throw new AccountException("NAME_TAKEN", 409, "");
                        u.name = n;
                    }
                    var av = MiniJson.Str(req, "avatar", null);
                    if (av != null) u.avatar = av;
                    return Task.FromResult(Profile(u));
                case "change_password":
                    if (MiniJson.Str(req, "old_password") != u.password) throw new AccountException("WRONG_PASSWORD", 403, "");
                    u.password = MiniJson.Str(req, "new_password");
                    return Task.FromResult("{\"ok\":true}");
                case "delete_account":
                    Users.Remove(u);
                    return Task.FromResult("{\"deleted\":true}");
                case "progress_sync":
                    req["version"] = MiniJson.Long(req, "version") + 1;
                    return Task.FromResult(MiniJson.Serialize(new Dictionary<string, object> { ["progress"] = req, ["drawings"] = new Dictionary<string, object>() }));
                default: return Task.FromResult("{}");
            }
        }

        static string Profile(User u) => JsonUtility.ToJson(new PlayerProfile
        {
            userId = u.id, displayName = u.name, avatar = u.avatar, email = u.email ?? "", guest = u.guest, level = 1, nextLevelXp = 50,
        });

        public Task<string> RpcHttpKeyAsync(string id, string json)
        {
            Net();
            return Task.FromResult(id == "app_config" ? "{\"min_version\":\"" + MinVersion + "\",\"latest_version\":\"" + MinVersion + "\"}" : "{\"sent\":true,\"ok\":true}");
        }

        public Task LogoutAsync(AuthTokens s) { if (s?.token != null) Tokens.Remove(s.token); return Task.CompletedTask; }
    }
}
