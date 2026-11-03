using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Challenge
{
    /// <summary>Kết quả chấm điểm một lượt vẽ theo mẫu.</summary>
    public class ScoreResult
    {
        public float Accuracy;        // 0..100
        public float Coverage;        // 0..100
        public float Score;           // 0..100
        public int Stars;             // 0..3
        public float MeanDistance;    // world unit
        public float TemplateSize;
        /// <summary>Điểm của nét người chơi (đã resample) theo từng nét, kèm khoảng cách tới mẫu — dùng vẽ heatmap.</summary>
        public readonly List<List<Vector2>> PlayerPoints = new List<List<Vector2>>();
        public readonly List<List<float>> PlayerDistances = new List<List<float>>();
    }

    /// <summary>
    /// Chấm điểm vẽ theo mẫu:
    /// - accuracy: khoảng cách trung bình d̄ từ mỗi điểm nét người chơi tới đường mẫu gần nhất,
    ///   quy về 0–100 theo kích thước mẫu S: accuracy = 100·max(0, 1 − d̄ / (k·S)), k = AccuracyTolerance.
    /// - coverage: % điểm mẫu có nét người chơi đi qua trong bán kính r = CoverageRadiusRatio·S.
    /// - score = 0.7·accuracy + 0.3·coverage;  ≥85 ★★★, ≥65 ★★, ≥40 ★.
    /// Chống "gian lận" vẽ một chấm nhỏ đúng trên mẫu (accuracy cao nhưng không vẽ gì):
    /// nếu coverage &lt; 50% thì accuracy được nhân thêm hệ số coverage/50%.
    /// </summary>
    public static class ScoreCalculator
    {
        const float PlayerSpacing = 0.05f;
        const float TemplateSpacing = 0.1f;

        public static ScoreResult Compute(TemplateShape template, IEnumerable<IList<Vector2>> playerStrokes)
        {
            var r = new ScoreResult { TemplateSize = template.Size };
            float size = r.TemplateSize;

            // 1) Resample nét người chơi theo khoảng cách cố định, tính khoảng cách từng điểm tới mẫu
            int count = 0;
            float sum = 0f;
            foreach (var stroke in playerStrokes)
            {
                if (stroke == null || stroke.Count == 0) continue;
                var pts = ResampleBySpacing(stroke, PlayerSpacing);
                var dists = new List<float>(pts.Count);
                foreach (var p in pts)
                {
                    float d = DistanceToTemplate(p, template);
                    dists.Add(d);
                    sum += d;
                    count++;
                }
                r.PlayerPoints.Add(pts);
                r.PlayerDistances.Add(dists);
            }
            if (count == 0) return r;
            r.MeanDistance = sum / count;
            float accuracy = Mathf.Clamp01(1f - r.MeanDistance / (GameConfig.AccuracyTolerance * size));

            // 2) Độ phủ: điểm mẫu nào nằm gần nét người chơi
            float radius = GameConfig.CoverageRadiusRatio * size;
            int covered = 0, total = 0;
            foreach (var ts in template.Strokes)
            {
                foreach (var tp in ResampleBySpacing(ts, TemplateSpacing))
                {
                    total++;
                    foreach (var pp in r.PlayerPoints)
                    {
                        if (StrokeMath.DistanceToPolyline(tp, pp, false) <= radius) { covered++; break; }
                    }
                }
            }
            float coverage = total > 0 ? covered / (float)total : 0f;

            // 3) Phạt khi vẽ quá ít
            if (coverage < 0.5f) accuracy *= coverage / 0.5f;

            r.Accuracy = accuracy * 100f;
            r.Coverage = coverage * 100f;
            r.Score = GameConfig.AccuracyWeight * r.Accuracy + GameConfig.CoverageWeight * r.Coverage;
            r.Stars = StarsFor(r.Score);
            return r;
        }

        public static int StarsFor(float score)
        {
            if (score >= GameConfig.Star3) return 3;
            if (score >= GameConfig.Star2) return 2;
            if (score >= GameConfig.Star1) return 1;
            return 0;
        }

        public static float DistanceToTemplate(Vector2 p, TemplateShape t)
        {
            float best = float.MaxValue;
            foreach (var s in t.Strokes) best = Mathf.Min(best, StrokeMath.DistanceToPolyline(p, s, false));
            return best;
        }

        /// <summary>Resample theo khoảng cách (số điểm tỉ lệ với độ dài nét).</summary>
        public static List<Vector2> ResampleBySpacing(IList<Vector2> pts, float spacing)
        {
            float len = StrokeMath.PathLength(pts);
            int n = Mathf.Max(2, Mathf.CeilToInt(len / spacing) + 1);
            if (pts.Count == 1) return new List<Vector2> { pts[0] };
            return StrokeMath.Resample(pts, n);
        }

        /// <summary>Màu heatmap theo khoảng cách: xanh (sát mẫu) / vàng / đỏ (lệch xa).</summary>
        public static Color HeatColor(float distance, float templateSize)
        {
            if (distance <= GameConfig.HeatGreenRatio * templateSize) return new Color(0.25f, 0.9f, 0.35f);
            if (distance <= GameConfig.HeatYellowRatio * templateSize) return new Color(1f, 0.85f, 0.2f);
            return new Color(1f, 0.3f, 0.25f);
        }
    }
}
