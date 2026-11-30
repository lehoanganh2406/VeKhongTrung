using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.AI
{
    /// <summary>
    /// Port Y HỆT ml/quickdraw_ml/rasterizer.py: nét vẽ → ảnh 28x28 grayscale (0..1) cho CNN.
    /// Mọi thay đổi phải làm ở cả hai bản và kiểm tra bằng file golden (ml/golden/rasterizer_golden.txt).
    ///
    /// Quy ước tọa độ ẢNH: y hướng XUỐNG (như Quick, Draw!). Nét vẽ Unity (y lên) → dùng FromWorld() để đổi y → −y.
    /// 1) Khung bao; extent = max(rộng, cao) (giữ tỉ lệ), = 1 nếu bằng 0.
    /// 2) scale = (SIZE − 2·PAD)/extent; căn giữa trong [PAD, SIZE − PAD].
    /// 3) Mỗi đoạn thẳng vẽ với độ dày LINE_WIDTH: pixel = clamp(r + 0.5 − d, 0, 1), r = LINE_WIDTH/2,
    ///    d = khoảng cách tâm pixel (i+0.5, j+0.5) tới đoạn; chồng nét lấy max. Tính bằng double.
    /// </summary>
    public static class DrawingRasterizer
    {
        public const int Size = 28;
        public const int Pad = 2;
        public const double LineWidth = 1.6;

        /// <summary>Một nét theo tọa độ ảnh (y xuống).</summary>
        public struct ImageStroke
        {
            public double[] X, Y;
            public ImageStroke(double[] x, double[] y) { X = x; Y = y; }
        }

        /// <summary>Đổi nét Unity (world, y lên) sang tọa độ ảnh (y xuống).</summary>
        public static List<ImageStroke> FromWorld(IList<List<Vector2>> strokes)
        {
            var r = new List<ImageStroke>(strokes.Count);
            foreach (var s in strokes)
            {
                if (s == null || s.Count == 0) continue;
                var x = new double[s.Count];
                var y = new double[s.Count];
                for (int i = 0; i < s.Count; i++) { x[i] = s[i].x; y[i] = -s[i].y; }
                r.Add(new ImageStroke(x, y));
            }
            return r;
        }

        /// <summary>
        /// Làm sạch nét (StrokeCleaner = ml/quickdraw_ml/cleaning.py) — CNN được train trên nét đã làm sạch (có cả nét
        /// giả lập vẽ tay: rung, móc, đứt nét) nên mọi lần suy luận đều đi qua bước này.
        /// </summary>
        public static List<ImageStroke> Clean(IList<ImageStroke> strokes)
        {
            var src = new List<List<VeCuChiTay.Shapes.StrokeCleaner.P>>();
            foreach (var s in strokes)
            {
                if (s.X == null || s.X.Length == 0) continue;
                var l = new List<VeCuChiTay.Shapes.StrokeCleaner.P>(s.X.Length);
                for (int i = 0; i < s.X.Length; i++) l.Add(new VeCuChiTay.Shapes.StrokeCleaner.P(s.X[i], s.Y[i]));
                src.Add(l);
            }
            var r = new List<ImageStroke>();
            foreach (var c in VeCuChiTay.Shapes.StrokeCleaner.Clean(src))
            {
                var x = new double[c.Count];
                var y = new double[c.Count];
                for (int i = 0; i < c.Count; i++) { x[i] = c[i].X; y[i] = c[i].Y; }
                r.Add(new ImageStroke(x, y));
            }
            return r;
        }

        /// <summary>Raster vào mảng float [Size·Size] (hàng 0 = trên). output có thể tái sử dụng (tránh cấp phát).</summary>
        public static float[] Rasterize(IList<ImageStroke> strokes, float[] output = null)
        {
            var img = output ?? new float[Size * Size];
            Array.Clear(img, 0, img.Length);
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
            int count = 0;
            foreach (var s in strokes)
            {
                if (s.X == null || s.X.Length == 0) continue;
                count++;
                for (int i = 0; i < s.X.Length; i++)
                {
                    if (s.X[i] < minX) minX = s.X[i];
                    if (s.X[i] > maxX) maxX = s.X[i];
                    if (s.Y[i] < minY) minY = s.Y[i];
                    if (s.Y[i] > maxY) maxY = s.Y[i];
                }
            }
            if (count == 0) return img;
            double w = maxX - minX, h = maxY - minY;
            double extent = Math.Max(w, h);
            if (extent < 1e-9) extent = 1.0;
            double inner = Size - 2 * Pad;
            double scale = inner / extent;
            double offX = Pad + (inner - w * scale) / 2.0;
            double offY = Pad + (inner - h * scale) / 2.0;
            double r = LineWidth / 2.0;

            foreach (var s in strokes)
            {
                if (s.X == null || s.X.Length == 0) continue;
                int n = s.X.Length;
                if (n == 1)
                {
                    double px = offX + (s.X[0] - minX) * scale, py = offY + (s.Y[0] - minY) * scale;
                    Segment(img, px, py, px, py, r);
                    continue;
                }
                for (int i = 0; i < n - 1; i++)
                {
                    double ax = offX + (s.X[i] - minX) * scale, ay = offY + (s.Y[i] - minY) * scale;
                    double bx = offX + (s.X[i + 1] - minX) * scale, by = offY + (s.Y[i + 1] - minY) * scale;
                    Segment(img, ax, ay, bx, by, r);
                }
            }
            return img;
        }

        static void Segment(float[] img, double ax, double ay, double bx, double by, double r)
        {
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, bx) - r - 1));
            int x1 = Math.Min(Size - 1, (int)Math.Ceiling(Math.Max(ax, bx) + r + 1));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, by) - r - 1));
            int y1 = Math.Min(Size - 1, (int)Math.Ceiling(Math.Max(ay, by) + r + 1));
            double dx = bx - ax, dy = by - ay;
            double len2 = dx * dx + dy * dy;
            for (int j = y0; j <= y1; j++)
            {
                double py = j + 0.5;
                for (int i = x0; i <= x1; i++)
                {
                    double px = i + 0.5;
                    double t = len2 < 1e-12 ? 0.0 : Math.Min(1.0, Math.Max(0.0, ((px - ax) * dx + (py - ay) * dy) / len2));
                    double qx = px - (ax + t * dx), qy = py - (ay + t * dy);
                    double d = Math.Sqrt(qx * qx + qy * qy);
                    double v = Math.Min(1.0, Math.Max(0.0, r + 0.5 - d));
                    int k = j * Size + i;
                    if (v > img[k]) img[k] = (float)v;
                }
            }
        }
    }
}
