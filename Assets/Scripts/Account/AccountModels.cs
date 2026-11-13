using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Account
{
    public enum AccountState { Unknown, SignedOut, Guest, Member }

    /// <summary>Phiên đăng nhập (token + refresh token). KHÔNG chứa mật khẩu.</summary>
    [Serializable]
    public class AuthTokens
    {
        public string token;
        public string refreshToken;
        public string userId;
        public string username;
        public bool created;
        public long expiresAt;          // unix giây
        public long refreshExpiresAt;
        public bool offline;            // khách tạo khi mất mạng (chưa có phiên server)

        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public bool IsExpired(long marginSec = 60) => offline || expiresAt <= Now + marginSec;
        public bool RefreshExpired => offline || refreshExpiresAt > 0 && refreshExpiresAt <= Now;
    }

    [Serializable] public class ProfileStats { public int played, won, lost, draw, vsBot; }

    [Serializable]
    public class PlayerProfile
    {
        public string userId;
        public string displayName;
        public string avatar = "cat";
        public string email;
        public bool guest = true;
        public int xp, level = 1, nextLevelXp = 50, rankPoints;
        public ProfileStats stats = new ProfileStats();
        public long createdAt;
    }

    [Serializable]
    public class AppConfig
    {
        public string min_version = "0.0.0";
        public string latest_version = "0.0.0";
        public string store_url_android = "";
        public string store_url_ios = "";
        public string[] avatars;
    }

    /// <summary>Lỗi tài khoản: Key (vd. NAME_TAKEN, NETWORK, UNAUTHORIZED) + mã HTTP.</summary>
    public class AccountException : Exception
    {
        public string Key { get; }
        public int Status { get; }
        public AccountException(string key, int status, string message) : base(message) { Key = key; Status = status; }
        public string Friendly => AccountErrors.Friendly(this);
    }

    /// <summary>Đổi lỗi máy chủ / mạng thành câu tiếng Việt thân thiện (cho trẻ và phụ huynh).</summary>
    public static class AccountErrors
    {
        static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["EMAIL_INVALID"] = "Email chưa đúng, bố mẹ kiểm tra lại giúp bé nhé.",
            ["PASSWORD_SHORT"] = "Mật khẩu cần ít nhất 8 ký tự.",
            ["PASSWORD_LONG"] = "Mật khẩu dài quá.",
            ["NAME_SHORT"] = "Tên cần ít nhất 3 chữ.",
            ["NAME_LONG"] = "Tên dài tối đa 20 chữ.",
            ["NAME_CHARS"] = "Tên chỉ gồm chữ, số và khoảng trắng.",
            ["NAME_PROFANE"] = "Tên này chưa phù hợp, bé chọn tên khác nhé.",
            ["NAME_TAKEN"] = "Tên này có bạn dùng rồi, bé chọn tên khác nhé.",
            ["AVATAR_INVALID"] = "Hình đại diện không hợp lệ.",
            ["PARENT_CONSENT_REQUIRED"] = "Cần bố mẹ đồng ý trước khi tạo tài khoản.",
            ["RATE_LIMITED"] = "Bé thao tác nhanh quá, đợi một chút rồi thử lại nhé.",
            ["WRONG_PASSWORD"] = "Mật khẩu cũ chưa đúng.",
            ["NO_EMAIL"] = "Tài khoản chưa có email.",
            ["CODE_INVALID"] = "Mã chưa đúng, kiểm tra lại email nhé.",
            ["CODE_EXPIRED"] = "Mã đã hết hạn, hãy xin mã mới.",
            ["CODE_LOCKED"] = "Nhập sai nhiều lần quá, hãy xin mã mới.",
            ["CONFIRM_REQUIRED"] = "Cần xác nhận trước khi xóa.",
            ["UNAUTHORIZED"] = "Email hoặc mật khẩu chưa đúng.",
            ["EMAIL_EXISTS"] = "Email này đã có tài khoản. Hãy đăng nhập.",
            ["SESSION_EXPIRED"] = "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.",
            ["NETWORK"] = "Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại nhé.",
            ["TIMEOUT"] = "Máy chủ phản hồi chậm, thử lại sau nhé.",
            ["NOT_AVAILABLE"] = "Tính năng này cần kết nối máy chủ.",
            ["NOT_FOUND"] = "Không tìm thấy tài khoản.",
        };

        public static string Friendly(Exception e)
        {
            if (e is AccountException ae)
            {
                if (ae.Key != null && Text.TryGetValue(ae.Key, out var t)) return t;
                switch (ae.Status)
                {
                    case 401: return Text["UNAUTHORIZED"];
                    case 404: return Text["NOT_FOUND"];
                    case 409: return Text["EMAIL_EXISTS"];
                    case 429: return Text["RATE_LIMITED"];
                    case 0: return Text["NETWORK"];
                }
                return "Có lỗi xảy ra (" + ae.Status + "). Thử lại sau nhé.";
            }
            if (e is TimeoutException || e is OperationCanceledException) return Text["TIMEOUT"];
            return Text["NETWORK"];
        }

        public static string Of(string key) => Text.TryGetValue(key, out var t) ? t : key;

        /// <summary>Tách "KEY: mô tả" từ message của máy chủ.</summary>
        public static string KeyOf(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            int c = message.IndexOf(':');
            string k = c > 0 ? message.Substring(0, c).Trim() : message.Trim();
            return k.Length > 0 && k.Length <= 40 && k.ToUpperInvariant() == k && k.IndexOf(' ') < 0 ? k : null;
        }
    }

    /// <summary>Kiểm tra phía app (trùng luật server) để báo lỗi ngay khi nhập.</summary>
    public static class AccountValidation
    {
        public static string Email(string e)
        {
            e = (e ?? "").Trim();
            int at = e.IndexOf('@');
            if (e.Length < 5 || e.Length > 254 || at < 1 || e.IndexOf(' ') >= 0 || e.LastIndexOf('.') < at + 2 || e.EndsWith(".")) return "EMAIL_INVALID";
            return null;
        }

        public static string Password(string p) => p == null || p.Length < 8 ? "PASSWORD_SHORT" : p.Length > 128 ? "PASSWORD_LONG" : null;

        public static string DisplayName(string n)
        {
            n = (n ?? "").Trim();
            if (n.Length < 3) return "NAME_SHORT";
            if (n.Length > 20) return "NAME_LONG";
            foreach (char c in n)
                if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.')) return "NAME_CHARS";
            return null;
        }

        /// <summary>So phiên bản "1.2.10" với "1.2.9".</summary>
        public static int CompareVersion(string a, string b)
        {
            var pa = (a ?? "0").Split('.'); var pb = (b ?? "0").Split('.');
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                int x = i < pa.Length && int.TryParse(pa[i], out var xa) ? xa : 0;
                int y = i < pb.Length && int.TryParse(pb[i], out var yb) ? yb : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }
    }
}
