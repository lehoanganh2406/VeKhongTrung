using System.Threading.Tasks;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Đăng nhập Google / Apple: lấy ID token từ plugin rồi gửi Nakama (AuthenticateGoogle/Apple hoặc Link khi là khách).
    /// Biên dịch có điều kiện để project vẫn chạy khi CHƯA cài plugin:
    ///   GOOGLE_SIGNIN — plugin "Google Sign-In for Unity" (namespace Google, GoogleSignIn.DefaultInstance)
    ///   APPLE_SIGNIN  — plugin "Sign in with Apple" (namespace AppleAuth, lumiaapps/apple-signin-unity)
    /// Thêm define trong Player Settings → Scripting Define Symbols sau khi cài plugin (README mục "Google/Apple Sign-In").
    /// </summary>
    public static class SocialSignIn
    {
#if GOOGLE_SIGNIN
        /// <summary>Web Client ID (OAuth) — đặt trong ServerConfig? Ở đây đọc từ Resources/GoogleSignIn.txt.</summary>
        public static async Task<string> GoogleIdTokenAsync()
        {
            var ta = UnityEngine.Resources.Load<UnityEngine.TextAsset>("GoogleSignIn");
            Google.GoogleSignIn.Configuration = new Google.GoogleSignInConfiguration
            {
                WebClientId = ta != null ? ta.text.Trim() : "", RequestIdToken = true, RequestEmail = true,
            };
            var user = await Google.GoogleSignIn.DefaultInstance.SignIn();
            return user.IdToken;
        }
#endif

#if APPLE_SIGNIN
        static AppleAuth.AppleAuthManager _apple;

        public static Task<string> AppleIdentityTokenAsync()
        {
            var tcs = new TaskCompletionSource<string>();
            if (_apple == null) _apple = new AppleAuth.AppleAuthManager(new AppleAuth.Native.PayloadDeserializer());
            var args = new AppleAuth.AppleAuthLoginArgs(AppleAuth.Enums.LoginOptions.IncludeFullName);
            _apple.LoginWithAppleId(args,
                credential =>
                {
                    var c = credential as AppleAuth.Interfaces.IAppleIDCredential;
                    tcs.TrySetResult(c != null ? System.Text.Encoding.UTF8.GetString(c.IdentityToken) : null);
                },
                error => tcs.TrySetException(new AccountException("NETWORK", 0, error.ToString())));
            return tcs.Task;
        }

        /// <summary>Gọi mỗi frame (plugin Apple cần Update để nhận callback).</summary>
        public static void Update() => _apple?.Update();
#endif
    }
}
