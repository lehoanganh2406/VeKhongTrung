using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// Hiệu ứng "nắn" nét vẽ tay thành hình chuẩn:
    /// resample nét gốc và hình chuẩn về CÙNG số điểm M (cách đều theo chiều dài),
    /// rồi nội suy tuyến tính từng cặp điểm i trong GameConfig.MorphDuration giây
    /// (dùng smoothstep để chuyển động mềm ở đầu và cuối).
    /// Kết thúc: thay bằng đúng các điểm của hình chuẩn (góc sắc nét).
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
    }
}
