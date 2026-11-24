using System;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>Một hình 2D cho KidCanvas: khoảng cách có dấu tới biên (âm = bên trong, đơn vị pixel) + hộp bao.</summary>
    public interface IKidShape
    {
        float D(Vector2 p);
        Rect Bounds { get; }
    }

    /// <summary>
    /// Bộ vẽ MÀU bằng code cho phong cách "bút sáp" (không dùng file ảnh ngoài):
    /// - Mỗi hình là một hàm khoảng cách có dấu (SDF): d &lt; 0 bên trong. Độ phủ pixel = clamp(0.5 − d) → khử răng cưa
    ///   mà không cần lấy mẫu nhiều lần.
    /// - "Viền bút sáp": cộng nhiễu Perlin nhỏ vào d (Wobble, tính bằng pixel) → mép hơi gồ ghề như vẽ tay; Grain thêm
    ///   hạt sáp nhẹ bên trong vùng tô.
    /// - Tô chồng kiểu "over" (alpha thẳng). Gốc tọa độ DƯỚI-trái (như texture Unity), đơn vị pixel.
    /// Dùng cho sprite giao diện trẻ em (KidArt), linh vật Bi Bút Chì (MascotArt), avatar con vật (AvatarArt).
    /// </summary>
    public sealed class KidCanvas
    {
        public readonly int W, H;
        readonly Color[] _px;
        /// <summary>Biên độ gồ ghề của mép (pixel). 0 = mép trơn.</summary>
        public float Wobble;
        /// <summary>Tần số nhiễu mép (chu kỳ / pixel).</summary>
        public float WobbleFreq = 0.06f;
        /// <summary>Độ "hạt sáp" bên trong vùng tô (0..0.15).</summary>
        public float Grain;
        public float Seed = 17.3f;

        public KidCanvas(int w, int h)
        {
            W = w;
            H = h;
            _px = new Color[w * h];
        }

        float Noise(Vector2 p, float freq, float offset) => ValueNoise(p.x * freq + Seed + offset, p.y * freq + Seed * 0.7f + offset);

        /// <summary>Nhiễu giá trị mượt (−1..1) viết bằng C# thuần (chạy được cả ngoài Unity để xem trước ảnh).</summary>
        public static float ValueNoise(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 32767.5f - 1f;
            }
        }

        /// <summary>Điểm ảnh (hàng 0 ở dưới) — để xuất PNG ngoài Unity khi xem trước.</summary>
        public Color[] Pixels => _px;

        /// <summary>Tô hình (có thể kèm Wobble/Grain của canvas).</summary>
        public void Fill(IKidShape s, Color c) => Paint(s, c, 0f, false);

        /// <summary>Tô "vành" quanh biên hình: |d| &lt; width/2 (đường viền nằm giữa mép).</summary>
        public void Stroke(IKidShape s, float width, Color c) => Paint(s, c, width, true);

        /// <summary>Hình có viền: tô màu viền cho hình nở ra width/2, rồi tô ruột cho hình co vào width/2.</summary>
        public void FillOutlined(IKidShape s, Color fill, Color outline, float width)
        {
            Fill(new Offset(s, width * 0.5f), outline);
            Fill(new Offset(s, -width * 0.5f), fill);
        }

        void Paint(IKidShape s, Color c, float width, bool ring)
        {
            var b = s.Bounds;
            float pad = Wobble + width + 2f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(b.xMin - pad)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(b.xMax + pad));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(b.yMin - pad)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(b.yMax + pad));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = s.D(p);
                if (Wobble > 0f) d += Wobble * Noise(p, WobbleFreq, 0f);
                if (ring) d = Mathf.Abs(d) - width * 0.5f;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                var col = c;
                if (Grain > 0f) col = Color.Lerp(col, col * 0.88f + new Color(0, 0, 0, col.a * 0.12f), Mathf.Clamp01(Grain * (Noise(p, 0.45f, 50f) + 1f) * 3f));
                Blend(x, y, col, a);
            }
        }

        void Blend(int x, int y, Color c, float coverage)
        {
            int i = y * W + x;
            float sa = c.a * coverage;
            var dst = _px[i];
            float oa = sa + dst.a * (1f - sa);
            if (oa <= 1e-5f) { _px[i] = new Color(0, 0, 0, 0); return; }
            _px[i] = new Color(
                (c.r * sa + dst.r * dst.a * (1f - sa)) / oa,
                (c.g * sa + dst.g * dst.a * (1f - sa)) / oa,
                (c.b * sa + dst.b * dst.a * (1f - sa)) / oa, oa);
        }

        /// <summary>Bóng đổ mềm: tô hình (dịch offset) với alpha giảm dần trong `blur` pixel ngoài biên.</summary>
        public void SoftShadow(IKidShape s, Vector2 offset, float blur, Color c)
        {
            var sh = new Translate(s, offset);
            var b = sh.Bounds;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(b.xMin - blur)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(b.xMax + blur));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(b.yMin - blur)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(b.yMax + blur));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = sh.D(new Vector2(x + 0.5f, y + 0.5f));
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + blur * 0.3f) / blur));
                if (a > 0f) Blend(x, y, c, a);
            }
        }

        /// <summary>Gradient dọc toàn canvas (dưới → trên).</summary>
        public void VerticalGradient(Color bottom, Color top)
        {
            for (int y = 0; y < H; y++)
            {
                var c = Color.Lerp(bottom, top, H <= 1 ? 0f : y / (float)(H - 1));
                for (int x = 0; x < W; x++) _px[y * W + x] = c;
            }
        }

        public Texture2D ToTexture(string name)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(_px);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ hình cơ bản

        public static IKidShape Circle(Vector2 c, float r) => new CircleS(c, r);
        public static IKidShape Ellipse(Vector2 c, Vector2 r, float angleDeg = 0f) => new EllipseS(c, r, angleDeg);
        public static IKidShape RoundRect(Rect r, float radius) => new RoundRectS(r, radius, 0f);
        public static IKidShape RoundRect(Vector2 center, Vector2 size, float radius, float angleDeg) =>
            new RoundRectS(new Rect(center - size * 0.5f, size), radius, angleDeg);
        public static IKidShape Capsule(Vector2 a, Vector2 b, float r) => new CapsuleS(a, b, r);
        public static IKidShape Polygon(params Vector2[] pts) => new PolygonS(pts, 0f);
        public static IKidShape RoundPolygon(float radius, params Vector2[] pts) => new PolygonS(pts, radius);
        public static IKidShape Star(Vector2 c, float rOut, float rIn, float roundness = 0f, float angleDeg = 90f)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (angleDeg + i * 36f) * Mathf.Deg2Rad;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? rOut : rIn);
            }
            return new PolygonS(pts, roundness);
        }
        /// <summary>Cung tròn dày (mặt cười, lông mày): tâm, bán kính, góc đầu/cuối (độ), độ dày.</summary>
        public static IKidShape Arc(Vector2 c, float r, float a0, float a1, float width) => new ArcS(c, r, a0, a1, width * 0.5f);
        public static IKidShape Union(params IKidShape[] s) => new UnionS(s);
        public static IKidShape Subtract(IKidShape a, IKidShape b) => new SubtractS(a, b);
        public static IKidShape Intersect(IKidShape a, IKidShape b) => new IntersectS(a, b);
        public static IKidShape Grow(IKidShape s, float amount) => new Offset(s, amount);
        public static IKidShape Move(IKidShape s, Vector2 d) => new Translate(s, d);

        static Rect Inflate(Rect r, float a) => Rect.MinMaxRect(r.xMin - a, r.yMin - a, r.xMax + a, r.yMax + a);

        sealed class CircleS : IKidShape
        {
            readonly Vector2 _c; readonly float _r;
            public CircleS(Vector2 c, float r) { _c = c; _r = r; }
            public float D(Vector2 p) => Vector2.Distance(p, _c) - _r;
            public Rect Bounds => new Rect(_c.x - _r, _c.y - _r, 2 * _r, 2 * _r);
        }

        sealed class EllipseS : IKidShape
        {
            readonly Vector2 _c, _r; readonly float _cos, _sin;
            public EllipseS(Vector2 c, Vector2 r, float a) { _c = c; _r = r; _cos = Mathf.Cos(-a * Mathf.Deg2Rad); _sin = Mathf.Sin(-a * Mathf.Deg2Rad); }
            public float D(Vector2 p)
            {
                var q = p - _c;
                q = new Vector2(q.x * _cos - q.y * _sin, q.x * _sin + q.y * _cos);
                float k = new Vector2(q.x / _r.x, q.y / _r.y).magnitude;
                // Xấp xỉ khoảng cách bậc 1: (k − 1)·k / |∇k|
                var g = new Vector2(q.x / (_r.x * _r.x), q.y / (_r.y * _r.y));
                float gl = g.magnitude;
                return gl < 1e-6f ? -Mathf.Min(_r.x, _r.y) : k * (k - 1f) / gl;
            }
            public Rect Bounds { get { float m = Mathf.Max(_r.x, _r.y); return new Rect(_c.x - m, _c.y - m, 2 * m, 2 * m); } }
        }

        sealed class RoundRectS : IKidShape
        {
            readonly Vector2 _c, _half; readonly float _r, _cos, _sin; readonly Rect _b;
            public RoundRectS(Rect r, float radius, float angle)
            {
                _c = r.center; _half = r.size * 0.5f; _r = Mathf.Min(radius, Mathf.Min(_half.x, _half.y));
                _cos = Mathf.Cos(-angle * Mathf.Deg2Rad); _sin = Mathf.Sin(-angle * Mathf.Deg2Rad);
                float m = angle == 0f ? 0f : _half.magnitude - Mathf.Min(_half.x, _half.y);
                _b = Inflate(r, m);
            }
            public float D(Vector2 p)
            {
                var q = p - _c;
                q = new Vector2(Mathf.Abs(q.x * _cos - q.y * _sin), Mathf.Abs(q.x * _sin + q.y * _cos)) - _half + new Vector2(_r, _r);
                return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - _r;
            }
            public Rect Bounds => _b;
        }

        sealed class CapsuleS : IKidShape
        {
            readonly Vector2 _a, _b; readonly float _r;
            public CapsuleS(Vector2 a, Vector2 b, float r) { _a = a; _b = b; _r = r; }
            public float D(Vector2 p) => SegDist(p, _a, _b) - _r;
            public Rect Bounds => Inflate(Rect.MinMaxRect(Mathf.Min(_a.x, _b.x), Mathf.Min(_a.y, _b.y), Mathf.Max(_a.x, _b.x), Mathf.Max(_a.y, _b.y)), _r);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + t * ab);
        }

        sealed class PolygonS : IKidShape
        {
            readonly Vector2[] _p; readonly float _round; readonly Rect _b;
            public PolygonS(Vector2[] p, float round)
            {
                _p = p; _round = round;
                Vector2 min = p[0], max = p[0];
                foreach (var v in p) { min = Vector2.Min(min, v); max = Vector2.Max(max, v); }
                _b = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            public float D(Vector2 q)
            {
                float d = float.MaxValue;
                bool inside = false;
                for (int i = 0, j = _p.Length - 1; i < _p.Length; j = i++)
                {
                    d = Mathf.Min(d, SegDist(q, _p[j], _p[i]));
                    if ((_p[i].y > q.y) != (_p[j].y > q.y) &&
                        q.x < (_p[j].x - _p[i].x) * (q.y - _p[i].y) / (_p[j].y - _p[i].y) + _p[i].x)
                        inside = !inside;
                }
                // Bo góc: co đa giác vào rồi nở ra cùng một lượng (góc nhọn thành góc tròn)
                return (inside ? -d : d) + _round;
            }
            public Rect Bounds => _b;
        }

        sealed class ArcS : IKidShape
        {
            readonly Vector2 _c; readonly float _r, _a0, _a1, _hw;
            public ArcS(Vector2 c, float r, float a0, float a1, float hw) { _c = c; _r = r; _a0 = Mathf.Min(a0, a1); _a1 = Mathf.Max(a0, a1); _hw = hw; }
            public float D(Vector2 p)
            {
                var v = p - _c;
                float ang = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                // đưa góc về khoảng gần [a0, a1]
                while (ang < _a0 - 180f) ang += 360f;
                while (ang > _a0 + 180f) ang -= 360f;
                if (ang >= _a0 && ang <= _a1) return Mathf.Abs(v.magnitude - _r) - _hw;
                var e0 = _c + new Vector2(Mathf.Cos(_a0 * Mathf.Deg2Rad), Mathf.Sin(_a0 * Mathf.Deg2Rad)) * _r;
                var e1 = _c + new Vector2(Mathf.Cos(_a1 * Mathf.Deg2Rad), Mathf.Sin(_a1 * Mathf.Deg2Rad)) * _r;
                return Mathf.Min(Vector2.Distance(p, e0), Vector2.Distance(p, e1)) - _hw;
            }
            public Rect Bounds => new Rect(_c.x - _r - _hw, _c.y - _r - _hw, 2 * (_r + _hw), 2 * (_r + _hw));
        }

        sealed class UnionS : IKidShape
        {
            readonly IKidShape[] _s; readonly Rect _b;
            public UnionS(IKidShape[] s)
            {
                _s = s;
                _b = s[0].Bounds;
                foreach (var x in s) _b = Rect.MinMaxRect(Mathf.Min(_b.xMin, x.Bounds.xMin), Mathf.Min(_b.yMin, x.Bounds.yMin),
                    Mathf.Max(_b.xMax, x.Bounds.xMax), Mathf.Max(_b.yMax, x.Bounds.yMax));
            }
            public float D(Vector2 p)
            {
                float d = float.MaxValue;
                foreach (var x in _s) d = Mathf.Min(d, x.D(p));
                return d;
            }
            public Rect Bounds => _b;
        }

        sealed class SubtractS : IKidShape
        {
            readonly IKidShape _a, _b;
            public SubtractS(IKidShape a, IKidShape b) { _a = a; _b = b; }
            public float D(Vector2 p) => Mathf.Max(_a.D(p), -_b.D(p));
            public Rect Bounds => _a.Bounds;
        }

        sealed class IntersectS : IKidShape
        {
            readonly IKidShape _a, _b;
            public IntersectS(IKidShape a, IKidShape b) { _a = a; _b = b; }
            public float D(Vector2 p) => Mathf.Max(_a.D(p), _b.D(p));
            public Rect Bounds => _a.Bounds;
        }

        sealed class Offset : IKidShape
        {
            readonly IKidShape _s; readonly float _o;
            public Offset(IKidShape s, float o) { _s = s; _o = o; }
            public float D(Vector2 p) => _s.D(p) - _o;
            public Rect Bounds => Inflate(_s.Bounds, Mathf.Max(0f, _o));
        }

        sealed class Translate : IKidShape
        {
            readonly IKidShape _s; readonly Vector2 _d;
            public Translate(IKidShape s, Vector2 d) { _s = s; _d = d; }
            public float D(Vector2 p) => _s.D(p - _d);
            public Rect Bounds { get { var b = _s.Bounds; b.position += _d; return b; } }
        }
    }
}
