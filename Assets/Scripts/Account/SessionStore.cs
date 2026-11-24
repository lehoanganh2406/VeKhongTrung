using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Lưu phiên đăng nhập (token + refresh token, KHÔNG mật khẩu) vào persistentDataPath/session.dat, mã hóa AES-256-CBC
    /// với khóa sinh từ định danh thiết bị + bundle id (SHA-256). File bị chép sang máy khác thì không giải mã được.
    /// </summary>
    public static class SessionStore
    {
        static string FilePath => Core.LocalStore.PathOf("session.dat");

        static byte[] Key()
        {
            string device = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(device) || device == SystemInfo.unsupportedIdentifier) device = DeviceIds.Get();
            using (var sha = SHA256.Create())
                return sha.ComputeHash(Encoding.UTF8.GetBytes("airdraw-session|" + device + "|" + Application.identifier));
        }

        public static void Save(AuthTokens t)
        {
            try
            {
                var plain = Encoding.UTF8.GetBytes(JsonUtility.ToJson(t));
                using (var aes = Aes.Create())
                {
                    aes.Key = Key();
                    aes.GenerateIV();
                    using (var enc = aes.CreateEncryptor())
                    {
                        var cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                        var all = new byte[aes.IV.Length + cipher.Length];
                        Buffer.BlockCopy(aes.IV, 0, all, 0, aes.IV.Length);
                        Buffer.BlockCopy(cipher, 0, all, aes.IV.Length, cipher.Length);
                        File.WriteAllBytes(FilePath, all);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[SessionStore] Không lưu được phiên: " + e.GetType().Name); }
        }

        public static AuthTokens Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var all = File.ReadAllBytes(FilePath);
                using (var aes = Aes.Create())
                {
                    aes.Key = Key();
                    var iv = new byte[16];
                    Buffer.BlockCopy(all, 0, iv, 0, 16);
                    aes.IV = iv;
                    using (var dec = aes.CreateDecryptor())
                    {
                        var plain = dec.TransformFinalBlock(all, 16, all.Length - 16);
                        return JsonUtility.FromJson<AuthTokens>(Encoding.UTF8.GetString(plain));
                    }
                }
            }
            catch (Exception) { Clear(); return null; }   // hỏng / máy khác → coi như chưa đăng nhập
        }

        public static void Clear()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception) { }
        }
    }

    /// <summary>Định danh thiết bị ổn định (dùng cho đăng nhập khách).</summary>
    public static class DeviceIds
    {
        /// <summary>
        /// Test với máy chủ thật đặt id riêng ("sim-…") để KHÔNG đăng nhập / xóa nhầm tài khoản khách thật của máy này.
        /// Tự về null mỗi lần Play (project tắt domain reload).
        /// </summary>
        public static string Override;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverride() => Override = null;

        public static string Get()
        {
            if (!string.IsNullOrEmpty(Override)) return Override;
            string id = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(id) || id == SystemInfo.unsupportedIdentifier)
            {
                id = PlayerPrefs.GetString("airdraw_device_id", "");
                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString();
                    PlayerPrefs.SetString("airdraw_device_id", id);
                    PlayerPrefs.Save();
                }
            }
            return "airdraw-" + id;
        }
    }
}
