using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;

namespace VeCuChiTay.Online
{
    /// <summary>Kết quả chấm một bên: xác suất đúng đề lúc hết giờ và thời điểm AI nhận ra (-1 = không nhận ra).</summary>
    public struct SideScore
    {
        public float FinalProb;
        public float FirstRecognizedMs;
        public bool Recognized => FirstRecognizedMs >= 0;
    }

    /// <summary>
    /// Luật thắng thua — GIỐNG HỆT server (server/nakama/src/match.ts decideWinner) để trận offline cho kết quả như online:
    /// - AI nhận đúng đề SỚM hơn thì thắng (chênh &gt; 300 ms);
    /// - không ai được nhận ra, hoặc nhận ra gần như cùng lúc → so xác suất đúng đề lúc hết giờ;
    /// - chênh xác suất &lt; 0.03 → hòa.
    /// </summary>
    public static class DuelRules
    {
        public const float RecognizeTieMs = 300f;
        public const float ProbTie = 0.03f;

        /// <summary>Trả về 0 nếu A thắng, 1 nếu B thắng, -1 nếu hòa.</summary>
        public static int Decide(SideScore a, SideScore b)
        {
            if (a.Recognized && !b.Recognized) return 0;
            if (b.Recognized && !a.Recognized) return 1;
            if (a.Recognized && b.Recognized && Mathf.Abs(a.FirstRecognizedMs - b.FirstRecognizedMs) > RecognizeTieMs)
                return a.FirstRecognizedMs < b.FirstRecognizedMs ? 0 : 1;
            if (Mathf.Abs(a.FinalProb - b.FinalProb) < ProbTie) return -1;
            return a.FinalProb > b.FinalProb ? 0 : 1;
        }

        /// <summary>
        /// Chấm theo thời gian trên máy (như ai-service /score): cho CNN đoán lại sau mỗi stepMs với các điểm
        /// đã vẽ tới mốc đó; nhận ra = đề đứng top-1 và xác suất ≥ threshold.
        /// strokes: tọa độ StrokeSpace (y xuống) + thời gian t (ms).
        /// </summary>
        public static SideScore ScoreTimeline(DrawingClassifier clf, int categoryIndex, List<NetStroke> strokes,
            float stepMs = 250f, float threshold = 0.5f)
        {
            var score = new SideScore { FinalProb = 0f, FirstRecognizedMs = -1f };
            if (clf == null || !clf.IsReady || categoryIndex < 0 || strokes == null || strokes.Count == 0) return score;
            float end = 0f;
            foreach (var s in strokes) if (s.t.Count > 0) end = Mathf.Max(end, s.t[s.t.Count - 1]);
            for (float t = stepMs; t <= end + stepMs; t += stepMs)
            {
                var part = Until(strokes, t);
                if (part.Count == 0) continue;
                var probs = clf.ClassifyBlocking(part);
                if (probs == null) break;
                if (ArgMax(probs) == categoryIndex && probs[categoryIndex] >= threshold)
                {
                    score.FirstRecognizedMs = t;
                    break;
                }
            }
            var full = clf.ClassifyBlocking(Until(strokes, float.MaxValue));
            if (full != null) score.FinalProb = full[categoryIndex];
            return score;
        }

        static List<DrawingRasterizer.ImageStroke> Until(List<NetStroke> strokes, float t)
        {
            var r = new List<DrawingRasterizer.ImageStroke>();
            foreach (var s in strokes)
            {
                int k = 0;
                while (k < s.t.Count && s.t[k] <= t) k++;
                if (s.t.Count == 0) k = s.x.Count;
                if (k == 0) continue;
                var x = new double[k];
                var y = new double[k];
                for (int i = 0; i < k; i++) { x[i] = s.x[i]; y[i] = s.y[i]; }
                r.Add(new DrawingRasterizer.ImageStroke(x, y));
            }
            return r;
        }

        static int ArgMax(float[] p)
        {
            int best = 0;
            for (int i = 1; i < p.Length; i++) if (p[i] > p[best]) best = i;
            return best;
        }
    }
}
