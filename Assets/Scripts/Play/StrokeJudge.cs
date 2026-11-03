using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Challenge;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Play
{
    /// <summary>Kết quả chấm một nét.</summary>
    public struct StrokeVerdict
    {
        public bool Passed;
        public bool TooShort;      // chạm nhầm (nét quá ngắn) → bỏ qua, không phạt
        public float MeanDistance; // world unit
        public float Coverage;     // 0..1
        public float Accuracy;     // 0..1
    }

    /// <summary>
    /// Chấm MỘT nét người chơi so với MỘT nét mẫu (dung sai rộng, không xét hướng vẽ):
    /// - Độ lệch: khoảng cách trung bình từ các điểm nét người chơi tới nét mẫu.
    /// - Độ phủ: tỉ lệ điểm của nét mẫu nằm trong bán kính tol của nét người chơi.
    /// - Đạt khi độ lệch ≤ tol và độ phủ ≥ coverageMin; tol = TraceTolerance[độ khó] · kích thước màn.
    /// - Accuracy = 1 − độ lệch / (2·tol) (dùng để tính sao).
    /// </summary>
    public static class StrokeJudge
    {
        public static StrokeVerdict Judge(IList<Vector2> player, IList<Vector2> target, float tolerance, float coverageMin)
        {
            var v = new StrokeVerdict();
            if (player == null || player.Count == 0 || target == null || target.Count == 0) { v.TooShort = true; return v; }

            float targetLen = StrokeMath.PathLength(target);
            float playerLen = StrokeMath.PathLength(player);
            bool targetIsDot = targetLen < tolerance * 1.5f;
            if (!targetIsDot && playerLen < Mathf.Min(0.15f * targetLen, tolerance)) { v.TooShort = true; return v; }

            var pp = ScoreCalculator.ResampleBySpacing(player, 0.04f);
            float sum = 0f;
            foreach (var p in pp) sum += StrokeMath.DistanceToPolyline(p, target, false);
            v.MeanDistance = sum / pp.Count;

            var tp = ScoreCalculator.ResampleBySpacing(target, 0.08f);
            float radius = tolerance;
            int covered = 0;
            foreach (var p in tp) if (StrokeMath.DistanceToPolyline(p, pp, false) <= radius) covered++;
            v.Coverage = covered / (float)tp.Count;

            v.Accuracy = Mathf.Clamp01(1f - v.MeanDistance / (2f * tolerance));
            v.Passed = v.MeanDistance <= tolerance && v.Coverage >= coverageMin;
            return v;
        }

        /// <summary>
        /// Điểm màn (0..100) = độ chính xác trung bình các nét − phạt nhẹ mỗi lần vẽ lại;
        /// tô xong luôn ≥ 1 sao (khích lệ trẻ), ≥ KidStar2 → 2 sao, ≥ KidStar3 → 3 sao.
        /// </summary>
        public static (float score, int stars) LevelScore(IList<float> accuracies, int retries)
        {
            if (accuracies.Count == 0) return (0f, 1);
            float avg = 0f;
            foreach (var a in accuracies) avg += a;
            avg = avg / accuracies.Count * 100f;
            float score = Mathf.Clamp(avg - retries * Core.GameConfig.RetryPenalty, 0f, 100f);
            int stars = score >= Core.GameConfig.KidStar3 ? 3 : score >= Core.GameConfig.KidStar2 ? 2 : 1;
            return (score, stars);
        }

        public static int FreeCheckStars(float pdollarScore) =>
            pdollarScore >= Core.GameConfig.FreeStar3 ? 3 : pdollarScore >= Core.GameConfig.FreeStar2 ? 2 : 1;
    }
}
