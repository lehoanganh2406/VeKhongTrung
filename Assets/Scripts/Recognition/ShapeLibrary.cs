using System.Collections.Generic;
using UnityEngine;
using static VeCuChiTay.Recognition.StrokeFont;

namespace VeCuChiTay.Recognition
{
    /// <summary>
    /// Hình mẫu cho bộ nhận dạng $P và để hiển thị hình chuẩn (khung thiết kế khoảng 0..1).
    /// Gồm các hình cơ bản (dùng khi vẽ nhiều nét) và các hình mở rộng:
    /// ngôi sao 5 cánh, trái tim, mũi tên, hình thoi, ngũ giác, lục giác, trăng khuyết, dấu tích,
    /// dấu cộng, đám mây, giọt nước, hình bình hành, nửa hình tròn, dấu bằng, tia chớp, xoắn ốc,
    /// gợn sóng, ziczac, vô cực, mặt cười, ngôi nhà, con cá, mặt trời.
    /// </summary>
    public static class ShapeLibrary
    {
        public delegate Glyph AddGlyph(string id, string symbol, string display, GlyphKind kind, params List<Vector2>[] strokes);

        public static void AddShapes(AddGlyph add)
        {
            Glyph S(string id, string name, params List<Vector2>[] s) => add("S:" + id, name, name, GlyphKind.Shape, s);

            // --- Hình cơ bản (khi vẽ bằng nhiều nét; một nét thì ShapeRecognizer hình học xử lý) ---
            S("line", "Đường thẳng", L(0, 0, 1, 0));
            S("circle", "Hình tròn", Arc(0.5f, 0.5f, 0.5f, 0.5f, 90, 450));
            S("ellipse", "Hình ellipse", Arc(0.5f, 0.25f, 0.5f, 0.25f, 90, 450));
            var tri = S("triangle", "Tam giác", L(0.5f, 0.87f, 0, 0, 1, 0, 0.5f, 0.87f));
            tri.Alternates.Add(new List<List<Vector2>> { L(0.5f, 0.87f, 0, 0), L(0.5f, 0.87f, 1, 0), L(0, 0, 1, 0) });
            var sq = S("square", "Hình vuông", L(0, 1, 1, 1, 1, 0, 0, 0, 0, 1));
            sq.Alternates.Add(new List<List<Vector2>> { L(0, 1, 0, 0), L(0, 1, 1, 1, 1, 0), L(0, 0, 1, 0) });
            var rect = S("rectangle", "Hình chữ nhật", L(0, 0.5f, 1, 0.5f, 1, 0, 0, 0, 0, 0.5f));
            rect.Alternates.Add(new List<List<Vector2>> { L(0, 0.5f, 0, 0), L(0, 0.5f, 1, 0.5f, 1, 0), L(0, 0, 1, 0) });
            S("quad", "Tứ giác", L(0.3f, 0.8f, 0.7f, 0.8f, 1, 0, 0, 0, 0.3f, 0.8f));

            // --- Hình mở rộng ---
            var star = S("star", "Ngôi sao", StarOutline());
            star.Alternates.Add(new List<List<Vector2>> { Pentagram() });
            var heart = S("heart", "Trái tim",
                J(Q(0.5f, 0.72f, 0.3f, 1.05f, 0.05f, 0.82f), Q(0.05f, 0.82f, -0.1f, 0.5f, 0.5f, 0)),
                J(Q(0.5f, 0.72f, 0.7f, 1.05f, 0.95f, 0.82f), Q(0.95f, 0.82f, 1.1f, 0.5f, 0.5f, 0)));
            heart.Alternates.Add(new List<List<Vector2>>
            {
                J(Q(0.5f, 0.72f, 0.3f, 1.05f, 0.05f, 0.82f), Q(0.05f, 0.82f, -0.1f, 0.5f, 0.5f, 0),
                  Q(0.5f, 0, 1.1f, 0.5f, 0.95f, 0.82f), Q(0.95f, 0.82f, 0.7f, 1.05f, 0.5f, 0.72f)),
            });
            var arrow = S("arrow", "Mũi tên", L(0, 0.5f, 1, 0.5f), L(0.7f, 0.8f, 1, 0.5f, 0.7f, 0.2f));
            arrow.Alternates.Add(new List<List<Vector2>> { L(0, 0.5f, 1, 0.5f, 0.7f, 0.8f), L(1, 0.5f, 0.7f, 0.2f) });
            S("diamond", "Hình thoi", L(0.35f, 1, 0.7f, 0.5f, 0.35f, 0, 0, 0.5f, 0.35f, 1));
            S("pentagon", "Ngũ giác", Polygon(5));
            S("hexagon", "Lục giác", Polygon(6));
            S("crescent", "Trăng khuyết", J(Arc(0.5f, 0.5f, 0.5f, 0.5f, 60, 300), Arc(0.85f, 0.5f, 0.44f, 0.44f, 257, 103)));
            S("check", "Dấu tích", L(0, 0.45f, 0.35f, 0, 1, 0.9f));
            S("plus", "Dấu cộng", L(0.5f, 1, 0.5f, 0), L(0, 0.5f, 1, 0.5f));
            S("cloud", "Đám mây", Cloud());
            S("drop", "Giọt nước", J(Q(0.5f, 1, 0.65f, 0.7f, 0.8f, 0.35f), Arc(0.5f, 0.35f, 0.3f, 0.32f, 0, -180),
                Q(0.2f, 0.35f, 0.35f, 0.7f, 0.5f, 1)));

            // --- Hình phong phú hơn (bé hay vẽ) ---
            S("parallelogram", "Hình bình hành", L(0.3f, 0.7f, 1, 0.7f, 0.7f, 0, 0, 0, 0.3f, 0.7f));
            S("semicircle", "Nửa hình tròn", J(Arc(0.5f, 0, 0.5f, 0.5f, 180, 0), L(1, 0, 0, 0)));
            S("equals", "Dấu bằng", L(0, 0.62f, 1, 0.62f), L(0, 0.38f, 1, 0.38f));
            S("lightning", "Tia chớp", L(0.62f, 1, 0.2f, 0.45f, 0.58f, 0.5f, 0.32f, 0));
            S("spiral", "Xoắn ốc", Spiral());
            S("wave", "Gợn sóng", Wave());
            S("zigzag", "Ziczac", L(0, 0.3f, 0.2f, 0.7f, 0.4f, 0.3f, 0.6f, 0.7f, 0.8f, 0.3f, 1, 0.7f));
            S("infinity", "Vô cực", Infinity());
            S("smiley", "Mặt cười", Arc(0.5f, 0.5f, 0.5f, 0.5f, 90, 450), L(0.34f, 0.66f, 0.34f, 0.6f), L(0.66f, 0.66f, 0.66f, 0.6f),
                Arc(0.5f, 0.48f, 0.26f, 0.22f, 200, 340));
            var house = S("house", "Ngôi nhà", L(-0.1f, 0.55f, 0.4f, 1, 0.9f, 0.55f), L(0, 0.6f, 0, 0, 0.8f, 0, 0.8f, 0.6f));
            house.Alternates.Add(new List<List<Vector2>> { L(0, 0.6f, 0, 0, 0.8f, 0, 0.8f, 0.6f, 0.4f, 1, 0, 0.6f, 0.8f, 0.6f) });
            S("fish", "Con cá", J(Arc(0.4f, 0.5f, 0.4f, 0.25f, 0, 360), L(0.8f, 0.5f, 1, 0.75f, 1, 0.25f, 0.8f, 0.5f)));
            S("sun", "Mặt trời", Sun());
        }

