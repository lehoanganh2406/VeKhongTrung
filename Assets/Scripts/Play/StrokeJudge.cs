using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Play
{
    /// <summary>Kết quả chấm CẢ BỨC VẼ so với hình mẫu.</summary>
    public class DrawingVerdict
    {
        public bool Passed;
        /// <summary>Tỉ lệ hình mẫu đã được tô qua (0..1), tính trên toàn bộ các nét mẫu.</summary>
        public float Coverage;
        /// <summary>Độ phủ của nét mẫu được tô ÍT nhất — một nét bị bỏ sót sẽ kéo giá trị này xuống.</summary>
        public float MinStrokeCoverage;
        /// <summary>Tỉ lệ mực của bé nằm sát hình mẫu (0..1) — vẽ nguệch ngoạc / lệch ra ngoài thì thấp.</summary>
        public float Precision;
        /// <summary>Khoảng cách trung bình từ nét bé tới hình mẫu (world unit).</summary>
        public float MeanDistance;
        /// <summary>1 − độ lệch TB / tol (0..1).</summary>
        public float Accuracy;
        public float[] StrokeCoverage = new float[0];
        /// <summary>Các đoạn của hình mẫu CHƯA được tô (để tô sáng nhắc bé).</summary>
        public readonly List<List<Vector2>> Missing = new List<List<Vector2>>();
        /// <summary>Chỉ số (trong danh sách nét đưa vào) các nét của bé phần lớn nằm ngoài hình mẫu.</summary>
        public readonly List<int> StrayStrokes = new List<int>();
        public bool Empty;
    }

    /// <summary>
    /// Chấm bức vẽ TỰ DO theo hình mẫu (bé vẽ bao nhiêu nét, thứ tự, hướng nào cũng được — chỉ so HÌNH):
    /// - Độ phủ: lấy mẫu đều nét mẫu mỗi ~tol/3; một điểm mẫu "đã tô" nếu có mực của bé trong bán kính tol.
    ///   Phải đạt cho TỪNG nét mẫu (MinStrokeCoverage ≥ TraceCoverage[độ khó]) → thiếu một nét / nửa nét là chưa xong.
    /// - Độ chính xác: tỉ lệ điểm mực của bé cách hình mẫu ≤ tol (Precision ≥ TracePrecision[độ khó])
    ///   → tô nguệch ngoạc phủ kín cả vùng KHÔNG qua được.
    /// - tol = TraceTolerance[độ khó] · đường chéo khung hình mẫu.
    /// - Điểm 0..100 = 50·độ phủ + 30·độ chính xác + 20·(1 − độ lệch TB / tol) − phạt mỗi lần bấm ✓ khi chưa đạt.
    /// </summary>
    public static class StrokeJudge
    {
        public static DrawingVerdict JudgeDrawing(IList<List<Vector2>> player, IList<List<Vector2>> targets, float tolerance,
            float minCoverage, float minPrecision)
        {
            var v = new DrawingVerdict { StrokeCoverage = new float[targets.Count] };
            float spacing = Mathf.Clamp(tolerance / 4f, 0.02f, 0.08f);

            // Mực của bé: lấy mẫu dày theo khoảng cách (nét chạm 1 điểm vẫn giữ)
            var ink = new List<List<Vector2>>();
            var inkIndex = new List<int>();   // chỉ số nét gốc trong `player`
            int inkCount = 0;
            for (int pi = 0; pi < player.Count; pi++)
            {
                var s = player[pi];
                if (s == null || s.Count == 0) continue;
                var r = s.Count == 1 ? new List<Vector2>(s) : StrokeMath.ResampleBySpacing(s, spacing);
                ink.Add(r);
                inkIndex.Add(pi);
                inkCount += r.Count;
            }
            v.Empty = inkCount == 0;

            // 1) Độ phủ từng nét mẫu + các đoạn còn thiếu
            int coveredAll = 0, totalAll = 0;
            v.MinStrokeCoverage = 1f;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                bool dot = StrokeMath.PathLength(t) < tolerance * 1.5f;
                var tp = dot ? new List<Vector2> { StrokeMath.Centroid(t) } : StrokeMath.ResampleBySpacing(t, Mathf.Max(0.03f, tolerance / 3f));
                float radius = dot ? tolerance * 1.5f : tolerance;
                int covered = 0;
                List<Vector2> run = null;
                foreach (var p in tp)
                {
                    bool ok = NearestInk(p, ink) <= radius;
                    if (ok) covered++;
                    if (!ok) { run ??= new List<Vector2>(); run.Add(p); }
                    else if (run != null) { AddMissing(v, run, dot); run = null; }
                }
                if (run != null) AddMissing(v, run, dot);
                float c = tp.Count == 0 ? 1f : covered / (float)tp.Count;
                v.StrokeCoverage[i] = c;
                v.MinStrokeCoverage = Mathf.Min(v.MinStrokeCoverage, c);
                coveredAll += covered;
                totalAll += tp.Count;
            }
            v.Coverage = totalAll == 0 ? 0f : coveredAll / (float)totalAll;
            if (v.Empty) { v.MinStrokeCoverage = 0f; v.Coverage = 0f; return v; }

            // 2) Độ chính xác: mực nằm sát hình mẫu; nét lạc (phần lớn ngoài mẫu) được ghi lại
            int near = 0;
            float sum = 0f;
            for (int si = 0; si < ink.Count; si++)
            {
                int nearHere = 0;
                foreach (var p in ink[si])
                {
                    float d = DistanceToTargets(p, targets);
                    sum += d;
                    if (d <= tolerance) { near++; nearHere++; }
                }
                bool longEnough = ink[si].Count * spacing > tolerance;
                if (longEnough && nearHere < ink[si].Count * 0.5f) v.StrayStrokes.Add(inkIndex[si]);
            }
            v.Precision = near / (float)inkCount;
            v.MeanDistance = sum / inkCount;
            v.Accuracy = Mathf.Clamp01(1f - v.MeanDistance / tolerance);
            v.Passed = v.MinStrokeCoverage >= minCoverage && v.Precision >= minPrecision;
            return v;
        }

        /// <summary>Chấm theo độ khó (dung sai, ngưỡng lấy trong GameConfig).</summary>
        public static DrawingVerdict JudgeDrawing(IList<List<Vector2>> player, IList<List<Vector2>> targets, float size, int difficulty)
        {
            int d = Mathf.Clamp(difficulty, 0, GameConfig.TraceTolerance.Length - 1);
            return JudgeDrawing(player, targets, GameConfig.TraceTolerance[d] * size, GameConfig.TraceCoverage[d], GameConfig.TracePrecision[d]);
        }

        /// <summary>
        /// Bài KIỂM TRA (vẽ từ trí nhớ, không có nét mờ): bé vẽ ở đâu, to nhỏ thế nào cũng được → co đều + dời bức vẽ sao cho
        /// cạnh dài khung bao trùng cạnh dài khung hình mẫu, tâm trùng tâm (giữ tỉ lệ ngang/dọc của bé), rồi chấm như màn tô
        /// với ngưỡng dễ hơn (GameConfig.QuizTolerance/QuizCoverage/QuizPrecision).
        /// </summary>
        public static DrawingVerdict JudgeQuiz(IList<List<Vector2>> player, IList<List<Vector2>> targets)
        {
            var fitted = FitToTargets(player, targets);
            Rect t = StrokeMath.BoundsOf(targets);
            float size = Mathf.Max(0.01f, t.size.magnitude);
            return JudgeDrawing(fitted, targets, GameConfig.QuizTolerance * size, GameConfig.QuizCoverage, GameConfig.QuizPrecision);
        }

        /// <summary>Co đều + dời các nét của bé vào khung hình mẫu (cạnh dài ↔ cạnh dài, tâm ↔ tâm).</summary>
        public static List<List<Vector2>> FitToTargets(IList<List<Vector2>> player, IList<List<Vector2>> targets) =>
            StrokeMath.FitToBounds(player, StrokeMath.BoundsOf(targets));

        /// <summary>Số sao bài kiểm tra theo số câu đúng: đúng hết 3★, ≥ 60% 2★, có câu đúng 1★.</summary>
        public static int QuizStars(int correct, int total)
        {
            if (total <= 0 || correct <= 0) return 0;
            float r = correct / (float)total;
            return r >= 0.999f ? 3 : r >= 0.6f ? 2 : 1;
        }

        /// <summary>
        /// Điểm màn (0..100) và số sao: đạt thì ít nhất 1 sao (khích lệ trẻ), ≥ KidStar2 → 2 sao, ≥ KidStar3 → 3 sao.
        /// Mỗi lần bấm ✓ khi chưa xong trừ RetryPenalty.
        /// </summary>
        public static (float score, int stars) LevelScore(DrawingVerdict v, int retries)
        {
            float raw = 100f * (0.5f * v.Coverage + 0.3f * v.Precision + 0.2f * v.Accuracy);
            float score = Mathf.Clamp(raw - retries * GameConfig.RetryPenalty, 0f, 100f);
            int stars = score >= GameConfig.KidStar3 ? 3 : score >= GameConfig.KidStar2 ? 2 : 1;
            return (score, stars);
        }

        public static int FreeCheckStars(float pdollarScore) =>
            pdollarScore >= GameConfig.FreeStar3 ? 3 : pdollarScore >= GameConfig.FreeStar2 ? 2 : 1;

        static void AddMissing(DrawingVerdict v, List<Vector2> run, bool dot)
        {
            if (dot || run.Count == 1) run = new List<Vector2> { run[0], run[0] + new Vector2(0.01f, 0f) };
            v.Missing.Add(run);
        }



        static float NearestInk(Vector2 p, List<List<Vector2>> ink)
        {
            float best = float.MaxValue;
            foreach (var s in ink)
                foreach (var q in s)
                {
                    float d = (q - p).sqrMagnitude;
                    if (d < best) best = d;
                }
            return Mathf.Sqrt(best);
        }

        static float DistanceToTargets(Vector2 p, IList<List<Vector2>> targets)
        {
            float best = float.MaxValue;
            foreach (var t in targets)
            {
                float d = t.Count == 1 ? Vector2.Distance(p, t[0]) : StrokeMath.DistanceToPolyline(p, t, false);
                if (d < best) best = d;
            }
            return best;
        }
    }
}
