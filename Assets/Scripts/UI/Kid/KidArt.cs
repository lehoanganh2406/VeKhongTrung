using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Sprite giao diện trẻ em vẽ bằng code (KidCanvas) — trình sinh scene xuất ra PNG trong Assets/Art/UI/Kid (thay được
    /// bằng hình của bạn: ghi đè file PNG hoặc kéo sprite vào UITheme.asset → Icons cùng tên).
    ///
    /// Sprite "tô màu được" vẽ bằng thang XÁM: Image.color nhân vào → mặt nút = màu nút, viền/đáy = cùng tông đậm hơn
    /// (xám 0.62 / 0.78). Nhờ vậy MỘT sprite nút kẹo dẻo dùng cho mọi màu, đổi màu trong theme/Inspector là xong.
    /// Ảnh vẽ ở độ phân giải ×2 (PPU 200) → sắc nét trên màn hình mật độ cao; số đo trong chú thích là đơn vị canvas.
    /// </summary>
    public static class KidArt
    {
        public struct Spec
        {
            public string Name;
            public int W, H;
            public float Ppu;
            public Vector4 Border;   // trái, dưới, phải, trên (pixel ảnh) — 9-slice
            public Func<KidCanvas> Paint;
        }

        const float S = 2f;   // pixel ảnh / đơn vị canvas
        static readonly Color Line = new Color(0.62f, 0.62f, 0.62f);   // viền (thang xám, nhân màu)
        static readonly Color Lip = new Color(0.78f, 0.78f, 0.78f);    // đáy nút kẹo
        static readonly Color Face = new Color(0.93f, 0.93f, 0.93f);

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static Dictionary<string, Spec> _specs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>Kích thước chuẩn (đơn vị canvas): bán kính bo nút 28, viền 5, đáy kẹo 8.</summary>
        public const float CandyRadius = 28f, CandyOutline = 5f, CandyLip = 8f;

        public static IReadOnlyDictionary<string, Spec> Specs
        {
            get
            {
                if (_specs != null) return _specs;
                _specs = new Dictionary<string, Spec>();
                void Add(string n, int w, int h, Func<KidCanvas> p, float border = 0f, float ppu = 200f, Vector4? b4 = null) =>
                    _specs[n] = new Spec { Name = n, W = w, H = h, Ppu = ppu, Paint = p, Border = b4 ?? new Vector4(border, border, border, border) };

                Add("Candy", 160, 160, PaintCandy, 0f, 200f, new Vector4(64, 76, 64, 64));
                Add("CandyCircle", 192, 192, PaintCandyCircle);
                Add("Card", 192, 192, () => PaintCard(false), 72f);
                Add("CardRim", 192, 192, PaintCardRim, 72f);
                Add("Panel", 192, 192, () => PaintCard(true), 72f);
                Add("Bubble", 160, 160, PaintBubble, 56f);
                Add("BubbleTail", 96, 96, PaintBubbleTail);
                Add("Pill", 120, 60, () => PaintPill(false), 30f, 100f);
                Add("PillOutlined", 120, 60, () => PaintPill(true), 30f, 100f);
                Add("CheckBox", 96, 96, PaintCheckBox, 32f, 200f);
                Add("StarGold", 192, 192, () => PaintStar(true));
                Add("StarEmpty", 192, 192, () => PaintStar(false));
                Add("LockBadge", 160, 160, PaintLock);
                Add("Crown", 192, 160, PaintCrown);
                Add("Cloud", 320, 160, PaintCloud);
                Add("Sky", 8, 256, PaintSky, 0f, 100f);
                Add("Balloon", 200, 250, PaintBalloon);
                Add("Shine", 96, 96, PaintShine);
                Add("Basket", 160, 110, PaintBasket);
                Add("Paper", 192, 192, PaintPaper, 64f);
                Add("Tape", 128, 48, PaintTape);
                Add("Crayon", 320, 80, PaintCrayon, 0f, 200f, new Vector4(70, 0, 110, 0));
                Add("PathDot", 64, 64, PaintPathDot);
                Add("RadarRings", 256, 256, PaintRadarRings);
                Add("RadarSweep", 256, 256, PaintRadarSweep);
                Add("SwitchKnob", 128, 128, PaintKnob);
                Add("RingTrack", 256, 256, () => PaintRing(0.78f), 0f, 200f);
                Add("RingFill", 256, 256, () => PaintRing(1f), 0f, 200f);
                Add("Island", 400, 220, PaintIsland);
                Add("Podium", 160, 160, PaintCandy, 0f, 200f, new Vector4(64, 76, 64, 64));
                return _specs;
            }
        }

        public static IEnumerable<string> Names => Specs.Keys;

        /// <summary>Sprite theo tên: PNG trong theme nếu có, không thì vẽ bằng code.</summary>
        public static Sprite Get(string name)
        {
            var th = UIThemeAsset.ActiveOrNull;
            var s = th != null ? th.FindSprite(name) : null;
            return s != null ? s : Procedural(name);
        }

        public static Sprite Procedural(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            if (!Specs.TryGetValue(name, out var spec)) return null;
            var tex = spec.Paint().ToTexture(name);
            s = Sprite.Create(tex, new Rect(0, 0, spec.W, spec.H), new Vector2(0.5f, 0.5f), spec.Ppu, 0, SpriteMeshType.FullRect, spec.Border);
            s.name = name;
            Cache[name] = s;
            return s;
        }

        /// <summary>Vẽ sprite ra canvas (trình sinh scene / công cụ xem trước).</summary>
        public static KidCanvas Paint(string name) => Specs.TryGetValue(name, out var spec) ? spec.Paint() : null;

        // ------------------------------------------------------------------ nút kẹo dẻo

        /// <summary>
        /// Nút "kẹo dẻo 3D": khối đáy (xám 0.78) lệch xuống 8 đv dưới mặt nút (xám 0.93), viền dày 5 đv (xám 0.62),
        /// vệt bóng trắng phía trên. 9-slice: góc 32 đv, đáy 38 đv.
        /// </summary>
        static KidCanvas PaintCandy()
        {
            var c = new KidCanvas(160, 160) { Wobble = 0.6f };
            float o = CandyOutline * S, lip = CandyLip * S, r = CandyRadius * S;
            var outer = KidCanvas.RoundRect(new Rect(o * 0.5f + 1, o * 0.5f + 1, 160 - o - 2, 160 - o - 2), r);
            c.FillOutlined(outer, Lip, Line, o);
            var face = KidCanvas.RoundRect(new Rect(o + 1, lip + o, 160 - 2 * o - 2, 160 - lip - 2 * o - 1), r - o * 0.5f);
            c.Fill(face, Face);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Capsule(new Vector2(r * 0.75f, 160 - o - 13), new Vector2(160 - r * 0.9f, 160 - o - 13), 5.5f), new Color(1f, 1f, 1f, 0.85f));
            return c;
        }

        static KidCanvas PaintCandyCircle()
        {
            var c = new KidCanvas(192, 192) { Wobble = 0.6f };
            float o = CandyOutline * S, lip = CandyLip * S;
            c.FillOutlined(KidCanvas.Circle(new Vector2(96, 96), 96 - o * 0.5f - 2), Lip, Line, o);
            c.Fill(KidCanvas.Circle(new Vector2(96, 96 + lip * 0.5f), 96 - o - 2 - lip * 0.5f), Face);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Arc(new Vector2(96, 96 + lip * 0.5f), 60, 105, 150, 11), new Color(1f, 1f, 1f, 0.85f));
            return c;
        }

        // ------------------------------------------------------------------ thẻ, bảng, bong bóng

        /// <summary>Thẻ trắng bóng đổ mềm (bóng nằm trong lề 12 đv của ảnh); withRim = viền xanh nhạt (bảng/hộp thoại).</summary>
        static KidCanvas PaintCard(bool withRim)
        {
            var c = new KidCanvas(192, 192);
            var body = KidCanvas.RoundRect(new Rect(24, 30, 144, 140), 48);
            c.SoftShadow(body, new Vector2(0, -8), 20, new Color(0.17f, 0.24f, 0.4f, 0.28f));
            c.Wobble = 0.5f;
            if (withRim) c.FillOutlined(body, Color.white, KidPalette.Hex("#CFE3F5"), 10);
            else c.Fill(body, Color.white);
            return c;
        }

        static KidCanvas PaintCardRim()
        {
            var c = new KidCanvas(192, 192) { Wobble = 0.7f };
            c.Stroke(KidCanvas.RoundRect(new Rect(24, 30, 144, 140), 48), 10, Color.white);
            return c;
        }

        static KidCanvas PaintBubble()
        {
            var c = new KidCanvas(160, 160) { Wobble = 0.8f };
            c.SoftShadow(KidCanvas.RoundRect(new Rect(12, 14, 136, 134), 44), new Vector2(0, -6), 10, new Color(0.17f, 0.24f, 0.4f, 0.2f));
            c.FillOutlined(KidCanvas.RoundRect(new Rect(12, 14, 136, 134), 44), Color.white, KidPalette.Ink, 8);
            return c;
        }

        /// <summary>Đuôi bong bóng (chỉ xuống-trái); phần trên trắng đặt chồng lên viền dưới của bong bóng.</summary>
        static KidCanvas PaintBubbleTail()
        {
            var c = new KidCanvas(96, 96) { Wobble = 0.8f };
            var tri = KidCanvas.RoundPolygon(4, new Vector2(20, 100), new Vector2(84, 100), new Vector2(50, 50), new Vector2(10, 8));
            c.FillOutlined(tri, Color.white, KidPalette.Ink, 8);
            c.Wobble = 0f;
            c.Fill(KidCanvas.RoundRect(new Rect(28, 80, 46, 18), 2), Color.white);
            return c;
        }

        static KidCanvas PaintPill(bool outlined)
        {
            var c = new KidCanvas(120, 60) { Wobble = 0.4f };
            var pill = KidCanvas.RoundRect(new Rect(2, 2, 116, 56), 28);
            if (outlined) c.FillOutlined(pill, Face, Line, 6);
            else c.Fill(pill, Color.white);
            return c;
        }

        /// <summary>Ô đánh dấu: vuông bo góc, mặt sáng + viền đậm (thang xám → Image.color tô màu).</summary>
        static KidCanvas PaintCheckBox()
        {
            var c = new KidCanvas(96, 96) { Wobble = 0.3f };
            c.FillOutlined(KidCanvas.RoundRect(new Rect(3, 3, 90, 90), 20), Face, Line, 7);
            return c;
        }

        // ------------------------------------------------------------------ sao, khóa, vương miện

        static KidCanvas PaintStar(bool gold)
        {
            var c = new KidCanvas(192, 192) { Wobble = 0.8f };
            var ctr = new Vector2(96, 90);
            var star = KidCanvas.Star(ctr, 86, 40, 9f);
            if (gold)
            {
                c.SoftShadow(star, new Vector2(0, -5), 6, new Color(0.6f, 0.35f, 0f, 0.25f));
                c.FillOutlined(star, KidPalette.Gold, KidPalette.Hex("#E8892A"), 10);
                c.Wobble = 0f;
                c.Fill(KidCanvas.Star(ctr + new Vector2(-6, 8), 46, 22, 6f), new Color(1f, 0.93f, 0.55f, 0.9f));
                c.Fill(KidCanvas.Ellipse(ctr + new Vector2(-14, 24), new Vector2(10, 6), 35), new Color(1, 1, 1, 0.95f));
            }
            else c.FillOutlined(star, KidPalette.Hex("#E3EBF5"), KidPalette.Locked, 10);
            return c;
        }

        static KidCanvas PaintLock()
        {
            var c = new KidCanvas(160, 160) { Wobble = 0.7f };
            var shackleColor = KidPalette.Hex("#7D8696");
            c.Fill(KidCanvas.Arc(new Vector2(80, 92), 32, 0, 180, 16), shackleColor);
            c.Fill(KidCanvas.Capsule(new Vector2(48, 92), new Vector2(48, 72), 8), shackleColor);
            c.Fill(KidCanvas.Capsule(new Vector2(112, 92), new Vector2(112, 72), 8), shackleColor);
            var body = KidCanvas.RoundRect(new Rect(26, 12, 108, 80), 20);
            c.FillOutlined(body, KidPalette.Hex("#C9D1DC"), shackleColor, 9);
            c.Fill(KidCanvas.Circle(new Vector2(80, 58), 11), KidPalette.Hex("#5F6878"));
            c.Fill(KidCanvas.Capsule(new Vector2(80, 54), new Vector2(80, 34), 5), KidPalette.Hex("#5F6878"));
            return c;
        }

        static KidCanvas PaintCrown()
        {
            var c = new KidCanvas(192, 160) { Wobble = 0.8f };
            var crown = KidCanvas.RoundPolygon(6, new Vector2(30, 28), new Vector2(162, 28), new Vector2(176, 118),
                new Vector2(130, 76), new Vector2(96, 132), new Vector2(62, 76), new Vector2(16, 118));
            var edge = KidPalette.Hex("#D98E04");
            c.FillOutlined(crown, KidPalette.Gold, edge, 9);
            foreach (var p in new[] { new Vector2(16, 120), new Vector2(96, 136), new Vector2(176, 120) })
                c.FillOutlined(KidCanvas.Circle(p, 12), KidPalette.Hex("#FF6FA5"), edge, 6);
            c.FillOutlined(KidCanvas.RoundRect(new Rect(28, 22, 136, 24), 10), KidPalette.Hex("#FFB627"), edge, 6);
            return c;
        }

        // ------------------------------------------------------------------ bầu trời, mây, khinh khí cầu, đảo

        static KidCanvas PaintSky()
        {
            var c = new KidCanvas(8, 256);
            c.VerticalGradient(KidPalette.SkyBottom, KidPalette.SkyTop);
            return c;
        }

        static KidCanvas PaintCloud()
        {
            var c = new KidCanvas(320, 160) { Wobble = 1.2f };
            var cloud = KidCanvas.Union(
                KidCanvas.Circle(new Vector2(100, 70), 52), KidCanvas.Circle(new Vector2(165, 92), 64),
                KidCanvas.Circle(new Vector2(232, 72), 48), KidCanvas.RoundRect(new Rect(56, 22, 214, 60), 30));
            c.FillOutlined(cloud, Color.white, KidPalette.Hex("#D6EEFF"), 6);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Intersect(KidCanvas.Grow(cloud, -3), KidCanvas.RoundRect(new Rect(0, 0, 320, 44), 0)), KidPalette.Hex("#EEF8FF"));
            return c;
        }

        /// <summary>Khinh khí cầu (thang xám, tô màu chủ đề) + dây; giỏ là sprite Basket riêng (màu cố định).</summary>
        static KidCanvas PaintBalloon()
        {
            var c = new KidCanvas(200, 250) { Wobble = 1f };
            var body = KidCanvas.Union(KidCanvas.Ellipse(new Vector2(100, 152), new Vector2(86, 92)), KidCanvas.RoundPolygon(12,
                new Vector2(22, 128), new Vector2(178, 128), new Vector2(116, 50), new Vector2(84, 50)));
            c.FillOutlined(body, Face, Line, 10);
            // múi bóng: hai đường cong dọc
            c.Wobble = 0.6f;
            c.Stroke(KidCanvas.Ellipse(new Vector2(100, 150), new Vector2(40, 90)), 6, Lip);
            c.Fill(KidCanvas.RoundRect(new Rect(84, 30, 32, 26), 6), Line);
            c.Fill(KidCanvas.Capsule(new Vector2(90, 30), new Vector2(80, 4), 2.5f), Line);
            c.Fill(KidCanvas.Capsule(new Vector2(110, 30), new Vector2(120, 4), 2.5f), Line);
            return c;
        }

        static KidCanvas PaintShine()
        {
            var c = new KidCanvas(96, 96);
            c.Fill(KidCanvas.Ellipse(new Vector2(48, 48), new Vector2(40, 22), 40), new Color(1f, 1f, 1f, 0.75f));
            return c;
        }

        static KidCanvas PaintBasket()
        {
            var c = new KidCanvas(160, 110) { Wobble = 0.9f };
            var brown = KidPalette.Hex("#C98B4E");
            var dark = KidPalette.Hex("#8A5A2B");
            var basket = KidCanvas.RoundPolygon(10, new Vector2(10, 100), new Vector2(150, 100), new Vector2(130, 8), new Vector2(30, 8));
            c.FillOutlined(basket, brown, dark, 8);
            c.Wobble = 0.4f;
            for (int i = 0; i < 3; i++) c.Fill(KidCanvas.Capsule(new Vector2(28 + i * 3, 30 + i * 24), new Vector2(132 - i * 3, 30 + i * 24), 2.5f), dark);
            c.FillOutlined(KidCanvas.RoundRect(new Rect(4, 86, 152, 20), 10), KidPalette.Hex("#E0A86A"), dark, 6);
            return c;
        }

        /// <summary>Hòn đảo nổi: cỏ xanh trên, đất nâu dưới (nút chế độ chơi lớn ở menu).</summary>
        static KidCanvas PaintIsland()
        {
            var c = new KidCanvas(400, 220) { Wobble = 1.3f };
            var dirt = KidCanvas.RoundPolygon(16, new Vector2(20, 150), new Vector2(380, 150), new Vector2(290, 30), new Vector2(200, 8), new Vector2(110, 30));
            c.SoftShadow(dirt, new Vector2(0, -10), 18, new Color(0.17f, 0.24f, 0.4f, 0.18f));
            c.FillOutlined(dirt, KidPalette.Hex("#D9A066"), KidPalette.Hex("#9C6B3C"), 8);
            c.Wobble = 0.8f;
            c.Fill(KidCanvas.Capsule(new Vector2(120, 100), new Vector2(170, 100), 6), KidPalette.Hex("#C08A55"));
            c.Fill(KidCanvas.Capsule(new Vector2(220, 70), new Vector2(260, 70), 6), KidPalette.Hex("#C08A55"));
            c.Wobble = 1.3f;
            var grass = KidCanvas.RoundRect(new Rect(10, 136, 380, 62), 31);
            c.FillOutlined(grass, KidPalette.Hex("#7EDB8B"), KidPalette.Hex("#3FA35A"), 8);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Capsule(new Vector2(46, 178), new Vector2(150, 182), 6), new Color(1, 1, 1, 0.55f));
            return c;
        }

        // ------------------------------------------------------------------ giấy vẽ, băng dính, bút sáp

        static KidCanvas PaintPaper()
        {
            var c = new KidCanvas(192, 192);
            var sheet = KidCanvas.RoundRect(new Rect(22, 28, 148, 144), 14);
            c.SoftShadow(sheet, new Vector2(4, -10), 22, new Color(0.17f, 0.24f, 0.4f, 0.32f));
            c.Fill(sheet, Color.white);
            return c;
        }

        static KidCanvas PaintTape()
        {
            var c = new KidCanvas(128, 48);
            c.Fill(KidCanvas.Polygon(new Vector2(4, 6), new Vector2(10, 14), new Vector2(4, 24), new Vector2(10, 34), new Vector2(4, 42),
                new Vector2(124, 42), new Vector2(118, 34), new Vector2(124, 24), new Vector2(118, 14), new Vector2(124, 6)),
                new Color(1f, 0.92f, 0.55f, 0.72f));
            return c;
        }

        /// <summary>Cây bút sáp nằm ngang, mũi bên phải (thang xám → tô màu bút). 9-slice ngang để kéo dài thân.</summary>
        static KidCanvas PaintCrayon()
        {
            var c = new KidCanvas(320, 80) { Wobble = 0.8f };
            var body = KidCanvas.RoundRect(new Rect(6, 10, 230, 60), 18);
            c.FillOutlined(body, Face, Line, 8);
            c.Wobble = 0.5f;
            c.Fill(KidCanvas.RoundRect(new Rect(60, 14, 130, 52), 2), Lip);
            c.Fill(KidCanvas.Capsule(new Vector2(74, 18), new Vector2(74, 62), 3), Line);
            c.Fill(KidCanvas.Capsule(new Vector2(176, 18), new Vector2(176, 62), 3), Line);
            var tip = KidCanvas.RoundPolygon(6, new Vector2(226, 14), new Vector2(226, 66), new Vector2(300, 46), new Vector2(300, 34));
            c.Wobble = 0.8f;
            c.FillOutlined(tip, Face, Line, 8);
            c.Fill(KidCanvas.RoundRect(new Rect(286, 30, 26, 20), 8), Line);
            c.Wobble = 0f;
            c.Fill(KidCanvas.Capsule(new Vector2(30, 56), new Vector2(54, 56), 4), new Color(1, 1, 1, 0.8f));
            return c;
        }

        static KidCanvas PaintPathDot()
        {
            var c = new KidCanvas(64, 64) { Wobble = 0.5f };
            c.FillOutlined(KidCanvas.Circle(new Vector2(32, 32), 24), Color.white, KidPalette.Hex("#9DB4C8"), 6);
            return c;
        }

        // ------------------------------------------------------------------ radar, công tắc, vòng đồng hồ

        static KidCanvas PaintRadarRings()
        {
            var c = new KidCanvas(256, 256) { Wobble = 0.6f };
            var ctr = new Vector2(128, 128);
            c.Fill(KidCanvas.Circle(ctr, 124), new Color(1f, 1f, 1f, 0.55f));
            foreach (float r in new[] { 120f, 84f, 48f })
                c.Stroke(KidCanvas.Circle(ctr, r), 5, new Color(0.24f, 0.66f, 0.99f, 0.6f));
            c.Stroke(KidCanvas.Capsule(new Vector2(128, 10), new Vector2(128, 246), 0.1f), 3, new Color(0.24f, 0.66f, 0.99f, 0.35f));
            c.Stroke(KidCanvas.Capsule(new Vector2(10, 128), new Vector2(246, 128), 0.1f), 3, new Color(0.24f, 0.66f, 0.99f, 0.35f));
            return c;
        }

        static KidCanvas PaintRadarSweep()
        {
            var c = new KidCanvas(256, 256);
            var ctr = new Vector2(128, 128);
            // Quạt 70°: alpha tăng dần theo góc tới cạnh dẫn đầu
            for (int i = 0; i < 14; i++)
            {
                float a0 = 20f + i * 5f;
                var wedge = KidCanvas.Polygon(ctr, ctr + Dir(a0) * 126, ctr + Dir(a0 + 5.5f) * 126);
                c.Fill(wedge, new Color(0.3f, 0.82f, 0.49f, 0.05f + i * 0.035f));
            }
            return c;
        }

        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        static KidCanvas PaintKnob()
        {
            var c = new KidCanvas(128, 128);
            var knob = KidCanvas.Circle(new Vector2(64, 66), 52);
            c.SoftShadow(knob, new Vector2(0, -5), 10, new Color(0.17f, 0.24f, 0.4f, 0.3f));
            c.Wobble = 0.5f;
            c.FillOutlined(knob, Color.white, KidPalette.Hex("#D5DFEA"), 6);
            return c;
        }

        static KidCanvas PaintRing(float gray)
        {
            var c = new KidCanvas(256, 256) { Wobble = 0.6f };
            c.Stroke(KidCanvas.Circle(new Vector2(128, 128), 108), 28, new Color(gray, gray, gray));
            return c;
        }
    }
}
