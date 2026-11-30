using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Recognition
{
    public enum GlyphKind { Upper, Lower, Digit, Shape }

    /// <summary>
    /// Một ký tự / hình mẫu: các nét đơn (polyline) theo đúng THỨ TỰ và HƯỚNG nét khi dạy trẻ viết.
    /// Vừa là template cho bộ nhận dạng $P, vừa là hình "chuẩn" để hiển thị / nắn / tô theo.
    /// </summary>
    public class Glyph
    {
        public string Id;        // khóa duy nhất: "U:A", "L:ă", "D:5", "S:star"
        public string Symbol;    // "A", "ă", "5", hoặc tên hình
        public string Display;   // nhãn hiển thị: "Chữ A", "Số 5", "Ngôi sao"
        public GlyphKind Kind;
        public List<List<Vector2>> Strokes;
        /// <summary>Các cách viết khác (chỉ dùng làm template thêm cho $P).</summary>
        public readonly List<List<List<Vector2>>> Alternates = new List<List<List<Vector2>>>();

        public bool IsText => Kind != GlyphKind.Shape;

        public Rect Bounds => VeCuChiTay.Shapes.StrokeMath.BoundsOf(Strokes);

        public override string ToString() => Id;
    }

    /// <summary>
    /// "Phông chữ nét đơn" định nghĩa bằng code.
    /// Hệ tọa độ: đường kẻ dưới (baseline) y = 0, chiều cao chữ in hoa / chữ số = 1,
    /// chiều cao chữ thường (x-height) = 0.6, nét lên (b, d, h, k, l) tới 1, nét xuống (g, p, q, y) tới −0.4.
    /// Quy ước nét theo cách dạy viết: viết từ trên xuống, từ trái sang phải; nét cong của c, o, a, d, q, g
    /// bắt đầu ở phía trên bên phải và đi NGƯỢC chiều kim đồng hồ; dấu mũ, dấu móc, gạch ngang của đ là nét riêng
    /// viết sau cùng.
    /// </summary>
    public static class StrokeFont
    {
        static List<Glyph> _all;
        static Dictionary<string, Glyph> _byId;

        public static IReadOnlyList<Glyph> All { get { Ensure(); return _all; } }

        /// <summary>29 chữ cái tiếng Việt (in thường) theo thứ tự bảng chữ cái.</summary>
        public static readonly string[] VietnameseAlphabet =
        {
            "a", "ă", "â", "b", "c", "d", "đ", "e", "ê", "g", "h", "i", "k", "l", "m", "n",
            "o", "ô", "ơ", "p", "q", "r", "s", "t", "u", "ư", "v", "x", "y",
        };

        /// <summary>
        /// Các nhóm ký tự viết tay gần như giống hệt nhau khi bỏ qua kích thước (bộ nhận dạng $P co về cùng tỉ lệ),
        /// ví dụ O / o / 0 / hình tròn. Khi chấm "đúng/sai" coi các thành viên một nhóm là tương đương.
        /// </summary>
        public static readonly string[][] ConfusableGroups =
        {
            new[] { "U:O", "L:o", "D:0", "S:circle", "S:ellipse" },
            new[] { "U:C", "L:c" }, new[] { "U:S", "L:s" }, new[] { "U:V", "L:v" }, new[] { "U:W", "L:w" },
            new[] { "U:X", "L:x" }, new[] { "U:Z", "L:z" }, new[] { "U:P", "L:p" }, new[] { "L:l", "S:line" },
            new[] { "U:I", "L:l", "D:1", "S:line" },
            new[] { "U:Ô", "L:ô" }, new[] { "U:Ơ", "L:ơ" }, 
        };

        public static Glyph Get(string id)
        {
            Ensure();
            return id != null && _byId.TryGetValue(id, out var g) ? g : null;
        }

        /// <summary>Tìm ký tự: "A" → chữ in hoa, "a"/"ă" → chữ thường, "5" → chữ số.</summary>
        public static Glyph Char(string symbol)
        {
            if (string.IsNullOrEmpty(symbol)) return null;
            char c = symbol[0];
            if (char.IsDigit(c)) return Get("D:" + symbol);
            return Get((char.IsUpper(c) ? "U:" : "L:") + symbol);
        }

        public static bool AreConfusable(string a, string b)
        {
            if (a == b) return true;
            foreach (var g in ConfusableGroups)
                if (System.Array.IndexOf(g, a) >= 0 && System.Array.IndexOf(g, b) >= 0) return true;
            return false;
        }

        static void Ensure()
        {
            if (_all != null) return;
            _all = new List<Glyph>();
            _byId = new Dictionary<string, Glyph>();
            BuildUpper();
            BuildLower();
            BuildDigits();
            ShapeLibrary.AddShapes(Add);
        }

        // ------------------------------------------------------------------ helpers

        static Glyph Add(string id, string symbol, string display, GlyphKind kind, params List<Vector2>[] strokes)
        {
            var g = new Glyph { Id = id, Symbol = symbol, Display = display, Kind = kind, Strokes = new List<List<Vector2>>(strokes) };
            _all.Add(g);
            _byId[id] = g;
            return g;
        }

        static void U(string c, params List<Vector2>[] s) => Add("U:" + c, c, "Chữ " + c, GlyphKind.Upper, s);
        static Glyph Lo(string c, params List<Vector2>[] s) => Add("L:" + c, c, "Chữ " + c, GlyphKind.Lower, s);
        static void D(string c, params List<Vector2>[] s) => Add("D:" + c, c, "Số " + c, GlyphKind.Digit, s);

        /// <summary>Đường gấp khúc qua các cặp (x, y).</summary>
        public static List<Vector2> L(params float[] xy)
        {
            var r = new List<Vector2>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) r.Add(new Vector2(xy[i], xy[i + 1]));
            return r;
        }

        /// <summary>
        /// Cung ellipse tâm (cx, cy), bán trục rx, ry, từ góc a0 tới a1 (độ).
        /// a1 &gt; a0: ngược chiều kim đồng hồ; a1 &lt; a0: cùng chiều kim đồng hồ. Mỗi đoạn ≤ 10°.
        /// </summary>
        public static List<Vector2> Arc(float cx, float cy, float rx, float ry, float a0, float a1)
        {
            int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 10f));
            var r = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
                r.Add(new Vector2(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a)));
            }
            return r;
        }

        /// <summary>Đường cong Bézier bậc 2 qua (x0,y0) → (x2,y2) với điểm điều khiển (x1,y1).</summary>
        public static List<Vector2> Q(float x0, float y0, float x1, float y1, float x2, float y2, int n = 12)
        {
            var r = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                r.Add(new Vector2(u * u * x0 + 2 * u * t * x1 + t * t * x2, u * u * y0 + 2 * u * t * y1 + t * t * y2));
            }
            return r;
        }

        /// <summary>Nối nhiều đoạn thành MỘT nét (bỏ điểm trùng ở chỗ nối).</summary>
        public static List<Vector2> J(params List<Vector2>[] parts)
        {
            var r = new List<Vector2>();
            foreach (var p in parts)
                foreach (var v in p)
                    if (r.Count == 0 || (r[r.Count - 1] - v).sqrMagnitude > 1e-6f) r.Add(v);
            return r;
        }

        /// <summary>Dấu chấm (i, j): một nét rất ngắn.</summary>
        static List<Vector2> Dot(float x, float y) => L(x, y + 0.02f, x, y - 0.02f);

        // Các nét dùng chung
        static List<Vector2> Bowl() => Arc(0.3f, 0.3f, 0.3f, 0.3f, 30f, 390f);              // vòng của a, d, g, q
        static List<Vector2> Hat(float cx, float baseY) => L(cx - 0.18f, baseY, cx, baseY + 0.16f, cx + 0.18f, baseY);
        static List<Vector2> Breve(float cx, float y) => Arc(cx, y + 0.1f, 0.16f, 0.1f, 180f, 360f);

        // ------------------------------------------------------------------ chữ in hoa

        static void BuildUpper()
        {
            U("A", L(0.45f, 1, 0, 0), L(0.45f, 1, 0.9f, 0), L(0.17f, 0.38f, 0.73f, 0.38f));
            U("B", L(0, 1, 0, 0), J(L(0, 1, 0.32f, 1), Arc(0.32f, 0.75f, 0.27f, 0.25f, 90, -90), L(0.32f, 0.5f, 0, 0.5f),
                L(0, 0.5f, 0.37f, 0.5f), Arc(0.37f, 0.25f, 0.3f, 0.25f, 90, -90), L(0.37f, 0, 0, 0)));
            U("C", Arc(0.5f, 0.5f, 0.45f, 0.5f, 45, 315));
            U("D", L(0, 1, 0, 0), J(L(0, 1, 0.3f, 1), Arc(0.3f, 0.5f, 0.45f, 0.5f, 90, -90), L(0.3f, 0, 0, 0)));
            U("E", L(0, 1, 0, 0), L(0, 1, 0.65f, 1), L(0, 0.5f, 0.55f, 0.5f), L(0, 0, 0.65f, 0));
            U("F", L(0, 1, 0, 0), L(0, 1, 0.65f, 1), L(0, 0.5f, 0.55f, 0.5f));
            U("G", J(Arc(0.5f, 0.5f, 0.45f, 0.5f, 45, 360), L(0.95f, 0.5f, 0.6f, 0.5f)));
            U("H", L(0, 1, 0, 0), L(0.75f, 1, 0.75f, 0), L(0, 0.5f, 0.75f, 0.5f));
            U("I", L(0.25f, 1, 0.25f, 0), L(0, 1, 0.5f, 1), L(0, 0, 0.5f, 0));
            U("J", J(L(0.6f, 1, 0.6f, 0.27f), Arc(0.33f, 0.27f, 0.27f, 0.27f, 0, -180)));
            U("K", L(0, 1, 0, 0), L(0.7f, 1, 0.02f, 0.45f, 0.75f, 0));
            U("L", L(0, 1, 0, 0, 0.6f, 0));
            U("M", L(0, 1, 0, 0), L(0, 1, 0.45f, 0.3f, 0.9f, 1, 0.9f, 0));
            U("N", L(0, 1, 0, 0), L(0, 1, 0.75f, 0, 0.75f, 1));
            U("O", Arc(0.45f, 0.5f, 0.45f, 0.5f, 90, 450));
            U("P", L(0, 1, 0, 0), J(L(0, 1, 0.35f, 1), Arc(0.35f, 0.75f, 0.27f, 0.25f, 90, -90), L(0.35f, 0.5f, 0, 0.5f)));
            U("Q", Arc(0.45f, 0.5f, 0.45f, 0.5f, 90, 450), L(0.55f, 0.25f, 0.95f, -0.05f));
            U("R", L(0, 1, 0, 0), J(L(0, 1, 0.35f, 1), Arc(0.35f, 0.75f, 0.27f, 0.25f, 90, -90), L(0.35f, 0.5f, 0, 0.5f)),
                L(0.3f, 0.5f, 0.7f, 0));
            U("S", J(Arc(0.38f, 0.75f, 0.33f, 0.25f, 20, 270), Arc(0.38f, 0.25f, 0.35f, 0.25f, 90, -160)));
            U("T", L(0, 1, 0.8f, 1), L(0.4f, 1, 0.4f, 0));
            U("U", J(L(0, 1, 0, 0.32f), Arc(0.37f, 0.32f, 0.37f, 0.32f, 180, 360), L(0.74f, 0.32f, 0.74f, 1)));
            U("V", L(0, 1, 0.4f, 0, 0.8f, 1));
            U("W", L(0, 1, 0.25f, 0, 0.5f, 0.7f, 0.75f, 0, 1, 1));
            U("X", L(0, 1, 0.75f, 0), L(0.75f, 1, 0, 0));
            U("Y", L(0, 1, 0.4f, 0.5f), L(0.8f, 1, 0.4f, 0.5f, 0.4f, 0));
            U("Z", L(0, 1, 0.75f, 1, 0, 0, 0.75f, 0));
            // Chữ in hoa tiếng Việt: dấu mũ / trăng / móc / gạch là nét riêng viết sau cùng
            U("Ă", L(0.45f, 1, 0, 0), L(0.45f, 1, 0.9f, 0), L(0.17f, 0.38f, 0.73f, 0.38f), Breve(0.45f, 1.12f));
            U("Â", L(0.45f, 1, 0, 0), L(0.45f, 1, 0.9f, 0), L(0.17f, 0.38f, 0.73f, 0.38f), Hat(0.45f, 1.1f));
            U("Đ", L(0, 1, 0, 0), J(L(0, 1, 0.3f, 1), Arc(0.3f, 0.5f, 0.45f, 0.5f, 90, -90), L(0.3f, 0, 0, 0)), L(-0.15f, 0.5f, 0.25f, 0.5f));
            U("Ê", L(0, 1, 0, 0), L(0, 1, 0.65f, 1), L(0, 0.5f, 0.55f, 0.5f), L(0, 0, 0.65f, 0), Hat(0.32f, 1.1f));
            U("Ô", Arc(0.45f, 0.5f, 0.45f, 0.5f, 90, 450), Hat(0.45f, 1.1f));
            U("Ơ", Arc(0.45f, 0.5f, 0.45f, 0.5f, 90, 450), L(0.78f, 0.85f, 0.92f, 0.95f, 1f, 1.15f));
            U("Ư", J(L(0, 1, 0, 0.32f), Arc(0.37f, 0.32f, 0.37f, 0.32f, 180, 360), L(0.74f, 0.32f, 0.74f, 1)), L(0.74f, 0.95f, 0.88f, 1.05f, 0.95f, 1.2f));
        }

        // ------------------------------------------------------------------ chữ thường (gồm 29 chữ tiếng Việt)

        static void BuildLower()
        {
            Lo("a", Bowl(), L(0.6f, 0.6f, 0.6f, 0));
            Lo("ă", Bowl(), L(0.6f, 0.6f, 0.6f, 0), Breve(0.3f, 0.78f));
            Lo("â", Bowl(), L(0.6f, 0.6f, 0.6f, 0), Hat(0.3f, 0.75f));
            Lo("b", L(0, 1, 0, 0), Arc(0.3f, 0.3f, 0.3f, 0.3f, 180, -180));
            Lo("c", Arc(0.3f, 0.3f, 0.3f, 0.3f, 45, 315));
            Lo("d", Bowl(), L(0.6f, 1, 0.6f, 0));
            Lo("đ", Bowl(), L(0.6f, 1, 0.6f, 0), L(0.38f, 0.82f, 0.82f, 0.82f));
            Lo("e", J(L(0.02f, 0.3f, 0.6f, 0.3f), Arc(0.31f, 0.3f, 0.29f, 0.3f, 0, 315)));
            Lo("ê", J(L(0.02f, 0.3f, 0.6f, 0.3f), Arc(0.31f, 0.3f, 0.29f, 0.3f, 0, 315)), Hat(0.31f, 0.75f));
            Lo("f", J(Arc(0.45f, 0.85f, 0.15f, 0.15f, 20, 180), L(0.3f, 0.85f, 0.3f, 0)), L(0.08f, 0.6f, 0.52f, 0.6f));
            Lo("g", Bowl(), J(L(0.6f, 0.6f, 0.6f, -0.18f), Arc(0.33f, -0.18f, 0.27f, 0.22f, 0, -180)));
            Lo("h", L(0, 1, 0, 0), J(Arc(0.27f, 0.33f, 0.27f, 0.27f, 180, 0), L(0.54f, 0.33f, 0.54f, 0)));
            Lo("i", L(0, 0.6f, 0, 0), Dot(0, 0.82f));
            Lo("j", J(L(0.3f, 0.6f, 0.3f, -0.18f), Arc(0.08f, -0.18f, 0.22f, 0.22f, 0, -180)), Dot(0.3f, 0.82f));
            Lo("k", L(0, 1, 0, 0), L(0.45f, 0.6f, 0.02f, 0.3f, 0.5f, 0));
            Lo("l", L(0, 1, 0, 0));
            Lo("m", L(0, 0.6f, 0, 0), J(Arc(0.2f, 0.4f, 0.2f, 0.2f, 180, 0), L(0.4f, 0.4f, 0.4f, 0)),
                J(Arc(0.6f, 0.4f, 0.2f, 0.2f, 180, 0), L(0.8f, 0.4f, 0.8f, 0)));
            Lo("n", L(0, 0.6f, 0, 0), J(Arc(0.25f, 0.35f, 0.25f, 0.25f, 180, 0), L(0.5f, 0.35f, 0.5f, 0)));
            Lo("o", Arc(0.3f, 0.3f, 0.3f, 0.3f, 90, 450));
            Lo("ô", Arc(0.3f, 0.3f, 0.3f, 0.3f, 90, 450), Hat(0.3f, 0.75f));
            Lo("ơ", Arc(0.3f, 0.3f, 0.3f, 0.3f, 90, 450), L(0.5f, 0.52f, 0.62f, 0.58f, 0.7f, 0.72f));
            Lo("p", L(0, 0.6f, 0, -0.4f), Arc(0.3f, 0.3f, 0.3f, 0.3f, 180, -180));
            Lo("q", Bowl(), L(0.6f, 0.6f, 0.6f, -0.4f));
            Lo("r", L(0, 0.6f, 0, 0), Arc(0.25f, 0.35f, 0.25f, 0.25f, 180, 50));
            Lo("s", J(Arc(0.25f, 0.45f, 0.22f, 0.15f, 20, 270), Arc(0.25f, 0.15f, 0.25f, 0.15f, 90, -160)));
            Lo("t", J(L(0.2f, 0.95f, 0.2f, 0.15f), Arc(0.36f, 0.15f, 0.16f, 0.15f, 180, 330)), L(0, 0.6f, 0.45f, 0.6f));
            Lo("u", J(L(0, 0.6f, 0, 0.25f), Arc(0.25f, 0.25f, 0.25f, 0.25f, 180, 360), L(0.5f, 0.25f, 0.5f, 0.6f)),
                L(0.5f, 0.6f, 0.5f, 0));
            Lo("ư", J(L(0, 0.6f, 0, 0.25f), Arc(0.25f, 0.25f, 0.25f, 0.25f, 180, 360), L(0.5f, 0.25f, 0.5f, 0.6f)),
                L(0.5f, 0.6f, 0.5f, 0), L(0.5f, 0.58f, 0.62f, 0.64f, 0.7f, 0.78f));
            Lo("v", L(0, 0.6f, 0.3f, 0, 0.6f, 0.6f));
            Lo("w", L(0, 0.6f, 0.2f, 0, 0.4f, 0.45f, 0.6f, 0, 0.8f, 0.6f));
            Lo("x", L(0, 0.6f, 0.5f, 0), L(0.5f, 0.6f, 0, 0));
            Lo("y", L(0, 0.6f, 0.3f, 0.05f), L(0.6f, 0.6f, 0.15f, -0.4f));
            Lo("z", L(0, 0.6f, 0.5f, 0.6f, 0, 0, 0.5f, 0));
        }

        // ------------------------------------------------------------------ chữ số

        static void BuildDigits()
        {
            D("0", Arc(0.35f, 0.5f, 0.35f, 0.5f, 90, 450));
            D("1", L(0.08f, 0.75f, 0.35f, 1, 0.35f, 0));
            D("2", J(Arc(0.33f, 0.68f, 0.3f, 0.3f, 160, -30), L(0.59f, 0.53f, 0, 0, 0.7f, 0)));
            D("3", J(Arc(0.3f, 0.75f, 0.27f, 0.25f, 150, -90), Arc(0.3f, 0.25f, 0.3f, 0.25f, 90, -150)));
            D("4", L(0.5f, 1, 0, 0.3f, 0.75f, 0.3f), L(0.55f, 0.72f, 0.55f, 0));
            D("5", J(L(0.1f, 1, 0.1f, 0.58f), Arc(0.33f, 0.32f, 0.3f, 0.3f, 120, -150)), L(0.1f, 1, 0.62f, 1));
            D("6", J(Q(0.58f, 1, 0.12f, 0.85f, 0.02f, 0.32f), Arc(0.32f, 0.3f, 0.3f, 0.3f, 180, 540)));
            D("7", L(0, 1, 0.7f, 1, 0.25f, 0));
            D("8", J(Arc(0.3f, 0.76f, 0.23f, 0.24f, -90, 270), Arc(0.3f, 0.26f, 0.29f, 0.26f, 90, -270)));
            D("9", J(Arc(0.3f, 0.7f, 0.3f, 0.3f, 0, 360), L(0.6f, 0.7f, 0.6f, 0)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _all = null;
            _byId = null;
        }
    }
}