        /// <summary>Xoắn ốc từ tâm ra ngoài, 2.5 vòng.</summary>
        static List<Vector2> Spiral()
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f * 5f * Mathf.PI, rad = 0.04f + 0.46f * i / 60f;
                r.Add(new Vector2(0.5f + Mathf.Cos(t) * rad, 0.5f + Mathf.Sin(t) * rad));
            }
            return r;
        }

        /// <summary>Gợn sóng: 2 chu kỳ hình sin.</summary>
        static List<Vector2> Wave()
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= 32; i++) { float x = i / 32f; r.Add(new Vector2(x, 0.5f + 0.22f * Mathf.Sin(x * 4f * Mathf.PI))); }
            return r;
        }

        /// <summary>Số 8 nằm ngang (lemniscate Bernoulli), một nét khép kín.</summary>
        static List<Vector2> Infinity()
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= 48; i++)
            {
                float t = i / 48f * 2f * Mathf.PI, s = Mathf.Sin(t), d = 1f + s * s;
                r.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(t) / d, 0.5f + 0.5f * Mathf.Sin(t) * Mathf.Cos(t) / d));
            }
            return r;
        }

        /// <summary>Mặt trời: vòng tròn + 8 tia (mỗi tia một nét).</summary>
        static List<Vector2>[] Sun()
        {
            var s = new List<List<Vector2>> { Arc(0.5f, 0.5f, 0.25f, 0.25f, 90, 450) };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                s.Add(new List<Vector2> { new Vector2(0.5f, 0.5f) + d * 0.34f, new Vector2(0.5f, 0.5f) + d * 0.5f });
            }
            return s.ToArray();
        }

        /// <summary>Viền ngôi sao 5 cánh: 10 đỉnh xen kẽ bán kính ngoài / trong, bắt đầu ở cánh trên cùng.</summary>
        public static List<Vector2> StarOutline()
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI / 2f - i * Mathf.PI / 5f;
                float rad = i % 2 == 0 ? 0.5f : 0.2f;
                r.Add(new Vector2(0.5f + Mathf.Cos(a) * rad, 0.5f + Mathf.Sin(a) * rad));
            }
            return r;
        }

        /// <summary>Ngôi sao vẽ một nét kiểu trẻ em (nối cách một đỉnh của ngũ giác).</summary>
        public static List<Vector2> Pentagram()
        {
            var r = new List<Vector2>();
            for (int k = 0; k <= 5; k++)
            {
                int i = (k * 2) % 5;
                float a = Mathf.PI / 2f + i * 2f * Mathf.PI / 5f;
                r.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            return r;
        }

        /// <summary>Đa giác đều n cạnh, đỉnh đầu ở trên cùng, đi theo chiều kim đồng hồ.</summary>
        public static List<Vector2> Polygon(int n)
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI / 2f - i * 2f * Mathf.PI / n;
                r.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            return r;
        }

        /// <summary>Đám mây: đáy phẳng + 4 bướu tròn, khép kín.</summary>
        static List<Vector2> Cloud() => J(
            L(0.18f, 0.15f, 0.82f, 0.15f),
            Arc(0.82f, 0.32f, 0.17f, 0.17f, -90, 80),
            Arc(0.62f, 0.55f, 0.22f, 0.22f, 10, 160),
            Arc(0.35f, 0.52f, 0.18f, 0.18f, 40, 190),
            Arc(0.18f, 0.32f, 0.16f, 0.17f, 110, 270));
    }
}
