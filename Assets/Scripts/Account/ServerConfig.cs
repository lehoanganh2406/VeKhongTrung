using System;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Địa chỉ + khóa máy chủ. Bản RELEASE đọc từ file cấu hình build Assets/Resources/ServerConfig.json (không có ô
    /// nhập trong app). Bản DEVELOPMENT (Editor hoặc Development Build) cho phép đổi host:port trong Cài đặt.
    /// serverKey phải trùng NAKAMA_SERVER_KEY, httpKey trùng NAKAMA_HTTP_KEY trong server/.env.
    /// </summary>
    [Serializable]
    public class ServerConfig
    {
        public string scheme = "http";
        public string host = "127.0.0.1";
        public int port = 7350;
        public string serverKey = "defaultkey";
        public string httpKey = "doi-http-key";
        public int timeoutSeconds = 8;

        static ServerConfig _build;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _build = null;

        /// <summary>Cấu hình đóng gói trong bản build.</summary>
        public static ServerConfig Build
        {
            get
            {
                if (_build != null) return _build;
                var ta = Resources.Load<TextAsset>("ServerConfig");
                try { _build = ta != null ? JsonUtility.FromJson<ServerConfig>(ta.text) : null; }
                catch (Exception e) { Debug.LogWarning("[ServerConfig] " + e.Message); }
                return _build ?? (_build = new ServerConfig());
            }
        }

        /// <summary>Được đổi máy chủ trong Cài đặt? (chỉ bản Development / Editor)</summary>
        public static bool AllowOverride => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Cấu hình đang dùng: Release = Build; Development = host/port từ Cài đặt (nếu có).</summary>
        public static ServerConfig Current
        {
            get
            {
                var b = Build;
                var st = GameSettings.Current;
                if (!AllowOverride || string.IsNullOrEmpty(st.serverHost)) return b;
                return new ServerConfig
                {
                    scheme = string.IsNullOrEmpty(st.serverScheme) ? b.scheme : st.serverScheme,
                    host = st.serverHost, port = st.serverPort > 0 ? st.serverPort : b.port,
                    serverKey = b.serverKey, httpKey = b.httpKey, timeoutSeconds = b.timeoutSeconds,
                };
            }
        }

        public override string ToString() => $"{scheme}://{host}:{port}";
    }
}
