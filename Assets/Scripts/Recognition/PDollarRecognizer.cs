using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Recognition
{
    /// <summary>Một điểm của đám mây điểm: tọa độ + chỉ số nét (để resample không nối giữa hai nét).</summary>
    public struct PPoint
    {
        public float X, Y;
        public int StrokeId;

        public PPoint(float x, float y, int id)
        {
            X = x;
            Y = y;
            StrokeId = id;
        }
    }

    /// <summary>Template đã chuẩn hóa: nhãn + N điểm.</summary>
    public class PointCloud
    {
        public string Label;
        public PPoint[] Points;
        public bool IsCustom;
    }

    /// <summary>Một kết quả ứng viên.</summary>
    public struct PMatch
    {
        public string Label;
        public float Distance;
        public float Score;
    }

    /// <summary>
    /// Bộ nhận dạng $P Point-Cloud (Vatavu, Anthony, Wobbrock — ICMI 2012).
    ///
    /// Ý tưởng: coi nét vẽ (một hoặc nhiều nét) là một ĐÁM MÂY ĐIỂM, bỏ qua thứ tự nét và hướng vẽ.
    /// Hai đám mây giống nhau nếu có thể ghép cặp điểm-điểm với tổng khoảng cách nhỏ.
    ///
    /// Các bước:
    ///  1) Resample: lấy N = 32 điểm cách đều nhau dọc theo các nét (không tính đoạn nhấc bút giữa hai nét).
    ///     Cải tiến nhỏ cho chữ tiếng Việt: mỗi nét được bảo đảm ít nhất MinPointsPerStroke điểm, để dấu mũ,
    ///     dấu móc, dấu chấm (rất ngắn) không bị "biến mất".
    ///  2) Chuẩn hóa tỉ lệ: co đều theo cạnh lớn nhất của khung bao (giữ tỉ lệ dài/rộng).
    ///  3) Tịnh tiến: đưa trọng tâm về gốc tọa độ.
    ///  4) So khớp tham lam (Greedy Cloud Match): thử ~√N điểm xuất phát; từ mỗi điểm xuất phát, lần lượt ghép
    ///     mỗi điểm của đám mây A với điểm GẦN NHẤT chưa được ghép của B. Điểm được ghép sớm có trọng số lớn
    ///     (w = 1 − thứ tự/N) vì lựa chọn của chúng "tự do" hơn. Làm theo cả hai chiều A→B và B→A, lấy nhỏ nhất.
    ///  5) Template có khoảng cách nhỏ nhất là kết quả. Điểm số = 1 − (khoảng cách trung bình có trọng số) / thang.
    /// </summary>
    public class PDollarRecognizer
    {
        public int N = GameConfig.PDollarPoints;
        public int MinPointsPerStroke = 3;
        readonly List<PointCloud> _templates = new List<PointCloud>();

        public IReadOnlyList<PointCloud> Templates => _templates;

        public void Clear() => _templates.Clear();

        public void AddTemplate(string label, IList<List<Vector2>> strokes, bool custom = false)
        {
            var pts = Normalize(strokes);
            if (pts != null) _templates.Add(new PointCloud { Label = label, Points = pts, IsCustom = custom });
        }

        public void RemoveCustomTemplates() => _templates.RemoveAll(t => t.IsCustom);

        /// <summary>
        /// Nhận dạng; trả về danh sách ứng viên (mỗi nhãn một lần, tốt nhất trước).
        /// filter: chỉ xét các nhãn thỏa điều kiện (null = tất cả).
        /// </summary>
        public List<PMatch> Recognize(IList<List<Vector2>> strokes, Func<string, bool> filter = null, int top = 3)
        {
            var result = new List<PMatch>();
            var pts = Normalize(strokes);
            if (pts == null) return result;
            var best = new Dictionary<string, float>();
            foreach (var t in _templates)
            {
                if (filter != null && !filter(t.Label)) continue;
                float d = GreedyCloudMatch(pts, t.Points);
                if (!best.TryGetValue(t.Label, out float old) || d < old) best[t.Label] = d;
            }
            foreach (var kv in best)
                result.Add(new PMatch { Label = kv.Key, Distance = kv.Value, Score = DistanceToScore(kv.Value, pts.Length) });
            result.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (result.Count > top) result.RemoveRange(top, result.Count - top);
            return result;
        }

        /// <summary>
        /// Đổi tổng khoảng cách có trọng số sang điểm 0..1:
        /// chia cho tổng trọng số (≈ N/2) được khoảng cách trung bình mỗi điểm (đơn vị: cạnh khung bao = 1),
        /// rồi điểm = 1 − trung bình / PDollarDistanceScale.
        /// </summary>
        public static float DistanceToScore(float d, int n)
        {
            float wsum = (n + 1) * 0.5f;
            return Mathf.Clamp01(1f - d / wsum / GameConfig.PDollarDistanceScale);
        }

        // ------------------------------------------------------------------ chuẩn hóa

        /// <summary>Resample + co tỉ lệ + tịnh tiến về trọng tâm. Trả về null nếu không có điểm.</summary>
        public PPoint[] Normalize(IList<List<Vector2>> strokes)
        {
            if (strokes == null || strokes.Count == 0) return null;
            var pts = Resample(strokes, N, MinPointsPerStroke);
            if (pts.Count == 0) return null;
            Scale(pts);
            TranslateToOrigin(pts);
            return pts.ToArray();
        }

        /// <summary>
        /// Resample N điểm: chia N cho các nét theo tỉ lệ độ dài (mỗi nét ≥ minPer điểm), rồi lấy mẫu cách đều
        /// trên từng nét. Nét có độ dài 0 (chấm) thì lặp lại điểm đó.
        /// </summary>
        public static List<PPoint> Resample(IList<List<Vector2>> strokes, int n, int minPer)
        {
            var valid = new List<List<Vector2>>();
            foreach (var s in strokes) if (s != null && s.Count > 0) valid.Add(s);
            var result = new List<PPoint>(n);
            if (valid.Count == 0) return result;

            int k = valid.Count;
            minPer = Mathf.Clamp(minPer, 1, Mathf.Max(1, n / k));
            var lengths = new float[k];
            float total = 0f;
            for (int i = 0; i < k; i++)
            {
                lengths[i] = PathLength(valid[i]);
                total += lengths[i];
            }
            // Chia điểm: mỗi nét minPer điểm, phần còn lại chia theo độ dài
            var counts = new int[k];
            int remaining = n - minPer * k;
            int assigned = 0;
            for (int i = 0; i < k; i++)
            {
                int extra = total > 1e-6f ? Mathf.FloorToInt(remaining * lengths[i] / total) : remaining / k;
                counts[i] = minPer + extra;
                assigned += counts[i];
            }
            // Phần dư do làm tròn: cộng vào các nét dài nhất
            while (assigned < n)
            {
                int longest = 0;
                for (int i = 1; i < k; i++) if (lengths[i] / counts[i] > lengths[longest] / counts[longest]) longest = i;
                counts[longest]++;
                assigned++;
            }

            for (int i = 0; i < k; i++)
            {
                var r = VeCuChiTay.Shapes.StrokeMath.Resample(valid[i], counts[i]);
                foreach (var p in r) result.Add(new PPoint(p.x, p.y, i));
            }
            return result;
        }

        static float PathLength(List<Vector2> s)
        {
            float l = 0f;
            for (int i = 1; i < s.Count; i++) l += Vector2.Distance(s[i - 1], s[i]);
            return l;
        }

        /// <summary>Co đều để cạnh lớn nhất của khung bao = 1 (giữ tỉ lệ).</summary>
        static void Scale(List<PPoint> pts)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in pts)
            {
                minX = Mathf.Min(minX, p.X); minY = Mathf.Min(minY, p.Y);
                maxX = Mathf.Max(maxX, p.X); maxY = Mathf.Max(maxY, p.Y);
            }
            float size = Mathf.Max(maxX - minX, maxY - minY);
            if (size < 1e-6f) size = 1f;
            for (int i = 0; i < pts.Count; i++)
                pts[i] = new PPoint((pts[i].X - minX) / size, (pts[i].Y - minY) / size, pts[i].StrokeId);
        }

        static void TranslateToOrigin(List<PPoint> pts)
        {
            float cx = 0f, cy = 0f;
            foreach (var p in pts) { cx += p.X; cy += p.Y; }
            cx /= pts.Count;
            cy /= pts.Count;
            for (int i = 0; i < pts.Count; i++) pts[i] = new PPoint(pts[i].X - cx, pts[i].Y - cy, pts[i].StrokeId);
        }

        // ------------------------------------------------------------------ so khớp

        /// <summary>Thử các điểm xuất phát cách nhau step = ⌊N^(1−ε)⌋ (ε = 0.5), cả hai chiều; lấy nhỏ nhất.</summary>
        public static float GreedyCloudMatch(PPoint[] pts, PPoint[] tmpl)
        {
            int n = Mathf.Min(pts.Length, tmpl.Length);
            const float eps = 0.5f;
            int step = Mathf.Max(1, Mathf.FloorToInt(Mathf.Pow(n, 1f - eps)));
            float min = float.MaxValue;
            var matched = new bool[n];
            for (int i = 0; i < n; i += step)
            {
                float d1 = CloudDistance(pts, tmpl, n, i, matched);
                float d2 = CloudDistance(tmpl, pts, n, i, matched);
                min = Mathf.Min(min, Mathf.Min(d1, d2));
            }
            return min;
        }

        /// <summary>
        /// Ghép tham lam bắt đầu từ điểm `start` của A: mỗi điểm A[i] ghép với điểm gần nhất chưa ghép của B,
        /// cộng khoảng cách nhân trọng số w = 1 − ((i − start + n) mod n) / n.
        /// </summary>
        static float CloudDistance(PPoint[] a, PPoint[] b, int n, int start, bool[] matched)
        {
            Array.Clear(matched, 0, n);
            float sum = 0f;
            int i = start;
            do
            {
                int idx = -1;
                float best = float.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    if (matched[j]) continue;
                    float dx = a[i].X - b[j].X, dy = a[i].Y - b[j].Y;
                    float d = dx * dx + dy * dy;
                    if (d < best) { best = d; idx = j; }
                }
                matched[idx] = true;
                float w = 1f - ((i - start + n) % n) / (float)n;
                sum += w * Mathf.Sqrt(best);
                i = (i + 1) % n;
            } while (i != start);
            return sum;
        }
    }
}
