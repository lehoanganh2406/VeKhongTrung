using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// LÀM SẠCH NÉT trước khi nhận dạng — port 1:1 của ml/quickdraw_ml/cleaning.py (golden: ml/golden/cleaning_golden.txt).
    /// Nét vẽ bằng bàn tay trên không khác nét chuột: rung, có "móc" ở đầu/cuối nét (lúc chụm/thả ngón), đứt nét khi
    /// camera mất tay, chấm lạc. Tham số tính theo cạnh lớn nhất E của khung bao cả bức:
    /// 1) Nối nét đứt: nét sau bắt đầu cách điểm cuối nét trước &lt; Merge·E → ghép làm một.
    /// 2) Bỏ chấm lạc: nét dài &lt; Stray·E (luôn giữ ít nhất nét dài nhất).
    /// 3) Lấy mẫu đều bước Spacing·E rồi làm mượt trung bình trượt ±Smooth điểm (cửa sổ co lại ở hai đầu).
    /// 4) Cắt móc: trong đoạn min(Hook·độ dài nét, HookMax·E) ở mỗi đầu, chỗ đổi hướng &gt; HookAngle độ → bỏ phần móc.
    /// 5) Rút gọn Ramer–Douglas–Peucker ε = Rdp·E (giống dữ liệu "simplified" của Quick, Draw!).
    /// Dùng cho CNN (DrawingClassifier) và nhận dạng chữ/hình (RecognitionPipeline). Tính bằng double.
    /// </summary>
    public static class StrokeCleaner
    {
        public const double Merge = 0.04, Stray = 0.015, Spacing = 0.01, Hook = 0.15, HookMax = 0.08, HookAngle = 95.0;
        public const double Rdp = 2.0 / 256.0;
        public const int Smooth = 2, HookSpan = 4;   // góc móc đo giữa điểm i−4, i, i+4

        public struct P { public double X, Y; public P(double x, double y) { X = x; Y = y; } }

        /// <summary>Nét Unity (Vector2) → nét đã làm sạch (Vector2).</summary>
        public static List<List<Vector2>> Clean(IList<List<Vector2>> strokes)
        {
            var src = new List<List<P>>();
            foreach (var s in strokes)
            {
                if (s == null || s.Count == 0) continue;
                var l = new List<P>(s.Count);
                foreach (var v in s) l.Add(new P(v.x, v.y));
                src.Add(l);
            }
            var r = new List<List<Vector2>>();
            foreach (var s in Clean(src))
            {
                var l = new List<Vector2>(s.Count);
                foreach (var p in s) l.Add(new Vector2((float)p.X, (float)p.Y));
                r.Add(l);
            }
            return r;
        }

        /// <summary>Bản double: danh sách nét (mỗi nét là danh sách điểm).</summary>
        public static List<List<P>> Clean(List<List<P>> strokes)
        {
            var pts = new List<List<P>>();
            foreach (var s in strokes) if (s != null && s.Count > 0) pts.Add(s);
            double e = Extent(pts);
            if (pts.Count == 0 || e < 1e-9) return pts;

            // 1) nối nét đứt
            var merged = new List<List<P>> { new List<P>(pts[0]) };
            for (int i = 1; i < pts.Count; i++)
            {
                var last = merged[merged.Count - 1];
                var end = last[last.Count - 1];
                if (Dist(pts[i][0], end) < Merge * e) last.AddRange(pts[i]);
                else merged.Add(new List<P>(pts[i]));
            }
            // 2) bỏ chấm lạc
            var kept = merged.FindAll(s => Length(s) >= Stray * e);
            if (kept.Count == 0)
            {
                List<P> longest = merged[0];
                foreach (var s in merged) if (Length(s) > Length(longest)) longest = s;
                kept.Add(longest);
            }
            var outp = new List<List<P>>(kept.Count);
            foreach (var s in kept)
            {
                var t = SmoothPts(Resample(s, Spacing * e), Smooth);   // 3)
                t = Dehook(t, e);                                       // 4)
                outp.Add(Simplify(t, Rdp * e));                         // 5)
            }
            return outp;
        }

        static double Dist(P a, P b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        static double Extent(List<List<P>> strokes)
        {
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
            int n = 0;
            foreach (var s in strokes)
                foreach (var p in s)
                {
                    n++;
                    minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                    minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
                }
            return n == 0 ? 0.0 : Math.Max(maxX - minX, maxY - minY);
        }

        static double Length(List<P> s)
        {
            double l = 0;
            for (int i = 0; i + 1 < s.Count; i++) l += Dist(s[i], s[i + 1]);
            return l;
        }

        static List<P> Resample(List<P> pts, double step)
        {
            if (pts.Count < 2 || step <= 0) return new List<P>(pts);
            var outp = new List<P> { pts[0] };
            double acc = 0;
            P prev = pts[0];
            int i = 1;
            while (i < pts.Count)
            {
                P cur = pts[i];
                double d = Dist(prev, cur);
                if (d > 0 && acc + d >= step)
                {
                    double t = (step - acc) / d;
                    var q = new P(prev.X + t * (cur.X - prev.X), prev.Y + t * (cur.Y - prev.Y));
                    outp.Add(q);
                    prev = q;
                    acc = 0;
                    continue;
                }
                acc += d;
                prev = cur;
                i++;
            }
            var lastP = pts[pts.Count - 1];
            if (Dist(lastP, outp[outp.Count - 1]) > 1e-9) outp.Add(lastP);
            return outp;
        }

        static List<P> SmoothPts(List<P> pts, int w)
        {
            int n = pts.Count;
            if (n < 3 || w <= 0) return new List<P>(pts);
            var outp = new List<P>(n);
            for (int i = 0; i < n; i++)
            {
                int k = Math.Min(w, Math.Min(i, n - 1 - i));
                double sx = 0, sy = 0;
                for (int j = i - k; j <= i + k; j++) { sx += pts[j].X; sy += pts[j].Y; }
                outp.Add(new P(sx / (2 * k + 1), sy / (2 * k + 1)));
            }
            return outp;
        }

        /// <summary>Góc đổi hướng (độ) tại b: 0 = đi thẳng, 180 = quay ngược.</summary>
        static double Turn(P a, P b, P c)
        {
            double ux = b.X - a.X, uy = b.Y - a.Y, vx = c.X - b.X, vy = c.Y - b.Y;
            double nu = Math.Sqrt(ux * ux + uy * uy), nv = Math.Sqrt(vx * vx + vy * vy);
            if (nu < 1e-12 || nv < 1e-12) return 0.0;
            double cos = Math.Max(-1.0, Math.Min(1.0, (ux * vx + uy * vy) / (nu * nv)));
            return Math.Acos(cos) * 180.0 / Math.PI;
        }

        static List<P> Dehook(List<P> pts, double extent)
        {
            int n = pts.Count;
            if (n < 5) return pts;
            double limit = Math.Min(Hook * Length(pts), HookMax * extent);
            int start = 0, end = n - 1;
            double best = HookAngle, acc = 0;
            for (int i = 1; i < n - 1; i++)
            {
                acc += Dist(pts[i], pts[i - 1]);
                if (acc > limit) break;
                double a = Turn(pts[Math.Max(0, i - HookSpan)], pts[i], pts[Math.Min(n - 1, i + HookSpan)]);
                if (a > best) { best = a; start = i; }
            }
            best = HookAngle; acc = 0;
            for (int i = n - 2; i > 0; i--)
            {
                acc += Dist(pts[i + 1], pts[i]);
                if (acc > limit) break;
                double a = Turn(pts[Math.Max(0, i - HookSpan)], pts[i], pts[Math.Min(n - 1, i + HookSpan)]);
                if (a > best) { best = a; end = i; }
            }
            if (end - start < 2) return pts;
            return pts.GetRange(start, end - start + 1);
        }

        static List<P> Simplify(List<P> pts, double eps)
        {
            if (pts.Count < 3) return new List<P>(pts);
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, pts.Count - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                double ax = pts[a].X, ay = pts[a].Y, dx = pts[b].X - ax, dy = pts[b].Y - ay;
                double len = Math.Sqrt(dx * dx + dy * dy);
                int idx = -1;
                double dmax = eps;
                for (int i = a + 1; i < b; i++)
                {
                    double px = pts[i].X, py = pts[i].Y;
                    double d = len < 1e-12 ? Math.Sqrt((px - ax) * (px - ax) + (py - ay) * (py - ay))
                                           : Math.Abs(dy * (px - ax) - dx * (py - ay)) / len;
                    if (d > dmax) { idx = i; dmax = d; }
                }
                if (idx >= 0)
                {
                    keep[idx] = true;
                    stack.Push((a, idx));
                    stack.Push((idx, b));
                }
            }
            var r = new List<P>();
            for (int i = 0; i < pts.Count; i++) if (keep[i]) r.Add(pts[i]);
            return r;
        }
    }
}
