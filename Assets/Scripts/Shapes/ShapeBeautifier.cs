using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// Hiệu ứng "nắn" nét vẽ tay thành hình/chữ chuẩn:
    /// resample nét gốc và nét chuẩn về CÙNG số điểm M (cách đều theo chiều dài),
    /// rồi nội suy tuyến tính từng cặp điểm i trong GameConfig.MorphDuration giây
    /// (smoothstep để chuyển động mềm ở đầu và cuối). Kết thúc: thay bằng đúng các điểm chuẩn.
    ///
    /// Với NHÓM NÉT (chữ nhiều nét) số nét gốc và nét chuẩn có thể khác nhau:
    /// - Ghép cặp tham lam theo khoảng cách trọng tâm: lần lượt chọn cặp (nét gốc, nét chuẩn) gần nhau nhất.
    /// - Nét chuẩn có cặp: morph từ nét gốc (đảo chiều nét gốc nếu khớp đầu–cuối tốt hơn).
    /// - Nét chuẩn không có cặp: "mọc" ra từ trọng tâm của nó.
    /// - Nét gốc thừa: co về trọng tâm rồi biến mất.
    /// </summary>
    public class ShapeBeautifier : MonoBehaviour
    {
        const int MorphPoints = 128;

        public void Morph(Stroke stroke, ShapeResult shape, Action onDone = null)
        {
            if (stroke == null || !stroke.IsAlive || shape == null || shape.CleanPoints.Count < 2) return;
            StartCoroutine(MorphRoutine(stroke, shape.CleanPoints, onDone));
        }

        IEnumerator MorphRoutine(Stroke stroke, List<Vector2> target, Action onDone)
        {
            var from = StrokeMath.Resample(stroke.Points, MorphPoints);
            var to = StrokeMath.Resample(target, MorphPoints);
            var current = new List<Vector2>(from);
            float t = 0f;
            while (t < 1f)
            {
                if (!stroke.IsAlive) yield break;   // nét bị xóa (hoàn tác) giữa chừng
                t += Time.deltaTime / Mathf.Max(0.01f, GameConfig.MorphDuration);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                for (int i = 0; i < MorphPoints; i++) current[i] = Vector2.LerpUnclamped(from[i], to[i], k);
                stroke.SetPoints(current);
                yield return null;
            }
            if (!stroke.IsAlive) yield break;
            stroke.SetPoints(target);
            onDone?.Invoke();
        }

        /// <summary>Nắn cả nhóm nét thành các nét chuẩn. Trả về các nét mới (đã nằm trong DrawingManager).</summary>
        public List<Stroke> MorphGroup(DrawingManager dm, List<Stroke> sources, List<List<Vector2>> targets, Action onDone = null)
        {
            var created = new List<Stroke>();
            if (sources.Count == 0 || targets.Count == 0) return created;
            Color color = sources[0].Color;
            float width = sources[0].Width;

            var src = new List<List<Vector2>>();
            foreach (var s in sources) if (s.IsAlive && s.Count > 0) src.Add(new List<Vector2>(s.Points));
            var pairs = MatchStrokes(src, targets);   // pairs[j] = chỉ số nét gốc cho nét chuẩn j, hoặc -1

            var froms = new List<List<Vector2>>();
            var tos = new List<List<Vector2>>();
            for (int j = 0; j < targets.Count; j++)
            {
                var to = StrokeMath.Resample(targets[j], MorphPoints);
                List<Vector2> from;
                if (pairs[j] >= 0)
                {
                    from = StrokeMath.Resample(src[pairs[j]], MorphPoints);
                    // Đảo chiều nét gốc nếu đầu/cuối khớp ngược
                    float same = (from[0] - to[0]).sqrMagnitude + (from[MorphPoints - 1] - to[MorphPoints - 1]).sqrMagnitude;
                    float flip = (from[0] - to[MorphPoints - 1]).sqrMagnitude + (from[MorphPoints - 1] - to[0]).sqrMagnitude;
                    if (flip < same) from.Reverse();
                }
                else
                {
                    Vector2 c = StrokeMath.Centroid(to);
                    from = new List<Vector2>(MorphPoints);
                    for (int i = 0; i < MorphPoints; i++) from.Add(c);
                }
                froms.Add(from);
                tos.Add(to);
                created.Add(dm.AddStroke(from, color, width));
            }

            // Nét gốc thừa → nét tạm co về trọng tâm
            var leftovers = new List<Stroke>();
            var leftoverFrom = new List<List<Vector2>>();
            var leftoverTo = new List<List<Vector2>>();
            for (int i = 0; i < src.Count; i++)
            {
                if (Array.IndexOf(pairs, i) >= 0) continue;
                var f = StrokeMath.Resample(src[i], MorphPoints);
                Vector2 c = StrokeMath.Centroid(f);
                var t = new List<Vector2>(MorphPoints);
                for (int k = 0; k < MorphPoints; k++) t.Add(c);
                leftovers.Add(dm.CreateDetachedStroke(f, color, width));
                leftoverFrom.Add(f);
                leftoverTo.Add(t);
            }

            foreach (var s in sources) dm.RemoveStroke(s);
            StartCoroutine(GroupRoutine(created, froms, tos, targets, leftovers, leftoverFrom, leftoverTo, onDone));
            return created;
        }

        IEnumerator GroupRoutine(List<Stroke> strokes, List<List<Vector2>> froms, List<List<Vector2>> tos,
            List<List<Vector2>> finals, List<Stroke> temps, List<List<Vector2>> tFrom, List<List<Vector2>> tTo, Action onDone)
        {
            var buf = new List<Vector2>(MorphPoints);
            for (int i = 0; i < MorphPoints; i++) buf.Add(Vector2.zero);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, GameConfig.MorphDuration);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                for (int s = 0; s < strokes.Count; s++)
                {
                    if (!strokes[s].IsAlive) continue;
                    for (int i = 0; i < MorphPoints; i++) buf[i] = Vector2.LerpUnclamped(froms[s][i], tos[s][i], k);
                    strokes[s].SetPoints(buf);
                }
                for (int s = 0; s < temps.Count; s++)
                {
                    for (int i = 0; i < MorphPoints; i++) buf[i] = Vector2.LerpUnclamped(tFrom[s][i], tTo[s][i], k);
                    temps[s].SetPoints(buf);
                    var c = temps[s].Color;
                    c.a = 1f - k;
                    temps[s].SetColor(c);
                }
                yield return null;
            }
            for (int s = 0; s < strokes.Count; s++) if (strokes[s].IsAlive) strokes[s].SetPoints(finals[s]);
            foreach (var tmp in temps) tmp.Destroy();
            onDone?.Invoke();
        }

        /// <summary>Ghép cặp tham lam theo khoảng cách trọng tâm. Trả về mảng: nét chuẩn j → nét gốc (hoặc −1).</summary>
        public static int[] MatchStrokes(List<List<Vector2>> src, List<List<Vector2>> dst)
        {
            var pairs = new int[dst.Count];
            for (int j = 0; j < pairs.Length; j++) pairs[j] = -1;
            var usedSrc = new bool[src.Count];
            var sc = new Vector2[src.Count];
            var dc = new Vector2[dst.Count];
            for (int i = 0; i < src.Count; i++) sc[i] = StrokeMath.Centroid(src[i]);
            for (int j = 0; j < dst.Count; j++) dc[j] = StrokeMath.Centroid(dst[j]);
            int rounds = Mathf.Min(src.Count, dst.Count);
            for (int r = 0; r < rounds; r++)
            {
                float best = float.MaxValue;
                int bi = -1, bj = -1;
                for (int i = 0; i < src.Count; i++)
                {
                    if (usedSrc[i]) continue;
                    for (int j = 0; j < dst.Count; j++)
                    {
                        if (pairs[j] >= 0) continue;
                        float d = (sc[i] - dc[j]).sqrMagnitude;
                        if (d < best) { best = d; bi = i; bj = j; }
                    }
                }
                if (bi < 0) break;
                usedSrc[bi] = true;
                pairs[bj] = bi;
            }
            return pairs;
        }
    }
}
