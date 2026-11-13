using System;
using System.IO;
using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// MỘT chỗ duy nhất đọc/ghi dữ liệu cục bộ (persistentDataPath): settings.json, progress.json, collection.json,
    /// custom_templates.json, profile_cache.json. Đọc an toàn (file hỏng → giá trị mặc định), ghi NGUYÊN TỬ (ghi file tạm
    /// rồi đổi tên — tắt app giữa chừng không làm hỏng dữ liệu). Phiên đăng nhập mã hóa riêng (Account/SessionStore).
    /// </summary>
    public static class LocalStore
    {
        public static string PathOf(string name) => Path.Combine(Application.persistentDataPath, name);

        public static bool Exists(string name) => File.Exists(PathOf(name));

        /// <summary>Đọc JSON (JsonUtility); không có / hỏng → fallback().</summary>
        public static T Load<T>(string name, Func<T> fallback) where T : class
        {
            try
            {
                var p = PathOf(name);
                if (File.Exists(p))
                {
                    var v = JsonUtility.FromJson<T>(File.ReadAllText(p));
                    if (v != null) return v;
                }
            }
            catch (Exception e) { Debug.LogWarning($"[LocalStore] {name} hỏng, dùng mặc định: {e.Message}"); }
            return fallback();
        }

        /// <summary>Ghi JSON nguyên tử. Trả false nếu lỗi (đầy bộ nhớ, quyền...).</summary>
        public static bool Save<T>(string name, T data, bool pretty = false)
        {
            try
            {
                var p = PathOf(name);
                var tmp = p + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, pretty));
                if (File.Exists(p)) File.Delete(p);
                File.Move(tmp, p);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalStore] Không lưu được {name}: {e.Message}");
                return false;
            }
        }

        public static void Delete(string name)
        {
            try { var p = PathOf(name); if (File.Exists(p)) File.Delete(p); }
            catch (Exception) { }
        }
    }
}
