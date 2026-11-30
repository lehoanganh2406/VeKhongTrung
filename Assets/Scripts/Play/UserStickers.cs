using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Nhãn dán do bé TẢI LÊN từ thư viện ảnh của máy (Tự do → Nhãn dán → "Tải lên").
    /// Ảnh được chép vào bộ nhớ app (LocalStore/UserStickers/user_&lt;ticks&gt;.png|jpg) nên còn lại sau khi tắt app;
    /// giữ tối đa GameConfig.MaxUserStickers ảnh — thêm ảnh mới khi đã đầy thì xóa ảnh CŨ NHẤT.
    /// Sprite nạp một lần rồi giữ trong bộ đệm (tên file không đổi nên khóa theo đường dẫn là đủ).
    /// </summary>
    public static class UserStickers
    {
        public static string Dir => Path.Combine(LocalStore.Root, "UserStickers");

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>Đường dẫn các nhãn đã tải lên, cũ → mới (tên file mang mốc thời gian nên sắp xếp theo tên là đủ).</summary>
        public static List<string> All()
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(Dir)) return list;
                foreach (var f in Directory.GetFiles(Dir, "user_*"))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") list.Add(f);
                }
                list.Sort(StringComparer.Ordinal);
            }
            catch (Exception e) { Debug.LogWarning("[UserStickers] " + e.Message); }
            return list;
        }

        /// <summary>
        /// Thêm ảnh từ `sourcePath` (file tạm của bộ chọn ảnh). Ảnh hỏng → null. Đầy → xóa ảnh cũ nhất.
        /// Trả về đường dẫn nhãn mới trong bộ nhớ app.
        /// </summary>
        public static string Add(string sourcePath)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(sourcePath);
                var probe = new Texture2D(2, 2);
                bool ok = probe.LoadImage(bytes);
                UnityEngine.Object.Destroy(probe);
                if (!ok) return null;
                Directory.CreateDirectory(Dir);
                string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") ext = ".png";
                // Mốc thời gian 19 chữ số → tên sắp xếp đúng thứ tự thêm
                string dst = Path.Combine(Dir, "user_" + DateTime.UtcNow.Ticks.ToString("D19") + ext);
                File.WriteAllBytes(dst, bytes);
                var all = All();
                for (int i = 0; i < all.Count - GameConfig.MaxUserStickers; i++) Remove(all[i]);
                return dst;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UserStickers] Không thêm được ảnh: " + e.Message);
                return null;
            }
        }

        public static void Remove(string path)
        {
            try
            {
                if (Cache.TryGetValue(path, out var s) && s != null)
                {
                    UnityEngine.Object.Destroy(s.texture);
                    UnityEngine.Object.Destroy(s);
                }
                Cache.Remove(path);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) { Debug.LogWarning("[UserStickers] " + e.Message); }
        }

        /// <summary>Xóa mọi nhãn đã tải lên (test / đặt lại dữ liệu).</summary>
        public static void Clear()
        {
            foreach (var p in All()) Remove(p);
        }

        /// <summary>Sprite của nhãn (pivot giữa, giữ kênh alpha nếu là PNG trong suốt); lỗi → null.</summary>
        public static Sprite SpriteOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (Cache.TryGetValue(path, out var s) && s != null) return s;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                if (!tex.LoadImage(File.ReadAllBytes(path)))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }
                tex.name = Path.GetFileNameWithoutExtension(path);
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = tex.name;
                Cache[path] = s;
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UserStickers] Không đọc được " + path + ": " + e.Message);
                return null;
            }
        }
    }
}
