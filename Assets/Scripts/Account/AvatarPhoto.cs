using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Account
{
    /// <summary>
    /// Ảnh đại diện TỰ TẢI LÊN từ thư viện ảnh của máy (NativeImagePicker).
    /// - Cắt hình vuông giữa ảnh → thu về Size×Size (lấy mẫu song tuyến) → khoét tròn có khử răng cưa (alpha mép 1 px) → PNG.
    /// - Lưu TRÊN MÁY theo từng tài khoản: LocalStore.Root/Avatars/&lt;userId&gt;.png → đổi tài khoản tự hiện đúng ảnh.
    /// - Máy chủ vẫn giữ avatar con vật (AVATARS) → đối thủ / máy khác thấy con vật; chọn lại con vật = bỏ ảnh.
    /// </summary>
    public static class AvatarPhoto
    {
        public const string Id = "photo";
        public const int Size = 256;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Ảnh của tài khoản hiện tại đổi (đặt / bỏ).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Cache.Clear(); Changed = null; }

        static string CurrentUser
        {
            get
            {
                var acc = AccountService.Instance;
                if (acc == null) return null;
                if (acc.Profile != null && !string.IsNullOrEmpty(acc.Profile.userId)) return acc.Profile.userId;
                return acc.Session != null ? acc.Session.userId : null;
            }
        }

        static string PathFor(string userId)
        {
            var safe = new System.Text.StringBuilder();
            foreach (char c in userId) safe.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return Path.Combine(LocalStore.Root, "Avatars", safe + ".png");
        }

        public static bool Has(string userId = null)
        {
            userId ??= CurrentUser;
            return !string.IsNullOrEmpty(userId) && File.Exists(PathFor(userId));
        }

        /// <summary>Sprite ảnh tròn của tài khoản (null nếu chưa có).</summary>
        public static Sprite Get(string userId = null)
        {
            userId ??= CurrentUser;
            if (string.IsNullOrEmpty(userId)) return null;
            if (Cache.TryGetValue(userId, out var s) && s != null) return s;
            string path = PathFor(userId);
            if (!File.Exists(path)) return null;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(tex); return null; }
                s = MakeSprite(tex);
                Cache[userId] = s;
                return s;
            }
            catch (Exception e) { Debug.LogWarning("[AvatarPhoto] " + e.Message); return null; }
        }

        public static Sprite MakeSprite(Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = "AvatarPhoto";
            return s;
        }

        /// <summary>Đọc ảnh bất kỳ (JPEG/PNG) → texture tròn Size×Size; null nếu không đọc được.</summary>
        public static Texture2D LoadCircle(string sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return null;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!src.LoadImage(File.ReadAllBytes(sourcePath))) return null;
                var px = CircleCrop(src.GetPixels32(), src.width, src.height, Size);
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply();
                return tex;
            }
            catch (Exception e) { Debug.LogWarning("[AvatarPhoto] " + e.Message); return null; }
            finally { UnityEngine.Object.Destroy(src); }
        }

        /// <summary>
        /// Hàm thuần: cắt vuông giữa ảnh (w×h, gốc dưới-trái) → size×size song tuyến → ngoài vòng tròn trong suốt,
        /// mép vòng alpha = clamp(R − khoảng cách tâm + 0.5) (khử răng cưa).
        /// </summary>
        public static Color32[] CircleCrop(Color32[] src, int w, int h, int size)
        {
            int side = Mathf.Min(w, h);
            float ox = (w - side) * 0.5f, oy = (h - side) * 0.5f;
            var dst = new Color32[size * size];
            float r = size * 0.5f, scale = side / (float)size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    if (a <= 0f) { dst[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                    // tọa độ ảnh gốc (tâm điểm ảnh)
                    float sx = Mathf.Clamp(ox + (x + 0.5f) * scale - 0.5f, 0, w - 1);
                    float sy = Mathf.Clamp(oy + (y + 0.5f) * scale - 0.5f, 0, h - 1);
                    int x0 = (int)sx, y0 = (int)sy, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
                    float fx = sx - x0, fy = sy - y0;
                    Color c = Color.Lerp(Color.Lerp(src[y0 * w + x0], src[y0 * w + x1], fx),
                                         Color.Lerp(src[y1 * w + x0], src[y1 * w + x1], fx), fy);
                    c.a = a;
                    dst[y * size + x] = c;
                }
            return dst;
        }

        /// <summary>Lưu ảnh tròn cho tài khoản (mặc định: tài khoản hiện tại).</summary>
        public static bool Save(Texture2D circle, string userId = null)
        {
            userId ??= CurrentUser;
            if (circle == null || string.IsNullOrEmpty(userId)) return false;
            try
            {
                string path = PathFor(userId);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, circle.EncodeToPNG());
                Cache.Remove(userId);
                Changed?.Invoke();
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[AvatarPhoto] " + e.Message); return false; }
        }

        public static void Clear(string userId = null)
        {
            userId ??= CurrentUser;
            if (string.IsNullOrEmpty(userId)) return;
            string path = PathFor(userId);
            Cache.Remove(userId);
            if (!File.Exists(path)) return;
            try { File.Delete(path); } catch (Exception e) { Debug.LogWarning("[AvatarPhoto] " + e.Message); }
            Changed?.Invoke();
        }
    }
}
