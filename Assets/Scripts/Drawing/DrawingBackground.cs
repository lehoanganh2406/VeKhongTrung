using System;
using System.IO;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Ảnh nền của tờ giấy vẽ (chế độ Tự do): nằm trên tờ giấy trắng (PaperSheet, thứ tự −50), dưới nét vẽ, phủ đúng
    /// PlayArea.ContentRect và tự co giãn theo màn hình.
    /// - Mẫu có sẵn vẽ bằng code (không cần file ảnh): kẻ ô, vở kẻ dòng, chấm bi, bầu trời, biển, đồng cỏ, đêm sao.
    ///   Ảnh sinh đúng tỉ lệ vùng vẽ (độ dày nét kẻ/ô theo chiều cao) → không méo; sinh lại khi tỉ lệ màn hình đổi.
    /// - "Ảnh từ máy": NativeImagePicker → chép vào LocalStore.Root/Backgrounds/photo.* → hiển thị kiểu "cover"
    ///   (giữ tỉ lệ, cắt phần thừa ở giữa). Lựa chọn lưu ở GameSettings.freeBackground (mở lại app vẫn còn).
    /// Lưu ảnh PNG (PngExporter render camera) gồm cả ảnh nền.
    /// </summary>
    public class DrawingBackground : MonoBehaviour
    {
        public const string None = "none";
        public const string PhotoId = "photo";
        public const int SortingOrder = -49;   // giấy −50, băng dính −48, nét vẽ 10

        /// <summary>(id, tên hiển thị) các mẫu có sẵn, theo thứ tự trên bảng chọn.</summary>
        public static readonly (string id, string name)[] Presets =
        {
            (None, "Giấy trắng"), ("grid", "Kẻ ô"), ("lines", "Vở kẻ dòng"), ("dots", "Chấm bi"),
            ("sky", "Bầu trời"), ("sea", "Biển xanh"), ("meadow", "Đồng cỏ"), ("night", "Đêm sao"),
        };

        SpriteRenderer _sr;
        Texture2D _tex;          // ảnh đang hiện (mẫu sinh ra hoặc ảnh chụp)
        Sprite _sprite;
        string _id = None;
        float _builtAspect = -1f;
        bool _ownsTexture;
        bool _visible;

        public string Current => _id;
        public bool HasImage => _id != None && _sr != null && _sr.sprite != null;

        /// <summary>Hiện khi đang ở chế độ Tự do (FreeDrawMode.Enter/Exit).</summary>
        public bool Visible
        {
            get => _visible;
            set { _visible = value; Refresh(); }
        }

        public static string PhotoDir => Path.Combine(LocalStore.Root, "Backgrounds");

        public static DrawingBackground Create(Transform parent)
        {
            var go = new GameObject("DrawingBackground");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<DrawingBackground>();
            bg._sr = go.AddComponent<SpriteRenderer>();
            bg._sr.sharedMaterial = RenderUtil.LineMaterial;
            bg._sr.sortingOrder = SortingOrder;
            bg._sr.enabled = false;
            bg.Set(GameSettings.Current.freeBackground, save: false);
            return bg;
        }

        /// <summary>Chọn ảnh nền theo id (mẫu hoặc "photo" = ảnh đã tải lên trước đó).</summary>
        public void Set(string id, bool save = true)
        {
            if (string.IsNullOrEmpty(id)) id = None;
            if (id == PhotoId && FindPhoto() == null) id = None;
            if (Array.FindIndex(Presets, p => p.id == id) < 0 && id != PhotoId) id = None;
            _id = id;
            ReleaseTexture();
            if (id == PhotoId) LoadPhoto(FindPhoto());
            _builtAspect = -1f;
            if (save)
            {
                GameSettings.Current.freeBackground = id;
                GameSettings.Current.Save();
            }
            Refresh();
        }

        /// <summary>Dùng ảnh người dùng chọn (đường dẫn file tạm của bộ chọn ảnh): chép vào bộ nhớ app rồi hiển thị.</summary>
        public bool SetPhoto(string sourcePath)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(sourcePath);
                var probe = new Texture2D(2, 2);
                bool ok = probe.LoadImage(bytes);
                Destroy(probe);
                if (!ok) return false;
                Directory.CreateDirectory(PhotoDir);
                foreach (var old in Directory.GetFiles(PhotoDir, "photo.*")) File.Delete(old);
                string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") ext = ".jpg";
                File.WriteAllBytes(Path.Combine(PhotoDir, "photo" + ext), bytes);
                Set(PhotoId);
                return HasImage;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrawingBackground] Không đọc được ảnh: " + e.Message);
                return false;
            }
        }

        static string FindPhoto()
        {
            try
            {
                if (!Directory.Exists(PhotoDir)) return null;
                var files = Directory.GetFiles(PhotoDir, "photo.*");
                return files.Length > 0 ? files[0] : null;
            }
            catch { return null; }
        }

        void LoadPhoto(string path)
        {
            if (path == null) return;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                if (tex.LoadImage(File.ReadAllBytes(path)))
                {
                    _tex = tex;
                    _ownsTexture = true;
                }
                else Destroy(tex);
            }
            catch (Exception e) { Debug.LogWarning("[DrawingBackground] " + e.Message); }
        }

        void ReleaseTexture()
        {
            if (_sprite != null) Destroy(_sprite);
            _sprite = null;
            if (_tex != null && _ownsTexture) Destroy(_tex);
            _tex = null;
            _ownsTexture = false;
            if (_sr != null) _sr.sprite = null;
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (_sr == null) return;
            var area = PlayArea.Instance;
            bool show = _visible && _id != None && area != null;
            if (!show)
            {
                if (_sr.enabled) _sr.enabled = false;
                return;
            }
            Rect r = area.ContentRect;
            if (r.width < 0.01f || r.height < 0.01f) return;
            float aspect = r.width / r.height;
            if (_builtAspect < 0f || Mathf.Abs(aspect - _builtAspect) > _builtAspect * 0.02f) Build(aspect);
            if (_sprite == null) { _sr.enabled = false; return; }
            _sr.enabled = true;
            Vector2 size = _sprite.bounds.size;
            transform.position = new Vector3(r.center.x, r.center.y, 0f);
            transform.localScale = new Vector3(r.width / size.x, r.height / size.y, 1f);
        }

        /// <summary>Dựng sprite đúng tỉ lệ vùng vẽ: mẫu → sinh ảnh mới; ảnh chụp → cắt giữa (cover).</summary>
        void Build(float aspect)
        {
            _builtAspect = aspect;
            if (_sprite != null) Destroy(_sprite);
            _sprite = null;
            if (_id == PhotoId)
            {
                if (_tex == null) return;
                float tw = _tex.width, th = _tex.height;
                Rect crop = tw / th > aspect
                    ? new Rect((tw - th * aspect) * 0.5f, 0f, th * aspect, th)
                    : new Rect(0f, (th - tw / aspect) * 0.5f, tw, tw / aspect);
                _sprite = Sprite.Create(_tex, crop, new Vector2(0.5f, 0.5f), 100f);
            }
            else
            {
                if (_tex != null && _ownsTexture) Destroy(_tex);
                int w = 1024, h = Mathf.Clamp(Mathf.RoundToInt(w / aspect), 256, 2048);
                _tex = Generate(_id, w, h);
                _ownsTexture = true;
                _sprite = Sprite.Create(_tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
            _sr.sprite = _sprite;
        }

        void OnDestroy() => ReleaseTexture();

        // ------------------------------------------------------------------ mẫu vẽ bằng code

        /// <summary>Ảnh nhỏ cho nút chọn (mẫu); "photo" → null (nút dùng biểu tượng).</summary>
        public static Sprite Thumbnail(string id)
        {
            if (id == PhotoId) return null;
            var tex = Generate(id, 180, 120);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Sinh ảnh mẫu w×h (gốc dưới-trái). Kích thước chi tiết (ô, dòng, chấm) theo chiều cao ảnh.</summary>
        public static Texture2D Generate(string id, int w, int h)
        {
            var px = new Color32[w * h];
            Paint(id, w, h, px);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Bg_" + id };
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Tô điểm ảnh (C# thuần, không API native → test được ngoài Unity).</summary>
        public static void Paint(string id, int w, int h, Color32[] px)
        {
            Color white = Color.white;
            switch (id)
            {
                case "grid":
                {
                    float cell = h / 12f, line = Mathf.Max(1f, h / 400f);
                    Color ink = KidPalette.Hex("#CFE3F5");
                    For(w, h, px, (x, y) => Near(x, cell, line) || Near(y, cell, line) ? ink : white);
                    break;
                }
                case "lines":
                {
                    float gap = h / 11f, line = Mathf.Max(1f, h / 380f);
                    Color paper = KidPalette.Hex("#FFFDF4"), ink = KidPalette.Hex("#BFD7EA"), margin = KidPalette.Hex("#F4A6A6");
                    float mx = w * 0.08f;
                    For(w, h, px, (x, y) =>
                        Mathf.Abs(x - mx) < line * 1.2f ? margin : Near(y, gap, line) && y > gap * 0.5f ? ink : paper);
                    break;
                }
                case "dots":
                {
                    float cell = h / 12f, rad = Mathf.Max(1.2f, h / 170f);
                    Color ink = KidPalette.Hex("#C5D0DE");
                    For(w, h, px, (x, y) =>
                    {
                        float dx = Mod(x, cell) - cell * 0.5f, dy = Mod(y, cell) - cell * 0.5f;
                        return dx * dx + dy * dy <= rad * rad ? ink : white;
                    });
                    break;
                }
                case "sky":
                {
                    Color top = KidPalette.Hex("#A9DEFF"), bottom = KidPalette.Hex("#EEF9FF"), sun = KidPalette.Hex("#FFE58A");
                    float sr = h * 0.11f; Vector2 sc = new Vector2(w - h * 0.2f, h * 0.8f);
                    For(w, h, px, (x, y) =>
                    {
                        Color c = Color.Lerp(bottom, top, y / (float)h);
                        float d = Vector2.Distance(new Vector2(x, y), sc);
                        if (d < sr * 1.6f) c = Color.Lerp(c, sun, Mathf.Clamp01((sr * 1.6f - d) / (sr * 0.6f)) * 0.45f);
                        if (d < sr) c = sun;
                        return Cloud(x, y, w * 0.2f, h * 0.72f, h) || Cloud(x, y, w * 0.55f, h * 0.55f, h * 0.8f)
                               || Cloud(x, y, w * 0.32f, h * 0.3f, h * 0.7f) ? Color.Lerp(c, white, 0.85f) : c;
                    });
                    break;
                }
                case "sea":
                {
                    Color skyT = KidPalette.Hex("#BFE8FF"), skyB = KidPalette.Hex("#F1FAFF");
                    Color seaT = KidPalette.Hex("#8FD8F5"), seaB = KidPalette.Hex("#5BB8E8"), foam = KidPalette.Hex("#D9F3FF");
                    Color sand = KidPalette.Hex("#F7E3B5");
                    float horizon = h * 0.55f;
                    For(w, h, px, (x, y) =>
                    {
                        float sandLine = h * 0.12f + Mathf.Sin(x / (float)w * 6.28f) * h * 0.025f;
                        if (y < sandLine) return sand;
                        if (y > horizon) return Color.Lerp(skyB, skyT, (y - horizon) / (h - horizon));
                        Color c = Color.Lerp(seaB, seaT, (y - sandLine) / (horizon - sandLine));
                        float wave = Mathf.Sin(x / (float)h * 18f + y / (float)h * 40f);
                        return Mathf.Abs(Mod(y, h / 9f) - h / 18f) < h / 260f && wave > 0.2f ? foam : c;
                    });
                    break;
                }
                case "meadow":
                {
                    Color skyT = KidPalette.Hex("#B3E2FF"), skyB = KidPalette.Hex("#F2FBFF");
                    Color hill1 = KidPalette.Hex("#B6E8A0"), hill2 = KidPalette.Hex("#93D97D"), flower = KidPalette.Hex("#FFC9DE");
                    For(w, h, px, (x, y) =>
                    {
                        float fx = x / (float)w;
                        float far = h * (0.42f + 0.06f * Mathf.Sin(fx * 5.3f + 1f));
                        float near = h * (0.26f + 0.05f * Mathf.Sin(fx * 3.7f + 2.2f));
                        if (y < near)
                        {
                            float cx = Mod(x, h / 7f) - h / 14f, cy = Mod(y + (int)(x / (h / 7f)) * 17, h / 9f) - h / 18f;
                            return cx * cx + cy * cy < (h / 150f) * (h / 150f) ? flower : hill2;
                        }
                        if (y < far) return hill1;
                        return Color.Lerp(skyB, skyT, (y - far) / (h - far));
                    });
                    break;
                }
                case "night":
                {
                    Color top = KidPalette.Hex("#22306B"), bottom = KidPalette.Hex("#4A5BA6"), moon = KidPalette.Hex("#FFF4C2");
                    Vector2 mc = new Vector2(w - h * 0.22f, h * 0.78f);
                    float mr = h * 0.09f;
                    float cell = h / 9f;
                    For(w, h, px, (x, y) =>
                    {
                        if (Vector2.Distance(new Vector2(x, y), mc) < mr
                            && Vector2.Distance(new Vector2(x, y), mc + new Vector2(mr * 0.45f, mr * 0.25f)) > mr * 0.85f) return moon;
                        // Sao: mỗi ô một ngôi ở vị trí giả ngẫu nhiên (băm theo chỉ số ô) → ổn định, không cần Random
                        int ix = (int)(x / cell), iy = (int)(y / cell);
                        uint hsh = (uint)(ix * 73856093) ^ (uint)(iy * 19349663);
                        hsh = hsh * 2654435761u;
                        float sx = (ix + 0.15f + (hsh % 1000) / 1000f * 0.7f) * cell, sy = (iy + 0.15f + (hsh / 1000 % 1000) / 1000f * 0.7f) * cell;
                        float rad = Mathf.Max(1f, h / 260f) * (1f + (hsh / 1000000 % 3) * 0.5f);
                        float dx = x - sx, dy = y - sy;
                        Color c = Color.Lerp(bottom, top, y / (float)h);
                        return dx * dx + dy * dy <= rad * rad ? Color.Lerp(c, moon, 0.9f) : c;
                    });
                    break;
                }
                default:
                    For(w, h, px, (x, y) => white);
                    break;
            }
        }

        static void For(int w, int h, Color32[] px, Func<int, int, Color> f)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f(x, y);
        }

        static float Mod(float v, float m) => v - Mathf.Floor(v / m) * m;

        /// <summary>Điểm nằm trên đường kẻ (bội số của step) với độ dày line.</summary>
        static bool Near(float v, float step, float line)
        {
            float m = Mod(v, step);
            return m < line * 0.5f || step - m < line * 0.5f;
        }

        /// <summary>Đám mây = hợp 3 ellipse quanh tâm (cx, cy), cỡ theo s.</summary>
        static bool Cloud(float x, float y, float cx, float cy, float s)
        {
            return InEllipse(x, y, cx, cy, s * 0.13f, s * 0.05f) || InEllipse(x, y, cx - s * 0.06f, cy + s * 0.03f, s * 0.06f, s * 0.05f)
                   || InEllipse(x, y, cx + s * 0.04f, cy + s * 0.045f, s * 0.07f, s * 0.06f);
        }

        static bool InEllipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }
    }
}
