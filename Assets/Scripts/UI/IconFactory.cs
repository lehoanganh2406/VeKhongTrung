using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Vẽ biểu tượng bằng code (không cần file ảnh): raster hóa các nét/đa giác vào Texture2D
    /// với khử răng cưa theo khoảng cách (alpha = độ phủ của pixel theo khoảng cách tới biên).
    /// Tọa độ vẽ trong hộp 0..1 (y hướng lên). Kết quả được cache theo tên.
    /// </summary>
    public static class IconFactory
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>Lấy biểu tượng có sẵn theo tên (undo, trash, camera, home, gear, sound_on, ...).</summary>
        public static Sprite Get(string name)
        {
            // Ưu tiên PNG trong theme (Assets/Art/UI/Icons — thay bằng hình của bạn được)
            var th = UIThemeAsset.ActiveOrNull;
            var themed = th != null ? th.FindSprite(name) : null;
            if (themed != null) return themed;
            return Procedural(name);
        }

        /// <summary>Tên mọi biểu tượng vẽ được bằng code (trình sinh scene xuất ra PNG).</summary>
        public static readonly string[] Names =
        {
            "undo", "trash", "camera", "home", "back", "next", "play", "retry", "check", "close", "lock", "star", "eye",
            "gear", "sound_on", "sound_off", "palette", "width", "clock", "magic", "shape", "letter", "both", "teach",
            "hand", "trophy", "ai", "duel", "cube", "ar", "list", "user",
            "pencil", "eraser", "save", "bolt", "gift", "music_on", "music_off", "motion", "vibrate", "more", "map",
            "image", "bucket", "quiz", "no_color",
        };

        /// <summary>Vẽ biểu tượng ở kích thước bất kỳ (icon app 1024 px) — trắng trên nền trong suốt.</summary>
        public static Texture2D Render(string name, int size)
        {
            var c = new IconCanvas(size);
            Draw(name, c);
            return c.ToSprite(name).texture;
        }

        /// <summary>Biểu tượng vẽ bằng code (bỏ qua theme).</summary>
        public static Sprite Procedural(string name)
        {
            if (Cache.TryGetValue(name, out var s)) return s;
            var c = new IconCanvas(128);
            Draw(name, c);
            s = c.ToSprite(name);
            Cache[name] = s;
            return s;
        }

        /// <summary>Biểu tượng từ danh sách nét (ví dụ chữ cái, con vật), tự co vừa khung với lề 12%.</summary>
        public static Sprite FromStrokes(string key, IList<List<Vector2>> strokes, float thickness = 0.07f, int size = 128)
        {
            var th = UIThemeAsset.ActiveOrNull;
            var themed = th != null ? th.FindSprite(key) : null;
            if (themed != null) return themed;
            return ProceduralFromStrokes(key, strokes, thickness, size);
        }

        public static Sprite ProceduralFromStrokes(string key, IList<List<Vector2>> strokes, float thickness = 0.07f, int size = 128)
        {
            if (Cache.TryGetValue(key, out var s)) return s;
            var c = new IconCanvas(size);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (var st in strokes)
                foreach (var p in st) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Vector2 ext = max - min;
            float scale = 0.76f / Mathf.Max(1e-4f, Mathf.Max(ext.x, ext.y));
            Vector2 offset = new Vector2(0.5f, 0.5f) - (min + ext * 0.5f) * scale;
            foreach (var st in strokes)
            {
                if (st.Count == 1) c.Disc(st[0] * scale + offset, thickness * 0.6f);
                for (int i = 1; i < st.Count; i++) c.Line(st[i - 1] * scale + offset, st[i] * scale + offset, thickness);
            }
            s = c.ToSprite(key);
            Cache[key] = s;
            return s;
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        static void Draw(string name, IconCanvas c)
        {
            const float t = 0.115f;   // độ dày nét chuẩn: nét dày, đầu tròn (phong cách trẻ em, đồng bộ mọi biểu tượng)
            switch (name)
            {
                case "undo":
                    c.Arc(V(0.52f, 0.45f), 0.28f, 200f, -60f, t);
                    c.Polygon(V(0.1f, 0.55f), V(0.38f, 0.62f), V(0.18f, 0.32f));
                    break;
                case "trash":
                    c.Line(V(0.2f, 0.75f), V(0.8f, 0.75f), t);
                    c.Line(V(0.4f, 0.85f), V(0.6f, 0.85f), t);
                    c.Polyline(t, V(0.27f, 0.68f), V(0.32f, 0.15f), V(0.68f, 0.15f), V(0.73f, 0.68f));
                    c.Line(V(0.43f, 0.6f), V(0.44f, 0.25f), t * 0.7f);
                    c.Line(V(0.57f, 0.6f), V(0.56f, 0.25f), t * 0.7f);
                    break;
                case "camera":
                    c.RoundRectOutline(V(0.12f, 0.22f), V(0.88f, 0.72f), t);
                    c.Polyline(t, V(0.35f, 0.72f), V(0.42f, 0.82f), V(0.58f, 0.82f), V(0.65f, 0.72f));
                    c.Ring(V(0.5f, 0.47f), 0.15f, t);
                    break;
                case "home":
                    c.Polyline(t, V(0.12f, 0.5f), V(0.5f, 0.85f), V(0.88f, 0.5f));
                    c.Polyline(t, V(0.24f, 0.55f), V(0.24f, 0.15f), V(0.76f, 0.15f), V(0.76f, 0.55f));
                    c.Polyline(t * 0.8f, V(0.42f, 0.15f), V(0.42f, 0.38f), V(0.58f, 0.38f), V(0.58f, 0.15f));
                    break;
                case "back":
                    c.Polyline(t * 1.2f, V(0.62f, 0.85f), V(0.3f, 0.5f), V(0.62f, 0.15f));
                    break;
                case "next":
                    c.Polyline(t * 1.2f, V(0.38f, 0.85f), V(0.7f, 0.5f), V(0.38f, 0.15f));
                    break;
                case "play":
                    c.Polygon(V(0.3f, 0.15f), V(0.85f, 0.5f), V(0.3f, 0.85f));
                    break;
                case "retry":
                    c.Arc(V(0.5f, 0.5f), 0.3f, 100f, -200f, t);
                    c.Polygon(V(0.38f, 0.92f), V(0.6f, 0.78f), V(0.38f, 0.64f));
                    break;
                case "check":
                    c.Polyline(t * 1.3f, V(0.15f, 0.5f), V(0.4f, 0.22f), V(0.87f, 0.8f));
                    break;
                case "close":
                    c.Line(V(0.22f, 0.22f), V(0.78f, 0.78f), t * 1.2f);
                    c.Line(V(0.22f, 0.78f), V(0.78f, 0.22f), t * 1.2f);
                    break;
                case "lock":
                    c.RoundRectFill(V(0.22f, 0.12f), V(0.78f, 0.55f));
                    c.Arc(V(0.5f, 0.55f), 0.18f, 0f, 180f, t);
                    c.Line(V(0.32f, 0.55f), V(0.32f, 0.5f), t);
                    c.Line(V(0.68f, 0.55f), V(0.68f, 0.5f), t);
                    break;
                case "star":
                    c.Star(V(0.5f, 0.48f), 0.42f, 0.18f);
                    break;
                case "eye":
                    c.Arc(V(0.5f, 0.15f), 0.48f, 35f, 145f, t);
                    c.Arc(V(0.5f, 0.85f), 0.48f, 215f, 325f, t);
                    c.Disc(V(0.5f, 0.5f), 0.13f);
                    break;
                case "gear":
                    c.Ring(V(0.5f, 0.5f), 0.24f, t * 1.3f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        c.Line(V(0.5f, 0.5f) + d * 0.3f, V(0.5f, 0.5f) + d * 0.4f, 0.12f);
                    }
                    break;
                case "sound_on":
                case "sound_off":
                    c.Polygon(V(0.12f, 0.38f), V(0.28f, 0.38f), V(0.48f, 0.2f), V(0.48f, 0.8f), V(0.28f, 0.62f), V(0.12f, 0.62f));
                    if (name == "sound_on")
                    {
                        c.Arc(V(0.5f, 0.5f), 0.18f, -45f, 45f, t * 0.8f);
                        c.Arc(V(0.5f, 0.5f), 0.32f, -45f, 45f, t * 0.8f);
                    }
                    else
                    {
                        c.Line(V(0.6f, 0.35f), V(0.85f, 0.65f), t);
                        c.Line(V(0.6f, 0.65f), V(0.85f, 0.35f), t);
                    }
                    break;
                case "palette":
                    c.Disc(V(0.3f, 0.65f), 0.13f);
                    c.Disc(V(0.62f, 0.72f), 0.13f);
                    c.Disc(V(0.72f, 0.4f), 0.13f);
                    c.Disc(V(0.38f, 0.3f), 0.13f);
                    break;
                case "width":
                    c.Disc(V(0.2f, 0.5f), 0.05f);
                    c.Disc(V(0.45f, 0.5f), 0.09f);
                    c.Disc(V(0.75f, 0.5f), 0.15f);
                    break;
                case "clock":
                    c.Ring(V(0.5f, 0.5f), 0.36f, t);
                    c.Polyline(t, V(0.5f, 0.75f), V(0.5f, 0.5f), V(0.68f, 0.4f));
                    break;
                case "magic":
                    c.Line(V(0.18f, 0.18f), V(0.62f, 0.62f), t * 1.2f);
                    c.Star(V(0.72f, 0.72f), 0.2f, 0.08f);
                    c.Disc(V(0.32f, 0.78f), 0.05f);
                    c.Disc(V(0.82f, 0.32f), 0.05f);
                    break;
                case "shape":
                    c.Polyline(t, V(0.1f, 0.15f), V(0.35f, 0.62f), V(0.6f, 0.15f), V(0.1f, 0.15f));
                    c.Ring(V(0.68f, 0.62f), 0.2f, t);
                    break;
                case "letter":
                    c.Polyline(t, V(0.15f, 0.12f), V(0.38f, 0.85f), V(0.6f, 0.12f));
                    c.Line(V(0.24f, 0.4f), V(0.52f, 0.4f), t);
                    c.Ring(V(0.75f, 0.28f), 0.15f, t * 0.9f);
                    c.Line(V(0.9f, 0.43f), V(0.9f, 0.12f), t * 0.9f);
                    break;
                case "both":
                    c.Polyline(t, V(0.08f, 0.15f), V(0.28f, 0.75f), V(0.48f, 0.15f));
                    c.Line(V(0.15f, 0.38f), V(0.41f, 0.38f), t);
                    c.Ring(V(0.73f, 0.5f), 0.2f, t);
                    break;
                case "teach":
                    c.Line(V(0.2f, 0.2f), V(0.7f, 0.7f), t * 1.6f);
                    c.Polygon(V(0.12f, 0.12f), V(0.27f, 0.17f), V(0.17f, 0.27f));
                    c.Line(V(0.68f, 0.68f), V(0.8f, 0.8f), t * 1.6f);
                    break;
                case "hand":
                    c.RoundRectFill(V(0.28f, 0.1f), V(0.72f, 0.5f));
                    c.Line(V(0.36f, 0.48f), V(0.36f, 0.92f), 0.12f);
                    c.Line(V(0.5f, 0.48f), V(0.52f, 0.7f), 0.11f);
                    c.Line(V(0.63f, 0.48f), V(0.64f, 0.66f), 0.11f);
                    c.Line(V(0.3f, 0.3f), V(0.17f, 0.45f), 0.11f);
                    break;
                case "trophy":
                    c.Polygon(V(0.28f, 0.85f), V(0.72f, 0.85f), V(0.66f, 0.5f), V(0.5f, 0.42f), V(0.34f, 0.5f));
                    c.Line(V(0.5f, 0.42f), V(0.5f, 0.2f), t);
                    c.Line(V(0.32f, 0.15f), V(0.68f, 0.15f), t * 1.4f);
                    c.Arc(V(0.25f, 0.7f), 0.1f, 90f, 270f, t * 0.7f);
                    c.Arc(V(0.75f, 0.7f), 0.1f, 90f, -90f, t * 0.7f);
                    break;
                case "ai":   // mặt robot
                    c.RoundRectOutline(V(0.18f, 0.2f), V(0.82f, 0.72f), t);
                    c.Disc(V(0.37f, 0.48f), 0.08f);
                    c.Disc(V(0.63f, 0.48f), 0.08f);
                    c.Line(V(0.38f, 0.3f), V(0.62f, 0.3f), t * 0.8f);
                    c.Line(V(0.5f, 0.72f), V(0.5f, 0.86f), t * 0.8f);
                    c.Disc(V(0.5f, 0.88f), 0.06f);
                    break;
                case "duel":  // tia chớp (Thách đấu)
                case "bolt":
                    c.Polygon(V(0.58f, 0.95f), V(0.2f, 0.45f), V(0.46f, 0.45f), V(0.36f, 0.05f), V(0.82f, 0.58f), V(0.54f, 0.58f));
                    break;
                case "pencil":
                    c.Line(V(0.22f, 0.22f), V(0.74f, 0.74f), 0.22f);
                    c.Polygon(V(0.06f, 0.06f), V(0.3f, 0.12f), V(0.12f, 0.3f));
                    c.Line(V(0.76f, 0.76f), V(0.86f, 0.86f), 0.22f);
                    break;
                case "eraser":
                    c.Polygon(V(0.12f, 0.42f), V(0.48f, 0.78f), V(0.9f, 0.36f), V(0.54f, 0f));
                    c.Line(V(0.1f, 0.06f), V(0.9f, 0.06f), t * 0.7f);
                    break;
                case "bucket":  // thùng sơn nghiêng ĐỔ SƠN: thân thang + vành + quai, dòng sơn chảy xuống thành giọt + vũng (Tô màu)
                {
                    Vector2 ctr = new Vector2(0.4f, 0.56f);
                    float ang = -32f * Mathf.Deg2Rad, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    Vector2 Rt(float x, float y)
                    {
                        float dx = x - ctr.x, dy = y - ctr.y;
                        return V(ctr.x + dx * ca - dy * sa, ctr.y + dx * sa + dy * ca);
                    }
                    c.Polygon(Rt(0.18f, 0.76f), Rt(0.62f, 0.76f), Rt(0.55f, 0.3f), Rt(0.25f, 0.3f));   // thân
                    c.Line(Rt(0.13f, 0.8f), Rt(0.67f, 0.8f), t * 1.15f);                               // vành miệng
                    c.Arc(Rt(0.4f, 0.8f), 0.2f, -32f, 148f, t * 0.7f);                                 // quai
                    c.Polyline(t * 1.1f, Rt(0.67f, 0.8f), V(0.84f, 0.48f), V(0.85f, 0.26f));            // dòng sơn
                    c.Disc(V(0.85f, 0.22f), 0.075f);                                                   // giọt
                    c.RoundRectFill(V(0.62f, 0.05f), V(0.98f, 0.13f));                                 // vũng sơn
                    break;
                }
                case "quiz":   // tờ bài kiểm tra có dấu tích
                    c.RoundRectOutline(V(0.18f, 0.08f), V(0.82f, 0.92f), t);
                    c.Polyline(t * 1.1f, V(0.3f, 0.52f), V(0.45f, 0.36f), V(0.72f, 0.68f));
                    c.Line(V(0.32f, 0.8f), V(0.68f, 0.8f), t * 0.8f);
                    break;
                case "no_color":   // "không màu": vòng tròn có gạch chéo (xóa màu tô)
                    c.Ring(V(0.5f, 0.5f), 0.34f, t);
                    c.Line(V(0.27f, 0.27f), V(0.73f, 0.73f), t);
                    break;
                case "image":  // khung ảnh: núi + mặt trời (Ảnh nền)
                    c.RoundRectOutline(V(0.1f, 0.18f), V(0.9f, 0.82f), t);
                    c.Polygon(V(0.18f, 0.26f), V(0.42f, 0.58f), V(0.58f, 0.38f), V(0.68f, 0.48f), V(0.82f, 0.26f));
                    c.Disc(V(0.7f, 0.66f), 0.08f);
                    break;
                case "save":   // đĩa mềm
                    c.Polyline(t, V(0.16f, 0.14f), V(0.16f, 0.86f), V(0.7f, 0.86f), V(0.86f, 0.7f), V(0.86f, 0.14f), V(0.16f, 0.14f));
                    c.RoundRectFill(V(0.32f, 0.62f), V(0.62f, 0.84f));
                    c.RoundRectFill(V(0.3f, 0.14f), V(0.7f, 0.42f));
                    break;
                case "gift":
                    c.RoundRectFill(V(0.14f, 0.1f), V(0.86f, 0.56f));
                    c.RoundRectFill(V(0.08f, 0.56f), V(0.92f, 0.72f));
                    c.Ring(V(0.38f, 0.8f), 0.1f, t * 0.8f);
                    c.Ring(V(0.62f, 0.8f), 0.1f, t * 0.8f);
                    break;
                case "music_on":
                case "music_off":
                    c.Disc(V(0.3f, 0.24f), 0.13f);
                    c.Disc(V(0.72f, 0.32f), 0.13f);
                    c.Line(V(0.41f, 0.26f), V(0.41f, 0.82f), t);
                    c.Line(V(0.83f, 0.34f), V(0.83f, 0.9f), t);
                    c.Line(V(0.41f, 0.8f), V(0.83f, 0.88f), t * 1.4f);
                    if (name == "music_off") c.Line(V(0.1f, 0.9f), V(0.9f, 0.1f), t);
                    break;
                case "motion":  // ba làn sóng (chuyển động)
                    for (int k = 0; k < 3; k++)
                        for (int seg = 0; seg < 8; seg++)
                        {
                            float x0 = 0.12f + seg * 0.1f, x1 = x0 + 0.1f, y = 0.75f - k * 0.25f;
                            c.Line(V(x0, y + 0.06f * Mathf.Sin(seg * 1.6f)), V(x1, y + 0.06f * Mathf.Sin((seg + 1) * 1.6f)), t * 0.8f);
                        }
                    break;
                case "vibrate":
                    c.RoundRectOutline(V(0.32f, 0.12f), V(0.68f, 0.88f), t);
                    c.Line(V(0.14f, 0.35f), V(0.14f, 0.65f), t * 0.8f);
                    c.Line(V(0.86f, 0.35f), V(0.86f, 0.65f), t * 0.8f);
                    break;
                case "more":
                    c.Disc(V(0.2f, 0.5f), 0.1f);
                    c.Disc(V(0.5f, 0.5f), 0.1f);
                    c.Disc(V(0.8f, 0.5f), 0.1f);
                    break;
                case "map":
                    c.Polyline(t, V(0.1f, 0.2f), V(0.36f, 0.1f), V(0.64f, 0.22f), V(0.9f, 0.12f), V(0.9f, 0.8f), V(0.64f, 0.9f), V(0.36f, 0.78f), V(0.1f, 0.88f), V(0.1f, 0.2f));
                    c.Line(V(0.36f, 0.12f), V(0.36f, 0.78f), t * 0.7f);
                    c.Line(V(0.64f, 0.22f), V(0.64f, 0.88f), t * 0.7f);
                    break;
                case "cube":  // khối 3D
                    c.Polyline(t, V(0.5f, 0.88f), V(0.86f, 0.7f), V(0.86f, 0.3f), V(0.5f, 0.12f), V(0.14f, 0.3f), V(0.14f, 0.7f), V(0.5f, 0.88f));
                    c.Polyline(t, V(0.14f, 0.7f), V(0.5f, 0.52f), V(0.86f, 0.7f));
                    c.Line(V(0.5f, 0.52f), V(0.5f, 0.12f), t);
                    break;
                case "ar":    // khung camera + chữ AR
                    c.Polyline(t, V(0.1f, 0.3f), V(0.1f, 0.1f), V(0.3f, 0.1f));
                    c.Polyline(t, V(0.7f, 0.1f), V(0.9f, 0.1f), V(0.9f, 0.3f));
                    c.Polyline(t, V(0.9f, 0.7f), V(0.9f, 0.9f), V(0.7f, 0.9f));
                    c.Polyline(t, V(0.3f, 0.9f), V(0.1f, 0.9f), V(0.1f, 0.7f));
                    c.Polyline(t, V(0.5f, 0.75f), V(0.75f, 0.6f), V(0.75f, 0.35f), V(0.5f, 0.22f), V(0.25f, 0.35f), V(0.25f, 0.6f), V(0.5f, 0.75f));
                    break;
                case "to_front":   // mũi tên lên khỏi chồng lớp: đưa lên trên cùng
                    c.Line(V(0.18f, 0.16f), V(0.82f, 0.16f), t);
                    c.Line(V(0.18f, 0.34f), V(0.82f, 0.34f), t * 0.7f);
                    c.Line(V(0.5f, 0.46f), V(0.5f, 0.86f), t);
                    c.Polygon(V(0.26f, 0.64f), V(0.5f, 0.92f), V(0.74f, 0.64f));
                    break;
                case "to_back":    // mũi tên xuống dưới chồng lớp: đưa xuống dưới cùng
                    c.Line(V(0.5f, 0.92f), V(0.5f, 0.52f), t);
                    c.Polygon(V(0.26f, 0.7f), V(0.5f, 0.42f), V(0.74f, 0.7f));
                    c.Line(V(0.18f, 0.3f), V(0.82f, 0.3f), t * 0.7f);
                    c.Line(V(0.18f, 0.12f), V(0.82f, 0.12f), t);
                    break;
                case "list":
                    for (int k = 0; k < 3; k++)
                    {
                        c.Disc(V(0.2f, 0.75f - k * 0.25f), 0.06f);
                        c.Line(V(0.35f, 0.75f - k * 0.25f), V(0.85f, 0.75f - k * 0.25f), t);
                    }
                    break;
                case "user":
                    c.Ring(V(0.5f, 0.66f), 0.17f, t);
                    c.Arc(V(0.5f, 0.12f), 0.32f, 20f, 160f, t);
                    break;
                default:
                    c.Ring(V(0.5f, 0.5f), 0.35f, t);
                    break;
            }
        }
    }

    /// <summary>Bộ đệm alpha vuông để raster hóa hình vector đơn giản.</summary>
    public class IconCanvas
    {
        readonly int _n;
        readonly float[] _a;

        public IconCanvas(int size)
        {
            _n = size;
            _a = new float[size * size];
        }

        void Put(int x, int y, float a)
        {
            if (x < 0 || y < 0 || x >= _n || y >= _n) return;
            int i = y * _n + x;
            if (a > _a[i]) _a[i] = a;
        }

        /// <summary>Đoạn thẳng dày `w` (đơn vị hộp 0..1), đầu tròn. Chỉ duyệt pixel trong khung bao của đoạn.</summary>
        public void Line(Vector2 a, Vector2 b, float w)
        {
            Vector2 pa = a * _n, pb = b * _n;
            float r = w * _n * 0.5f;
            int x0 = Mathf.FloorToInt(Mathf.Min(pa.x, pb.x) - r - 1), x1 = Mathf.CeilToInt(Mathf.Max(pa.x, pb.x) + r + 1);
            int y0 = Mathf.FloorToInt(Mathf.Min(pa.y, pb.y) - r - 1), y1 = Mathf.CeilToInt(Mathf.Max(pa.y, pb.y) + r + 1);
            Vector2 ab = pb - pa;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - pa, ab) / len2);
                float d = Vector2.Distance(p, pa + t * ab);
                Put(x, y, Mathf.Clamp01(r - d + 0.5f));
            }
        }

        public void Polyline(float w, params Vector2[] pts)
        {
            for (int i = 1; i < pts.Length; i++) Line(pts[i - 1], pts[i], w);
        }

        /// <summary>Cung tròn từ góc a0 tới a1 (độ, ngược chiều kim đồng hồ nếu a1 &gt; a0).</summary>
        public void Arc(Vector2 c, float r, float a0, float a1, float w)
        {
            int n = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 6f));
            Vector2 prev = c + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * r;
            for (int i = 1; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                Line(prev, p, w);
                prev = p;
            }
        }

        public void Ring(Vector2 c, float r, float w) => Arc(c, r, 0f, 360f, w);

        public void Disc(Vector2 c, float r)
        {
            Vector2 pc = c * _n;
            float pr = r * _n;
            for (int y = Mathf.FloorToInt(pc.y - pr - 1); y <= Mathf.CeilToInt(pc.y + pr + 1); y++)
            for (int x = Mathf.FloorToInt(pc.x - pr - 1); x <= Mathf.CeilToInt(pc.x + pr + 1); x++)
                Put(x, y, Mathf.Clamp01(pr - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), pc) + 0.5f));
        }

        /// <summary>Tô đa giác (bắn tia, lấy mẫu 3x3 mỗi pixel để khử răng cưa).</summary>
        public void Polygon(params Vector2[] poly)
        {
            Vector2 min = poly[0], max = poly[0];
            foreach (var p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            for (int y = Mathf.FloorToInt(min.y * _n) - 1; y <= Mathf.CeilToInt(max.y * _n) + 1; y++)
            for (int x = Mathf.FloorToInt(min.x * _n) - 1; x <= Mathf.CeilToInt(max.x * _n) + 1; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                    if (Inside(new Vector2((x + (sx + 0.5f) / 3f) / _n, (y + (sy + 0.5f) / 3f) / _n), poly)) inside++;
                if (inside > 0) Put(x, y, inside / 9f);
            }
        }

        static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        public void Star(Vector2 c, float rOut, float rIn)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? rOut : rIn);
            }
            Polygon(pts);
        }

        public void RoundRectOutline(Vector2 min, Vector2 max, float w)
        {
            Polyline(w, min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y), min);
        }

        public void RoundRectFill(Vector2 min, Vector2 max)
        {
            Polygon(min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y));
        }

        public Sprite ToSprite(string name)
        {
            var tex = new Texture2D(_n, _n, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[_n * _n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(_a[i] * 255f));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, _n, _n), new Vector2(0.5f, 0.5f), _n);
        }
    }
}
