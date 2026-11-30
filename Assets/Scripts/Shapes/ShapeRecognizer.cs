using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// Nhận dạng hình từ một nét vẽ tay bằng các luật hình học (không dùng học máy).
    ///
    /// Các bước:
    ///  0) Resample nét thành N điểm cách đều (khử ảnh hưởng tốc độ vẽ).
    ///  1) Nét HỞ và (khoảng cách đầu–cuối)/(độ dài) &gt; 0.9 → Đường thẳng.
    ///  2) Nét KÍN nếu khoảng cách đầu–cuối &lt; 20% độ dài. Nét hở khác → giữ nguyên.
    ///  3) Với nét kín, tính:
    ///     - Đường tròn: tâm = trọng tâm, R = bán kính trung bình, CV = độ lệch chuẩn / trung bình bán kính.
    ///     - Ellipse theo trục chính (PCA) bằng bình phương tối thiểu.
    ///     - Đa giác: Ramer–Douglas–Peucker → số đỉnh, sai số trung bình tới đa giác.
    ///  4) Chọn mô hình có sai số nhỏ nhất:
    ///     - 3 đỉnh → Tam giác; 4 đỉnh → Tứ giác; 4 góc ≈ 90±15° → Chữ nhật; tỉ lệ cạnh 0.85–1.15 → Vuông.
    ///     - CV &lt; 0.18 → Tròn; nếu ellipse khớp tốt hơn rõ rệt (và đủ dẹt) → Ellipse.
    ///  5) Không khớp gì → Unknown (giữ nét gốc).
    ///  (Trước bước 4) BỘ DÒ GÓC THEO ĐỘ CONG (CornerPolygon): vẽ tay hay bo tròn góc và cong nhẹ cạnh → RDP tách một góc
    ///     thành 2 đỉnh, còn hình vuông có CV bán kính chỉ ~0.12 nên bị nhận nhầm là tròn. Đa giác dồn gần hết độ cong vào
    ///     vài GÓC, khúc giữa các cạnh gần như thẳng; hình tròn cong đều khắp nơi. Nên: tìm 3–4 đỉnh độ cong (cộng dồn
    ///     trong cửa sổ) → nếu khúc giữa các cạnh chỉ chứa &lt; PolygonSideTurnMax tổng độ cong → đa giác; đỉnh chuẩn =
    ///     giao điểm các đường thẳng khớp với khúc giữa mỗi cạnh (góc bo tròn được "mài" lại thành góc nhọn).
    /// </summary>
    public class ShapeRecognizer
    {
        public ShapeResult Recognize(IList<Vector2> raw)
        {
            var result = new ShapeResult { Type = ShapeType.Unknown };
            if (raw == null || raw.Count < 2)
            {
                if (raw != null) result.CleanPoints.AddRange(raw);
                return result;
            }
            result.CleanPoints.AddRange(raw);

            float rawLength = StrokeMath.PathLength(raw);
            if (rawLength < 1e-3f) return result;

            // Resample cách đều; bản làm mượt (khử rung tay) chỉ dùng để đo độ thẳng / độ khép kín,
            // vì làm mượt sẽ làm tròn các góc - thông tin quan trọng để phân biệt đa giác và ellipse.
            var resampled = StrokeMath.Resample(raw, GameConfig.RecognizerResample);
            var pts = StrokeMath.Smooth(resampled, 2);
            float length = StrokeMath.PathLength(pts);
            float gap = Vector2.Distance(pts[0], pts[pts.Count - 1]);
            float straightness = gap / length;

            // ---- 1) Đường thẳng ----
            if (straightness > GameConfig.LineStraightness)
            {
                result.Type = ShapeType.Line;
                result.Confidence = Mathf.Clamp01((straightness - GameConfig.LineStraightness) / (1f - GameConfig.LineStraightness));
                result.CleanPoints = new List<Vector2> { raw[0], raw[raw.Count - 1] };
                result.Debug = $"straight={straightness:0.000}";
                return result;
            }

            // ---- 2) Kín hay hở ----
            bool closed = gap < GameConfig.ClosedGapRatio * length;
            if (!closed || pts.Count < 8)
            {
                result.Debug = $"open straight={straightness:0.000}";
                return result;
            }

            // Bỏ phần vẽ lố qua điểm đầu rồi resample lại
            pts = StrokeMath.Resample(StrokeMath.TrimClosedOverlap(resampled), GameConfig.RecognizerResample);
            Rect box = StrokeMath.BoundingBox(pts);
            float diag = Mathf.Max(1e-4f, StrokeMath.Diagonal(box));
            // Bỏ điểm cuối nếu trùng điểm đầu để không đếm 2 lần
            var loop = new List<Vector2>(pts);
            loop.RemoveAt(loop.Count - 1);

            // ---- 3a) Đường tròn ----
            Vector2 center = StrokeMath.Centroid(loop);
            float meanR = 0f;
            foreach (var p in loop) meanR += Vector2.Distance(p, center);
            meanR /= loop.Count;
            float varR = 0f, circleDist = 0f;
            foreach (var p in loop)
            {
                float d = Vector2.Distance(p, center) - meanR;
                varR += d * d;
                circleDist += Mathf.Abs(d);
            }
            float cv = Mathf.Sqrt(varR / loop.Count) / Mathf.Max(1e-5f, meanR);
            circleDist /= loop.Count;

            // ---- 3b) Ellipse ----
            var ell = FitEllipse(loop, center);

            // ---- 3c) Đa giác (RDP) ----
            var verts = StrokeMath.SimplifyClosed(pts, GameConfig.RdpEpsilonRatio * diag,
                GameConfig.CollinearAngle, 0.1f * diag);
            // Thử bỏ bớt đỉnh thừa (do rung tay) nếu sai số vẫn rất nhỏ
            if (verts.Count > 3)
                StrokeMath.ReduceVertices(verts, loop, GameConfig.PolygonMaxError * 0.5f * diag, 3);
            float polyDist = verts.Count >= 3 ? StrokeMath.MeanDistanceToPolyline(loop, verts, true) : float.MaxValue;

            float roundDist = Mathf.Min(circleDist, ell.valid ? ell.meanDist : float.MaxValue);
            bool polyCandidate = (verts.Count == 3 || verts.Count == 4) && polyDist / diag < GameConfig.PolygonMaxError;
            result.Debug = $"cv={cv:0.000} circ={circleDist / diag:0.000} ell={(ell.valid ? ell.meanDist / diag : -1):0.000} " +
                           $"asp={ell.aspect:0.00} verts={verts.Count} poly={polyDist / diag:0.000}";

            // ---- 3d) Đa giác theo độ cong (bền với góc bo tròn) ----
            var corner = CornerPolygon(loop, out float sideTurn, out int cornerCount);
            result.Debug += $" corners={cornerCount} side={sideTurn:0.00}";
            bool cornerOk = corner != null && sideTurn < GameConfig.PolygonSideTurnMax;

            // RDP đã ra đa giác khớp tốt → dùng RDP (đỉnh chính xác hơn); bộ dò góc cùng số đỉnh → đánh dấu tin cậy cao.
            // Hai cách KHÁC số đỉnh: RDP tách một góc bo tròn thành 2 đỉnh (sinh một cạnh rất ngắn) → tin bộ dò góc;
            // còn lại (vd. tứ giác hở mất góc, bộ dò góc bỏ sót) → tin RDP.
            bool rdpSplitCorner = cornerOk && cornerCount < verts.Count && ShortestEdgeRatio(verts) < 0.3f;
            if (polyCandidate && polyDist <= roundDist && !rdpSplitCorner)
            {
                var rr = ClassifyPolygon(result, verts, pts, polyDist / diag);
                rr.CornerPolygon = cornerOk && cornerCount == verts.Count;
                return rr;
            }
            if (cornerOk)
            {
                float err = StrokeMath.MeanDistanceToPolyline(loop, corner, true) / diag;
                if (err < GameConfig.PolygonMaxError * 2f)
                {
                    var pr = ClassifyPolygon(result, corner, pts, err);
                    pr.CornerPolygon = true;
                    pr.Confidence = Mathf.Max(pr.Confidence, 0.45f + 0.55f * (1f - sideTurn / GameConfig.PolygonSideTurnMax));
                    return pr;
                }
            }

            // ---- 4) Chọn mô hình khớp nhất ----

            if (cv < GameConfig.CircleMaxCV)
            {
                if (ell.valid && ell.aspect >= GameConfig.EllipseMinAspect && ell.meanDist < circleDist * 0.8f)
                    return MakeEllipse(result, ell, pts, center);
                result.Type = ShapeType.Circle;
                result.Confidence = Mathf.Clamp01(1f - cv / GameConfig.CircleMaxCV);
                result.CleanPoints = MakeCircle(center, meanR, pts);
                return result;
            }

            if (ell.valid && ell.aspect >= GameConfig.EllipseMinAspect && ell.relError < GameConfig.EllipseMaxError)
                return MakeEllipse(result, ell, pts, center);

            if ((verts.Count == 3 || verts.Count == 4) && polyDist / diag < GameConfig.PolygonMaxError * 1.5f)
                return ClassifyPolygon(result, verts, pts, polyDist / diag);

            return result;   // Unknown: giữ nét gốc
        }

        // ------------------------------------------------------------------
        // Đa giác
        // ------------------------------------------------------------------

        /// <summary>
        /// Dò góc theo độ cong trên vòng kín (điểm cách đều, không lặp điểm đầu):
        /// 1) Góc rẽ có dấu θᵢ tại mỗi điểm (trên bản làm mượt vòng tròn ±2 điểm để bớt rung tay).
        /// 2) Độ cong cộng dồn Eᵢ = Σθ trong cửa sổ ±n/16 điểm (một góc bo tròn trải trên nhiều điểm vẫn thành MỘT đỉnh).
        /// 3) Lấy đỉnh lớn nhất lần lượt (cách nhau ≥ n/6 điểm) khi Eᵢ ≥ max(30°, 0.4·đỉnh lớn nhất) → số góc.
        /// 4) sideTurn = Σ|θ| ở khúc giữa 60% mỗi cạnh / Σ|θ| toàn vòng.
        /// 5) Mỗi cạnh: đường thẳng khớp (PCA) với khúc giữa; đỉnh = giao điểm hai cạnh kề.
        /// Trả null nếu không phải 3–4 góc hoặc vòng tự cắt (tổng góc rẽ khác ±360°).
        /// </summary>
        public static List<Vector2> CornerPolygon(IList<Vector2> loop, out float sideTurn, out int corners)
        {
            sideTurn = 1f;
            corners = 0;
            int n = loop.Count;
            if (n < 24) return null;
            var sm = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 s = Vector2.zero;
                for (int j = -2; j <= 2; j++) s += loop[(i + j + n) % n];
                sm[i] = s / 5f;
            }
            var th = new float[n];
            float total = 0f, net = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = sm[i] - sm[(i - 1 + n) % n], b = sm[(i + 1) % n] - sm[i];
                th[i] = Mathf.Atan2(a.x * b.y - a.y * b.x, Vector2.Dot(a, b));
                total += Mathf.Abs(th[i]);
                net += th[i];
            }
            if (Mathf.Abs(net) < Mathf.PI * 1.5f || total < 1e-3f) return null;   // tự cắt (số 8) / suy biến
            // Tam giác / tứ giác là hình LỒI: đi một vòng chỉ rẽ một chiều, tổng |góc rẽ| ≈ 360°. Nét gập ngược / lõm
            // (chữ T, Y, N viết liền một nét) rẽ nhiều hơn hẳn → không phải đa giác.
            if (total > Mathf.Abs(net) * 1.35f) return null;
            float dir = Mathf.Sign(net);
            int w = Mathf.Max(2, n / 16);
            var e = new float[n];
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                for (int j = -w; j <= w; j++) s += th[(i + j + n) % n];
                e[i] = s * dir;
            }
            var suppressed = new bool[n];
            var peaks = new List<int>();
            int sep = Mathf.Max(3, n / 10);   // hai góc cách nhau ≥ n/10 điểm (cạnh ngắn của chữ nhật dẹt vẫn đủ 2 góc)
            float first = -1f;
            while (peaks.Count <= 6)
            {
                int best = -1;
                for (int i = 0; i < n; i++)
                    if (!suppressed[i] && (best < 0 || e[i] > e[best])) best = i;
                if (best < 0) break;
                if (first < 0f) first = e[best];
                if (e[best] < Mathf.Max(30f * Mathf.Deg2Rad, 0.4f * first)) break;
                peaks.Add(best);
                for (int j = -sep; j <= sep; j++) suppressed[(best + j + n) % n] = true;
            }
            corners = peaks.Count;
            if (corners != 3 && corners != 4) return null;
            peaks.Sort();

            float mid = 0f;
            var lines = new (Vector2 p, Vector2 d)[corners];
            var buf = new List<Vector2>();
            for (int s = 0; s < corners; s++)
            {
                int a = peaks[s], len = (peaks[(s + 1) % corners] - a + n) % n;
                buf.Clear();
                for (int k = Mathf.CeilToInt(len * 0.2f); k <= Mathf.FloorToInt(len * 0.8f); k++)
                {
                    int idx = (a + k) % n;
                    mid += Mathf.Abs(th[idx]);
                    buf.Add(loop[idx]);
                }
                if (buf.Count < 2) { buf.Clear(); buf.Add(loop[a]); buf.Add(loop[(a + len) % n]); }
                lines[s] = FitLine(buf);
            }
            sideTurn = mid / total;

            var verts = new List<Vector2>(corners);
            Rect box = StrokeMath.BoundingBox(loop);
            float diag = StrokeMath.Diagonal(box);
            for (int s = 0; s < corners; s++)
            {
                var l0 = lines[(s - 1 + corners) % corners];
                var l1 = lines[s];
                Vector2 v = loop[peaks[s]];
                if (Intersect(l0.p, l0.d, l1.p, l1.d, out Vector2 x) && Vector2.Distance(x, v) < 0.35f * diag) v = x;
                verts.Add(v);
            }
            return verts;
        }

        /// <summary>Cạnh ngắn nhất / cạnh dài nhất của đa giác kín.</summary>
        static float ShortestEdgeRatio(List<Vector2> v)
        {
            float mn = float.MaxValue, mx = 0f;
            for (int i = 0; i < v.Count; i++)
            {
                float l = Vector2.Distance(v[i], v[(i + 1) % v.Count]);
                mn = Mathf.Min(mn, l);
                mx = Mathf.Max(mx, l);
            }
            return mx > 0f ? mn / mx : 1f;
        }

        /// <summary>Đường thẳng khớp nhất (PCA): điểm = trọng tâm, hướng = trục chính.</summary>
        static (Vector2 p, Vector2 d) FitLine(List<Vector2> pts)
        {
            Vector2 c = StrokeMath.Centroid(pts);
            double sxx = 0, syy = 0, sxy = 0;
            foreach (var p in pts)
            {
                double dx = p.x - c.x, dy = p.y - c.y;
                sxx += dx * dx; syy += dy * dy; sxy += dx * dy;
            }
            float t = 0.5f * Mathf.Atan2((float)(2 * sxy), (float)(sxx - syy));
            return (c, new Vector2(Mathf.Cos(t), Mathf.Sin(t)));
        }

        static bool Intersect(Vector2 p, Vector2 d, Vector2 q, Vector2 e, out Vector2 x)
        {
            x = default;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-4f) return false;   // gần song song
            Vector2 w = q - p;
            float t = (w.x * e.y - w.y * e.x) / den;
            x = p + d * t;
            return true;
        }

        static ShapeResult ClassifyPolygon(ShapeResult r, List<Vector2> verts, IList<Vector2> pts, float relErr)
        {
            r.Confidence = Mathf.Clamp01(1f - relErr / (GameConfig.PolygonMaxError * 1.5f));
            if (verts.Count == 3)
            {
                r.Type = ShapeType.Triangle;
                r.CleanPoints = StrokeMath.AlignClosedTo(verts, pts);
                return r;
            }

            // Tứ giác: kiểm tra 4 góc vuông
            bool allRight = true;
            for (int i = 0; i < 4; i++)
            {
                float ang = StrokeMath.AngleAt(verts[(i + 3) % 4], verts[i], verts[(i + 1) % 4]);
                if (Mathf.Abs(ang - 90f) > GameConfig.RightAngleTolerance) allRight = false;
            }
            if (!allRight)
            {
                r.Type = ShapeType.Quadrilateral;
                r.CleanPoints = StrokeMath.AlignClosedTo(verts, pts);
                return r;
            }

            var rect = FitRectangle(verts, pts, out float halfW, out float halfH);
            // Tỉ lệ hai cạnh trong [0.85, 1.15] → hình vuông
            float ratio = halfW / Mathf.Max(1e-5f, halfH);
            if (ratio >= GameConfig.SquareMinRatio && ratio <= GameConfig.SquareMaxRatio)
            {
                r.Type = ShapeType.Square;
                float h = (halfW + halfH) * 0.5f;
                rect = FitRectangle(verts, pts, out _, out _, h);
            }
            else
            {
                r.Type = ShapeType.Rectangle;
            }
            r.CleanPoints = StrokeMath.AlignClosedTo(rect, pts);
            return r;
        }

        /// <summary>
        /// Dựng hình chữ nhật chuẩn từ 4 đỉnh gần vuông và các điểm của nét:
        /// 1) Hướng θ: trung bình hướng các cạnh theo chu kỳ 90° (lấy trung bình của 4θ trên đường tròn
        ///    rồi chia 4, để cạnh ngang và dọc cùng "bỏ phiếu" cho một hướng).
        /// 2) Ước lượng sơ bộ tâm, nửa rộng/cao từ 4 đỉnh.
        /// 3) Tinh chỉnh bằng bình phương tối thiểu: gán mỗi điểm của nét vào cạnh gần nhất,
        ///    vị trí mỗi cạnh = trung bình hình chiếu của các điểm thuộc cạnh đó (ít bị ảnh hưởng bởi
        ///    sai số vị trí đỉnh hơn).
        /// forceHalf &gt; 0 → hình vuông với nửa cạnh cho trước.
        /// </summary>
        static List<Vector2> FitRectangle(List<Vector2> v, IList<Vector2> pts, out float halfW, out float halfH,
            float forceHalf = -1f)
        {
            Vector2 c = StrokeMath.Centroid(v);
            float sx = 0f, sy = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 e = v[(i + 1) % 4] - v[i];
                float a = Mathf.Atan2(e.y, e.x) * 4f;
                sx += Mathf.Cos(a);
                sy += Mathf.Sin(a);
            }
            float theta = Mathf.Atan2(sy, sx) / 4f;
            Vector2 u = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            Vector2 w = new Vector2(-u.y, u.x);
            halfW = 0f;
            halfH = 0f;
            foreach (var p in v)
            {
                halfW += Mathf.Abs(Vector2.Dot(p - c, u));
                halfH += Mathf.Abs(Vector2.Dot(p - c, w));
            }
            halfW /= 4f;
            halfH /= 4f;

            // Tinh chỉnh theo từng cạnh: 0 = phải (+u), 1 = trái (-u), 2 = trên (+w), 3 = dưới (-w)
            var sum = new float[4];
            var cnt = new int[4];
            foreach (var p in pts)
            {
                float pu = Vector2.Dot(p - c, u), pw = Vector2.Dot(p - c, w);
                float[] d = { Mathf.Abs(pu - halfW), Mathf.Abs(pu + halfW), Mathf.Abs(pw - halfH), Mathf.Abs(pw + halfH) };
                int side = 0;
                for (int k = 1; k < 4; k++) if (d[k] < d[side]) side = k;
                sum[side] += side < 2 ? pu : pw;
                cnt[side]++;
            }
            if (cnt[0] > 0 && cnt[1] > 0 && cnt[2] > 0 && cnt[3] > 0)
            {
                float right = sum[0] / cnt[0], left = sum[1] / cnt[1], top = sum[2] / cnt[2], bottom = sum[3] / cnt[3];
                c += u * ((right + left) * 0.5f) + w * ((top + bottom) * 0.5f);
                halfW = (right - left) * 0.5f;
                halfH = (top - bottom) * 0.5f;
            }

            float hw = forceHalf > 0 ? forceHalf : halfW;
            float hh = forceHalf > 0 ? forceHalf : halfH;
            return new List<Vector2>
            {
                c + u * hw + w * hh,
                c - u * hw + w * hh,
                c - u * hw - w * hh,
                c + u * hw - w * hh,
            };
        }

        // ------------------------------------------------------------------
        // Tròn / Ellipse
        // ------------------------------------------------------------------

        public struct EllipseFit
        {
            public bool valid;
            public Vector2 center;
            public float angle;     // radian, hướng trục lớn
            public float a, b;      // bán trục lớn, bán trục nhỏ
            public float aspect;    // a / b
            public float meanDist;  // khoảng cách trung bình (theo tia) từ điểm tới ellipse
            public float relError;  // sai số bán kính tương đối trung bình
        }

        /// <summary>
        /// Khớp ellipse theo trục chính:
        /// 1) PCA: hướng trục lớn θ = ½·atan2(2Sxy, Sxx − Syy) từ ma trận hiệp phương sai.
        /// 2) Chiếu điểm lên hai trục (u, v); tìm A = 1/a², B = 1/b² sao cho Σ(A·u² + B·v² − 1)² nhỏ nhất
        ///    (bình phương tối thiểu tuyến tính, giải hệ 2×2).
        /// 3) Sai số: với mỗi điểm k = √(A·u² + B·v²); điểm nằm trên ellipse khi k = 1,
        ///    khoảng cách theo tia = ρ·|1 − 1/k|.
        /// </summary>
        public static EllipseFit FitEllipse(IList<Vector2> pts, Vector2 c)
        {
            var fit = new EllipseFit { center = c, aspect = 1f };
            double sxx = 0, syy = 0, sxy = 0;
            foreach (var p in pts)
            {
                double dx = p.x - c.x, dy = p.y - c.y;
                sxx += dx * dx; syy += dy * dy; sxy += dx * dy;
            }
            float theta = 0.5f * Mathf.Atan2((float)(2 * sxy), (float)(sxx - syy));
            Vector2 ax = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            Vector2 ay = new Vector2(-ax.y, ax.x);

            double s40 = 0, s22 = 0, s04 = 0, s20 = 0, s02 = 0;
            foreach (var p in pts)
            {
                double u = Vector2.Dot(p - c, ax), v = Vector2.Dot(p - c, ay);
                double u2 = u * u, v2 = v * v;
                s40 += u2 * u2; s22 += u2 * v2; s04 += v2 * v2; s20 += u2; s02 += v2;
            }
            double det = s40 * s04 - s22 * s22;
            if (System.Math.Abs(det) < 1e-12) return fit;
            double A = (s20 * s04 - s22 * s02) / det;
            double B = (s40 * s02 - s22 * s20) / det;
            if (A <= 0 || B <= 0) return fit;

            float a = (float)(1.0 / System.Math.Sqrt(A)), b = (float)(1.0 / System.Math.Sqrt(B));
            float dist = 0f, rel = 0f;
            foreach (var p in pts)
            {
                float u = Vector2.Dot(p - c, ax), v = Vector2.Dot(p - c, ay);
                float k = Mathf.Sqrt((float)(A * u * u + B * v * v));
                float rho = Mathf.Sqrt(u * u + v * v);
                if (k > 1e-5f)
                {
                    dist += rho * Mathf.Abs(1f - 1f / k);
                    rel += Mathf.Abs(1f - 1f / k);
                }
            }
            fit.valid = true;
            if (a >= b) { fit.a = a; fit.b = b; fit.angle = theta; }
            else { fit.a = b; fit.b = a; fit.angle = theta + Mathf.PI * 0.5f; }
            fit.aspect = fit.a / Mathf.Max(1e-5f, fit.b);
            fit.meanDist = dist / pts.Count;
            fit.relError = rel / pts.Count;
            return fit;
        }

        static ShapeResult MakeEllipse(ShapeResult r, EllipseFit e, IList<Vector2> pts, Vector2 center)
        {
            r.Type = ShapeType.Ellipse;
            r.Confidence = Mathf.Clamp01(1f - e.relError / GameConfig.EllipseMaxError);
            Vector2 ax = new Vector2(Mathf.Cos(e.angle), Mathf.Sin(e.angle));
            Vector2 ay = new Vector2(-ax.y, ax.x);
            // Tham số bắt đầu ứng với điểm đầu nét gốc, chiều quay giống nét gốc
            Vector2 d0 = pts[0] - center;
            float t0 = Mathf.Atan2(Vector2.Dot(d0, ay) / e.b, Vector2.Dot(d0, ax) / e.a);
            float dir = StrokeMath.SignedArea(pts) >= 0 ? 1f : -1f;
            int n = GameConfig.RecognizerResample;
            var list = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = t0 + dir * 2f * Mathf.PI * i / n;
                list.Add(center + ax * (e.a * Mathf.Cos(t)) + ay * (e.b * Mathf.Sin(t)));
            }
            r.CleanPoints = list;
            return r;
        }

        /// <summary>Sinh đường tròn bắt đầu tại góc của điểm đầu nét gốc, cùng chiều quay.</summary>
        static List<Vector2> MakeCircle(Vector2 c, float radius, IList<Vector2> pts)
        {
            Vector2 d0 = pts[0] - c;
            float a0 = Mathf.Atan2(d0.y, d0.x);
            float dir = StrokeMath.SignedArea(pts) >= 0 ? 1f : -1f;
            int n = GameConfig.RecognizerResample;
            var list = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float a = a0 + dir * 2f * Mathf.PI * i / n;
                list.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return list;
        }
    }
}
