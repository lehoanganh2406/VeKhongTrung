using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>Biểu cảm của linh vật Bi Bút Chì.</summary>
    public enum MascotMood { Happy, Cheer, Surprised, Sad }

    /// <summary>
    /// Linh vật GỐC "Bi Bút Chì" vẽ bằng code (KidCanvas): cây bút chì vàng nhỏ đứng trên ngòi, mắt to tròn, má hồng,
    /// đội "mũ" là cục tẩy hồng. Tách lớp cùng kích thước (256×384, ghép chồng khít nhau) để MascotView đổi biểu cảm
    /// và chớp mắt mà không cần vẽ lại: Bi_Body (thân, ngòi, chân, má) · Bi_Arms_* (tay theo tư thế) · Bi_Eyes_* · Bi_Mouth_*.
    /// Xuất PNG vào Assets/Art/UI/Kid (thay được bằng hình vẽ tay của bạn, cùng tên).
    /// </summary>
    public static class MascotArt
    {
        public const int W = 256, H = 384;
        static readonly Color Ink = KidPalette.Ink;
        static readonly Color Mouth = KidPalette.Hex("#8C2F45");
        static readonly Color Tongue = KidPalette.Hex("#FF7F9E");
        static Dictionary<string, Func<KidCanvas>> _painters;

        public static Dictionary<string, Func<KidCanvas>> Painters
        {
            get
            {
                if (_painters != null) return _painters;
                _painters = new Dictionary<string, Func<KidCanvas>>
                {
                    ["Bi_Body"] = Body,
                    ["Bi_Arms_Down"] = () => Arms(new Vector2(46, 128), new Vector2(210, 128)),
                    ["Bi_Arms_Up"] = () => Arms(new Vector2(36, 272), new Vector2(220, 272)),
                    ["Bi_Arms_Out"] = () => Arms(new Vector2(22, 214), new Vector2(234, 214)),
                    ["Bi_Arms_Droop"] = () => Arms(new Vector2(62, 116), new Vector2(194, 116)),
                    ["Bi_Arms_Wave"] = () => Arms(new Vector2(46, 128), new Vector2(222, 280)),
                    ["Bi_Eyes_Open"] = () => Eyes(EyeKind.Open),
                    ["Bi_Eyes_Closed"] = () => Eyes(EyeKind.Closed),
                    ["Bi_Eyes_Wide"] = () => Eyes(EyeKind.Wide),
                    ["Bi_Eyes_Sad"] = () => Eyes(EyeKind.Sad),
                    ["Bi_Mouth_Smile"] = MouthSmile,
                    ["Bi_Mouth_Open"] = MouthOpen,
                    ["Bi_Mouth_O"] = MouthO,
                    ["Bi_Mouth_Frown"] = MouthFrown,
                };
                return _painters;
            }
        }

        public static IEnumerable<string> Names => Painters.Keys;
        public static KidCanvas Paint(string name) => Painters.TryGetValue(name, out var p) ? p() : null;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>Sprite theo tên: PNG trong theme nếu có, không thì vẽ bằng code (PPU 200 → cao 192 đơn vị).</summary>
        public static Sprite Get(string name)
        {
            var th = UIThemeAsset.ActiveOrNull;
            var s = th != null ? th.FindSprite(name) : null;
            if (s != null) return s;
            if (Cache.TryGetValue(name, out s) && s != null) return s;
            var c = Paint(name);
            if (c == null) return null;
            s = Sprite.Create(c.ToTexture(name), new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 200f);
            s.name = name;
            Cache[name] = s;
            return s;
        }

        /// <summary>Tên lớp theo biểu cảm.</summary>
        public static (string arms, string eyes, string mouth) Layers(MascotMood mood)
        {
            switch (mood)
            {
                case MascotMood.Cheer: return ("Bi_Arms_Up", "Bi_Eyes_Closed", "Bi_Mouth_Open");
                case MascotMood.Surprised: return ("Bi_Arms_Out", "Bi_Eyes_Wide", "Bi_Mouth_O");
                case MascotMood.Sad: return ("Bi_Arms_Droop", "Bi_Eyes_Sad", "Bi_Mouth_Frown");
                default: return ("Bi_Arms_Wave", "Bi_Eyes_Open", "Bi_Mouth_Smile");
            }
        }

        static KidCanvas New() => new KidCanvas(W, H) { Wobble = 1f, Seed = 5.1f };

        static Vector2 V(float x, float y) => new Vector2(x, y);

        // ------------------------------------------------------------------ thân

        static KidCanvas Body()
        {
            var c = New();
            const float o = 7f;
            // Chân + giày (sau ngòi)
            foreach (int side in new[] { -1, 1 })
            {
                c.Fill(KidCanvas.Capsule(V(128 + side * 26, 100), V(128 + side * 40, 40), 8.5f), Ink);
                c.FillOutlined(KidCanvas.Ellipse(V(128 + side * 50, 32), V(22, 12)), KidPalette.Hex("#3DA9FC"), Ink, o);
            }
            // Gỗ + ngòi chì (mũi xuống dưới)
            c.FillOutlined(KidCanvas.RoundPolygon(4, V(84, 104), V(172, 104), V(128, 26)), KidPalette.Hex("#F6CB94"), Ink, o);
            c.Fill(KidCanvas.RoundPolygon(3, V(113, 54), V(143, 54), V(128, 26)), KidPalette.Hex("#4A4E69"));
            // Thân vàng lục giác (sọc dọc)
            var body = KidCanvas.RoundRect(new Rect(76, 96, 104, 188), 18);
            c.FillOutlined(body, KidPalette.Yellow, Ink, o);
            c.Wobble = 0.6f;
            c.Fill(KidCanvas.Capsule(V(104, 108), V(104, 272), 5), KidPalette.Hex("#F5C21B"));
            c.Fill(KidCanvas.Capsule(V(152, 108), V(152, 272), 5), KidPalette.Hex("#FFE07A"));
            // Đai kim loại
            c.Wobble = 1f;
            c.FillOutlined(KidCanvas.RoundRect(new Rect(70, 276, 116, 34), 10), KidPalette.Hex("#D5DCE6"), Ink, o);
            c.Fill(KidCanvas.Capsule(V(80, 293), V(176, 293), 3), KidPalette.Hex("#9AA5B6"));
            // Mũ tẩy hồng
            c.FillOutlined(KidCanvas.RoundRect(new Rect(72, 304, 112, 62), 30), KidPalette.Hex("#FF8FB8"), Ink, o);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Capsule(V(92, 348), V(116, 352), 5), new Color(1f, 1f, 1f, 0.7f));
            // Má hồng
            c.Fill(KidCanvas.Ellipse(V(94, 200), V(13, 8)), new Color(1f, 0.45f, 0.6f, 0.55f));
            c.Fill(KidCanvas.Ellipse(V(162, 200), V(13, 8)), new Color(1f, 0.45f, 0.6f, 0.55f));
            return c;
        }

        static KidCanvas Arms(Vector2 handL, Vector2 handR)
        {
            var c = New();
            void Arm(Vector2 shoulder, Vector2 hand)
            {
                c.Fill(KidCanvas.Capsule(shoulder, hand, 7f), Ink);
                c.FillOutlined(KidCanvas.Circle(hand, 12), Color.white, Ink, 6);
            }
            Arm(V(84, 184), handL);
            Arm(V(172, 184), handR);
            return c;
        }

        // ------------------------------------------------------------------ mắt

        enum EyeKind { Open, Closed, Wide, Sad }

        static KidCanvas Eyes(EyeKind kind)
        {
            var c = New();
            foreach (int side in new[] { -1, 1 })
            {
                var e = V(128 + side * 24, 236);
                switch (kind)
                {
                    case EyeKind.Closed:
                        c.Fill(KidCanvas.Arc(e + V(0, 6), 14, 200, 340, 7), Ink);
                        break;
                    case EyeKind.Wide:
                        c.FillOutlined(KidCanvas.Circle(e, 22), Color.white, Ink, 6);
                        c.Fill(KidCanvas.Circle(e, 8), Ink);
                        c.Fill(KidCanvas.Circle(e + V(3, 3), 3), Color.white);
                        c.Fill(KidCanvas.Arc(e + V(0, 22), 18, 50, 130, 6), Ink);
                        break;
                    default:
                        c.FillOutlined(KidCanvas.Circle(e, 19), Color.white, Ink, 6);
                        var look = kind == EyeKind.Sad ? V(0, -6) : V(2, -2);
                        c.Fill(KidCanvas.Circle(e + look, 11), Ink);
                        c.Fill(KidCanvas.Circle(e + look + V(4, 5), 4), Color.white);
                        if (kind == EyeKind.Sad)
                            // lông mày buồn: đầu phía trong (gần mũi) cao hơn
                            c.Fill(KidCanvas.Capsule(e + V(-side * 12, 33), e + V(side * 14, 25), 3.5f), Ink);
                        break;
                }
            }
            return c;
        }

        // ------------------------------------------------------------------ miệng

        static KidCanvas MouthSmile()
        {
            var c = New();
            c.Fill(KidCanvas.Arc(V(128, 208), 17, 205, 335, 7), Ink);
            return c;
        }

        static KidCanvas MouthOpen()
        {
            var c = New();
            var mouth = KidCanvas.Intersect(KidCanvas.Circle(V(128, 206), 22), KidCanvas.RoundRect(new Rect(100, 170, 56, 36), 0));
            c.FillOutlined(mouth, Mouth, Ink, 6);
            c.Wobble = 0.4f;
            c.Fill(KidCanvas.Intersect(KidCanvas.Circle(V(128, 186), 10), KidCanvas.Grow(mouth, -3)), Tongue);
            return c;
        }

        static KidCanvas MouthO()
        {
            var c = New();
            c.FillOutlined(KidCanvas.Ellipse(V(128, 198), V(10, 13)), Mouth, Ink, 6);
            return c;
        }

        static KidCanvas MouthFrown()
        {
            var c = New();
            c.Fill(KidCanvas.Arc(V(128, 186), 15, 35, 145, 7), Ink);
            return c;
        }
    }
}
