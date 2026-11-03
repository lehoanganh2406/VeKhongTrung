using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Challenge
{
    /// <summary>
    /// Tô lại nét người chơi theo độ lệch so với mẫu (heatmap xanh/vàng/đỏ).
    /// LineRenderer chỉ hỗ trợ gradient tối đa 8 mốc màu, nên ta chia nét thành các "đoạn liền"
    /// có cùng màu, mỗi đoạn là một LineRenderer (hai đoạn kề nhau dùng chung 1 điểm nối).
    /// </summary>
    public class HeatmapRenderer : MonoBehaviour
    {
        Transform _root;

        void Awake()
        {
            _root = new GameObject("Heatmap").transform;
            _root.SetParent(transform, false);
        }

        public void Show(ScoreResult result, float width)
        {
            Clear();
            for (int s = 0; s < result.PlayerPoints.Count; s++)
            {
                var pts = result.PlayerPoints[s];
                var dists = result.PlayerDistances[s];
                if (pts.Count == 0) continue;
                var run = new List<Vector2> { pts[0] };
                Color runColor = ScoreCalculator.HeatColor(dists[0], result.TemplateSize);
                for (int i = 1; i < pts.Count; i++)
                {
                    Color c = ScoreCalculator.HeatColor(dists[i], result.TemplateSize);
                    run.Add(pts[i]);
                    if (c != runColor)
                    {
                        Emit(run, runColor, width);
                        run = new List<Vector2> { pts[i] };
                        runColor = c;
                    }
                }
                Emit(run, runColor, width);
            }
        }

        void Emit(List<Vector2> pts, Color c, float width)
        {
            if (pts.Count == 1) pts.Add(pts[0] + new Vector2(0.001f, 0f));
            var lr = RenderUtil.CreateLine(_root, "Heat", c, width, 20);
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
        }

        public void Clear()
        {
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
        }
    }
}
