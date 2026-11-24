using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Bộ avatar con vật dễ thương vẽ bằng code (KidCanvas), trùng danh sách AVATARS của máy chủ:
    /// mèo, cá, gà con, thỏ, rùa, ốc sên, bướm, chim, cua, sâu. Ảnh 192×192 nền trong suốt (đặt trên nút tròn màu).
    /// Xuất PNG "avatar_&lt;id&gt;" vào Assets/Art/UI/Kid — thay được bằng hình của bạn cùng tên.
    /// </summary>
    public static class AvatarArt
    {
        const int N = 192;
        const float O = 7f;
        static readonly Color Ink = KidPalette.Ink;
        static readonly Color Cheek = new Color(1f, 0.45f, 0.6f, 0.5f);
        static Dictionary<string, Func<KidCanvas>> _painters;

        public static Dictionary<string, Func<KidCanvas>> Painters => _painters ??= new Dictionary<string, Func<KidCanvas>>
        {
            ["avatar_cat"] = Cat, ["avatar_fish"] = Fish, ["avatar_chick"] = Chick, ["avatar_rabbit"] = Rabbit,
            ["avatar_turtle"] = Turtle, ["avatar_snail"] = Snail, ["avatar_butterfly"] = Butterfly, ["avatar_bird"] = Bird,
            ["avatar_crab"] = Crab, ["avatar_caterpillar"] = Caterpillar,
        };

        public static IEnumerable<string> Names => Painters.Keys;
        public static KidCanvas Paint(string name) => Painters.TryGetValue(name, out var p) ? p() : null;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        public static Sprite Get(string id)
        {
            string name = "avatar_" + id;
            var th = UIThemeAsset.ActiveOrNull;
            var s = th != null ? th.FindSprite(name) : null;
            if (s != null) return s;
            if (Cache.TryGetValue(name, out s) && s != null) return s;
            var c = Paint(name);
            if (c == null) return null;
            s = Sprite.Create(c.ToTexture(name), new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 200f);
            s.name = name;
            Cache[name] = s;
            return s;
        }

        static KidCanvas New() => new KidCanvas(N, N) { Wobble = 1f, Seed = 9.7f };
        static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>Mắt tròn có đốm sáng + má hồng + miệng cười (dùng chung).</summary>
        static void Face(KidCanvas c, Vector2 center, float spread, float eye = 10f, bool cheeks = true, bool smile = true)
        {
            foreach (int s in new[] { -1, 1 })
            {
                var e = center + V(s * spread, 6);
                c.Fill(KidCanvas.Circle(e, eye), Ink);
                c.Fill(KidCanvas.Circle(e + V(3, 3.5f), eye * 0.35f), Color.white);
                if (cheeks) c.Fill(KidCanvas.Ellipse(center + V(s * (spread + 12), -10), V(11, 7)), Cheek);
            }
            if (smile) c.Fill(KidCanvas.Arc(center + V(0, -4), 10, 210, 330, 5), Ink);
        }

        static KidCanvas Cat()
        {
            var c = New();
            var orange = KidPalette.Hex("#FFB36B");
            foreach (int s in new[] { -1, 1 })
            {
                var ear = KidCanvas.RoundPolygon(8, V(96 + s * 30, 120), V(96 + s * 72, 120), V(96 + s * 66, 176));
                c.FillOutlined(ear, orange, Ink, O);
                c.Fill(KidCanvas.RoundPolygon(6, V(96 + s * 44, 128), V(96 + s * 64, 128), V(96 + s * 62, 158)), KidPalette.Hex("#FF9DB8"));
            }
            c.FillOutlined(KidCanvas.Ellipse(V(96, 88), V(74, 64)), orange, Ink, O);
            c.Fill(KidCanvas.Capsule(V(96, 150), V(96, 136), 5), KidPalette.Hex("#F08A3A"));
            Face(c, V(96, 86), 28, 11, true, false);
            c.Fill(KidCanvas.RoundPolygon(3, V(88, 82), V(104, 82), V(96, 72)), KidPalette.Hex("#FF6F91"));
            c.Fill(KidCanvas.Arc(V(88, 70), 8, 240, 360, 4.5f), Ink);
            c.Fill(KidCanvas.Arc(V(104, 70), 8, 180, 300, 4.5f), Ink);
            foreach (int s in new[] { -1, 1 })
                for (int k = 0; k < 2; k++)
                    c.Fill(KidCanvas.Capsule(V(96 + s * 46, 74 + k * 10), V(96 + s * 76, 70 + k * 16), 2.2f), Ink);
            return c;
        }

        static KidCanvas Fish()
        {
            var c = New();
            var blue = KidPalette.Hex("#5EC3FF");
            c.FillOutlined(KidCanvas.RoundPolygon(8, V(130, 96), V(184, 140), V(184, 52)), KidPalette.Hex("#FFB36B"), Ink, O);
            c.FillOutlined(KidCanvas.Ellipse(V(82, 96), V(72, 54)), blue, Ink, O);
            c.FillOutlined(KidCanvas.RoundPolygon(6, V(70, 146), V(112, 142), V(84, 172)), KidPalette.Hex("#FFB36B"), Ink, 6);
            c.Fill(KidCanvas.Arc(V(100, 96), 30, 120, 240, 5), KidPalette.Hex("#3D9AD6"));
            c.Fill(KidCanvas.Circle(V(52, 106), 11), Ink);
            c.Fill(KidCanvas.Circle(V(55, 110), 4), Color.white);
            c.Fill(KidCanvas.Ellipse(V(40, 84), V(10, 6)), Cheek);
            c.Fill(KidCanvas.Arc(V(30, 92), 9, 220, 320, 4.5f), Ink);
            foreach (var b in new[] { V(30, 150), V(44, 172) })
                c.Stroke(KidCanvas.Circle(b, 7), 3.5f, KidPalette.Hex("#3D9AD6"));
            return c;
        }

        static KidCanvas Chick()
        {
            var c = New();
            var yellow = KidPalette.Hex("#FFDF5E");
            c.FillOutlined(KidCanvas.Ellipse(V(70, 160), V(10, 18), -20), yellow, Ink, 6);
            c.FillOutlined(KidCanvas.Ellipse(V(92, 166), V(10, 20), 10), yellow, Ink, 6);
            c.FillOutlined(KidCanvas.Circle(V(96, 90), 72), yellow, Ink, O);
            foreach (int s in new[] { -1, 1 })
                c.FillOutlined(KidCanvas.Ellipse(V(96 + s * 70, 76), V(16, 26), s * 30), KidPalette.Hex("#FFCF2E"), Ink, 6);
            Face(c, V(96, 96), 26, 10, true, false);
            c.FillOutlined(KidCanvas.RoundPolygon(4, V(80, 86), V(112, 86), V(96, 66)), KidPalette.Hex("#FF9A3D"), Ink, 5);
            return c;
        }

        static KidCanvas Rabbit()
        {
            var c = New();
            var white = KidPalette.Hex("#F6F7FB");
            foreach (int s in new[] { -1, 1 })
            {
                var ear = KidCanvas.Ellipse(V(96 + s * 26, 146), V(18, 44), -s * 8);
                c.FillOutlined(ear, white, Ink, O);
                c.Fill(KidCanvas.Ellipse(V(96 + s * 26, 146), V(8, 30), -s * 8), KidPalette.Hex("#FFB3C9"));
            }
            c.FillOutlined(KidCanvas.Ellipse(V(96, 76), V(70, 60)), white, Ink, O);
            Face(c, V(96, 78), 26, 10, true, false);
            c.Fill(KidCanvas.Ellipse(V(96, 72), V(8, 6)), KidPalette.Hex("#FF6F91"));
            c.Fill(KidCanvas.Arc(V(89, 62), 7, 250, 360, 4f), Ink);
            c.Fill(KidCanvas.Arc(V(103, 62), 7, 180, 290, 4f), Ink);
            c.FillOutlined(KidCanvas.RoundRect(new Rect(89, 44, 14, 12), 3), Color.white, Ink, 4);
            return c;
        }

        static KidCanvas Turtle()
        {
            var c = New();
            var green = KidPalette.Hex("#8EDC7A");
            c.FillOutlined(KidCanvas.Circle(V(150, 112), 32), green, Ink, O);
            c.Fill(KidCanvas.Circle(V(158, 118), 7), Ink);
            c.Fill(KidCanvas.Circle(V(160, 121), 2.6f), Color.white);
            c.Fill(KidCanvas.Arc(V(156, 104), 9, 220, 330, 4f), Ink);
            c.Fill(KidCanvas.Ellipse(V(170, 102), V(7, 5)), Cheek);
            foreach (var f in new[] { V(48, 46), V(118, 46) })
                c.FillOutlined(KidCanvas.Ellipse(f, V(16, 12)), green, Ink, 6);
            var shell = KidCanvas.Intersect(KidCanvas.Ellipse(V(82, 72), V(70, 66)), KidCanvas.RoundRect(new Rect(0, 50, 192, 142), 0));
            c.FillOutlined(KidCanvas.Union(shell, KidCanvas.RoundRect(new Rect(14, 46, 136, 20), 10)), KidPalette.Hex("#4FB56A"), Ink, O);
            c.Wobble = 0.6f;
            foreach (var p in new[] { V(82, 96), V(52, 72), V(112, 72) })
                c.FillOutlined(KidCanvas.RoundPolygon(4, p + V(-16, -8), p + V(16, -8), p + V(18, 10), p + V(0, 20), p + V(-18, 10)), KidPalette.Hex("#7ACB6E"), KidPalette.Hex("#2E8048"), 4);
            return c;
        }

        static KidCanvas Snail()
        {
            var c = New();
            var body = KidPalette.Hex("#C9E77A");
            c.FillOutlined(KidCanvas.Union(KidCanvas.RoundRect(new Rect(18, 30, 160, 34), 17), KidCanvas.Circle(V(150, 70), 28)), body, Ink, O);
            foreach (var t in new[] { V(140, 128), V(164, 124) })
            {
                c.Fill(KidCanvas.Capsule(V(150, 90), t, 3), Ink);
                c.Fill(KidCanvas.Circle(t, 7), Ink);
            }
            c.Fill(KidCanvas.Circle(V(146, 76), 6), Ink);
            c.Fill(KidCanvas.Circle(V(162, 76), 6), Ink);
            c.Fill(KidCanvas.Arc(V(154, 64), 8, 220, 320, 4f), Ink);
            c.FillOutlined(KidCanvas.Circle(V(78, 94), 56), KidPalette.Hex("#FFB36B"), Ink, O);
            c.Wobble = 0.6f;
            c.Fill(KidCanvas.Arc(V(78, 94), 36, 0, 270, 7), KidPalette.Hex("#E07A2E"));
            c.Fill(KidCanvas.Arc(V(78, 94), 18, -90, 180, 7), KidPalette.Hex("#E07A2E"));
            return c;
        }

        static KidCanvas Butterfly()
        {
            var c = New();
            var pink = KidPalette.Hex("#FF8FC0");
            var purple = KidPalette.Hex("#B595FF");
            foreach (int s in new[] { -1, 1 })
            {
                c.FillOutlined(KidCanvas.Ellipse(V(96 + s * 46, 122), V(42, 46), s * 15), pink, Ink, O);
                c.FillOutlined(KidCanvas.Ellipse(V(96 + s * 38, 56), V(30, 32), -s * 15), purple, Ink, O);
                c.Fill(KidCanvas.Circle(V(96 + s * 50, 128), 13), new Color(1, 1, 1, 0.75f));
                c.Fill(KidCanvas.Capsule(V(96 + s * 6, 150), V(96 + s * 26, 182), 3), Ink);
                c.Fill(KidCanvas.Circle(V(96 + s * 26, 182), 6), Ink);
            }
            c.FillOutlined(KidCanvas.Capsule(V(96, 50), V(96, 140), 14), KidPalette.Hex("#6B5B95"), Ink, 6);
            c.Fill(KidCanvas.Circle(V(90, 130), 4.5f), Color.white);
            c.Fill(KidCanvas.Circle(V(102, 130), 4.5f), Color.white);
            return c;
        }

        static KidCanvas Bird()
        {
            var c = New();
            var blue = KidPalette.Hex("#6CC4FF");
            c.FillOutlined(KidCanvas.RoundPolygon(6, V(150, 120), V(186, 150), V(180, 104)), KidPalette.Hex("#3DA9FC"), Ink, 6);
            c.FillOutlined(KidCanvas.Circle(V(92, 92), 70), blue, Ink, O);
            c.Fill(KidCanvas.Ellipse(V(92, 70), V(44, 34)), KidPalette.Hex("#D9F0FF"));
            c.FillOutlined(KidCanvas.Ellipse(V(140, 84), V(26, 18), 25), KidPalette.Hex("#3DA9FC"), Ink, 6);
            c.FillOutlined(KidCanvas.Capsule(V(84, 160), V(96, 172), 6), KidPalette.Hex("#3DA9FC"), Ink, 5);
            Face(c, V(80, 104), 22, 9, true, false);
            c.FillOutlined(KidCanvas.RoundPolygon(4, V(70, 98), V(92, 98), V(81, 80)), KidPalette.Hex("#FFB627"), Ink, 5);
            return c;
        }

        static KidCanvas Crab()
        {
            var c = New();
            var red = KidPalette.Hex("#FF7A6B");
            foreach (int s in new[] { -1, 1 })
            {
                c.Fill(KidCanvas.Capsule(V(96 + s * 50, 84), V(96 + s * 74, 120), 6), Ink);
                var claw = KidCanvas.Subtract(KidCanvas.Circle(V(96 + s * 74, 134), 22), KidCanvas.RoundPolygon(2, V(96 + s * 74, 132), V(96 + s * 66, 160), V(96 + s * 86, 160)));
                c.FillOutlined(claw, red, Ink, 6);
                for (int k = 0; k < 3; k++)
                    c.Fill(KidCanvas.Capsule(V(96 + s * 50, 54 - k * 4), V(96 + s * 78, 34 - k * 10), 4), Ink);
                c.Fill(KidCanvas.Capsule(V(96 + s * 18, 110), V(96 + s * 22, 140), 4), Ink);
                c.FillOutlined(KidCanvas.Circle(V(96 + s * 22, 146), 13), Color.white, Ink, 5);
                c.Fill(KidCanvas.Circle(V(96 + s * 22, 145), 6), Ink);
            }
            c.FillOutlined(KidCanvas.Ellipse(V(96, 74), V(64, 46)), red, Ink, O);
            c.Fill(KidCanvas.Arc(V(96, 80), 12, 210, 330, 5), Ink);
            c.Fill(KidCanvas.Ellipse(V(62, 70), V(10, 6)), Cheek);
            c.Fill(KidCanvas.Ellipse(V(130, 70), V(10, 6)), Cheek);
            return c;
        }

        static KidCanvas Caterpillar()
        {
            var c = New();
            var green = KidPalette.Hex("#8EDC7A");
            var greenB = KidPalette.Hex("#B5EB8C");
            for (int i = 0; i < 3; i++)   // đốt thân từ đuôi tới đầu
                c.FillOutlined(KidCanvas.Circle(V(32 + i * 28, 58 + (i % 2) * 12), 26), i % 2 == 0 ? greenB : green, Ink, O);
            c.FillOutlined(KidCanvas.Circle(V(140, 98), 44), green, Ink, O);
            foreach (int s in new[] { -1, 1 })
            {
                c.Fill(KidCanvas.Capsule(V(140 + s * 14, 136), V(140 + s * 26, 168), 3.5f), Ink);
                c.Fill(KidCanvas.Circle(V(140 + s * 26, 168), 7), KidPalette.Hex("#FF6FA5"));
            }
            Face(c, V(140, 96), 16, 8, true, true);
            return c;
        }
    }
}
