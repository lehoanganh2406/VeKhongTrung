using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Challenge
{
    /// <summary>
    /// Sinh 9 hình mẫu bằng code (không cần asset):
    /// Thẳng, Tròn, Vuông, Tam giác, Ngôi sao, Trái tim, Ngôi nhà (nhiều nét), Con cá, Chữ "A" (nhiều nét).
    /// Tọa độ world, tâm hơi lệch xuống dưới để chừa chỗ cho thanh thông tin phía trên.
    /// Chiều vẽ mặc định: theo chiều kim đồng hồ, bắt đầu từ trên cùng.
    /// </summary>
    public static class TemplateLibrary
    {
        const float Spacing = 0.05f;                       // khoảng cách giữa các điểm mẫu
        static readonly Vector2 Center = new Vector2(0f, -0.4f);
        static List<TemplateShape> _all;

        public static IReadOnlyList<TemplateShape> All => _all ?? (_all = Build());
        public static int Count => All.Count;

        static List<TemplateShape> Build()
        {
            var list = new List<TemplateShape>
            {
                Make("Đường thẳng", Line()),
                Make("Hình tròn", Circle()),
                Make("Hình vuông", Square()),
                Make("Tam giác", Triangle()),
                Make("Ngôi sao", Star()),
                Make("Trái tim", Heart()),
                Make("Ngôi nhà", HouseBody(), HouseRoof(), HouseDoor()),
                Make("Con cá", FishBody(), FishTail(), FishEye()),
                Make("Chữ \"A\"", LetterALegs(), LetterABar()),
            };
            for (int i = 0; i < list.Count; i++) list[i].Index = i;
            return list;
        }

        static TemplateShape Make(string name, params List<Vector2>[] strokes)
        {
            var t = new TemplateShape { Name = name };
            foreach (var s in strokes)
            {
                var moved = new List<Vector2>(s.Count);
                foreach (var p in s) moved.Add(p + Center);
                t.Strokes.Add(Densify(moved));
            }
            return t;
        }

        /// <summary>Chèn thêm điểm trên từng đoạn để khoảng cách ≤ Spacing, GIỮ NGUYÊN các đỉnh (góc sắc).</summary>
        public static List<Vector2> Densify(List<Vector2> poly)
        {
            var result = new List<Vector2>();
            if (poly.Count == 0) return result;
            result.Add(poly[0]);
            for (int i = 1; i < poly.Count; i++)
            {
                Vector2 a = poly[i - 1], b = poly[i];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Spacing));
                for (int k = 1; k <= n; k++) result.Add(Vector2.Lerp(a, b, k / (float)n));
            }
            return result;
        }

        // ---------------------------------------------------------------- các hình

        static List<Vector2> Line() => new List<Vector2> { new Vector2(-3.8f, -1.6f), new Vector2(3.8f, 1.4f) };

        /// <summary>Đường tròn R = 2.8, bắt đầu ở đỉnh, đi theo chiều kim đồng hồ.</summary>
        static List<Vector2> Circle() => Ellipse(Vector2.zero, 2.8f, 2.8f, 96);

        static List<Vector2> Ellipse(Vector2 c, float rx, float ry, int n)
        {
            var pts = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI / 2f - 2f * Mathf.PI * i / n;   // từ đỉnh, cùng chiều kim đồng hồ
                pts.Add(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
            return pts;
        }

        static List<Vector2> Square()
        {
            const float h = 2.5f;
            return new List<Vector2>
            {
                new Vector2(-h, h), new Vector2(h, h), new Vector2(h, -h), new Vector2(-h, -h), new Vector2(-h, h),
            };
        }

        /// <summary>Tam giác đều cạnh 6, đỉnh trên cùng.</summary>
        static List<Vector2> Triangle()
        {
            float r = 6f / Mathf.Sqrt(3f);   // bán kính đường tròn ngoại tiếp
            var pts = new List<Vector2>();
            for (int i = 0; i <= 3; i++)
            {
                float a = Mathf.PI / 2f - i * 2f * Mathf.PI / 3f;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r + new Vector2(0f, -0.5f));
            }
            return pts;
        }

        /// <summary>Ngôi sao 5 cánh: 10 đỉnh xen kẽ bán kính ngoài 3.2 / trong 1.3.</summary>
        static List<Vector2> Star()
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.PI / 2f - i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? 3.2f : 1.3f;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r + new Vector2(0f, -0.2f));
            }
            return pts;
        }

        /// <summary>
        /// Trái tim theo phương trình tham số cổ điển:
        /// x = 16 sin³t,  y = 13 cos t − 5 cos 2t − 2 cos 3t − cos 4t  (t: 0 → 2π, bắt đầu ở chỗ lõm phía trên).
        /// </summary>
        static List<Vector2> Heart()
        {
            var pts = new List<Vector2>();
            const int n = 120;
            const float s = 0.19f;
            for (int i = 0; i <= n; i++)
            {
                float t = 2f * Mathf.PI * i / n;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2 * t) - 2f * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
                pts.Add(new Vector2(x, y + 1.5f) * s);
            }
            return pts;
        }

        static List<Vector2> HouseBody() => new List<Vector2>
        {
            new Vector2(-2.5f, 0.8f), new Vector2(2.5f, 0.8f), new Vector2(2.5f, -3f), new Vector2(-2.5f, -3f), new Vector2(-2.5f, 0.8f),
        };

        static List<Vector2> HouseRoof() => new List<Vector2>
        {
            new Vector2(-3.1f, 0.8f), new Vector2(0f, 3.4f), new Vector2(3.1f, 0.8f),
        };

        static List<Vector2> HouseDoor() => new List<Vector2>
        {
            new Vector2(-0.7f, -3f), new Vector2(-0.7f, -1.1f), new Vector2(0.7f, -1.1f), new Vector2(0.7f, -3f),
        };

        /// <summary>Thân cá: hai đường cong Bézier bậc 2 nối miệng (phải) với đuôi (trái).</summary>
        static List<Vector2> FishBody()
        {
            var pts = new List<Vector2>();
            Vector2 nose = new Vector2(3.2f, 0f), tail = new Vector2(-1.8f, 0f);
            AddBezier(pts, nose, new Vector2(0.7f, 3.4f), tail, 48, false);
            AddBezier(pts, tail, new Vector2(0.7f, -3.4f), nose, 48, true);
            return pts;
        }

        static List<Vector2> FishTail() => new List<Vector2>
        {
            new Vector2(-1.8f, 0f), new Vector2(-3.6f, 1.5f), new Vector2(-3.6f, -1.5f), new Vector2(-1.8f, 0f),
        };

        static List<Vector2> FishEye() => Ellipse(new Vector2(1.7f, 0.55f), 0.3f, 0.3f, 24);

        /// <summary>Điểm trên Bézier bậc 2: B(t) = (1−t)²P0 + 2(1−t)tP1 + t²P2.</summary>
        static void AddBezier(List<Vector2> pts, Vector2 p0, Vector2 p1, Vector2 p2, int n, bool skipFirst)
        {
            for (int i = skipFirst ? 1 : 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                pts.Add(u * u * p0 + 2f * u * t * p1 + t * t * p2);
            }
        }

        static List<Vector2> LetterALegs() => new List<Vector2>
        {
            new Vector2(-2.6f, -3f), new Vector2(0f, 3.2f), new Vector2(2.6f, -3f),
        };

        static List<Vector2> LetterABar()
        {
            // Thanh ngang tại y = 0.1: nội suy tuyến tính dọc chân chữ A để hai đầu chạm đúng hai chân
            float y = 0.1f;
            float t = (3.2f - y) / 6.2f;   // tỉ lệ từ đỉnh xuống
            float x = 2.6f * t;
            return new List<Vector2> { new Vector2(-x, y), new Vector2(x, y) };
        }
    }
}
