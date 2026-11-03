using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Challenge
{
    /// <summary>
    /// Vẽ hình mẫu: viền nét đứt mờ, chấm xanh tại điểm bắt đầu mỗi nét và mũi tên chỉ hướng vẽ.
    /// Nét đứt: đi dọc đường mẫu, xen kẽ đoạn "có nét" dài DashLength và đoạn trống DashGap;
    /// mỗi đoạn có nét là một LineRenderer nhỏ (đi theo đường cong).
    /// </summary>
    public class TemplateRenderer : MonoBehaviour
    {
        static readonly Color DashColor = new Color(1f, 1f, 1f, 0.38f);
        static readonly Color StartColor = new Color(0.25f, 0.95f, 0.4f, 0.95f);
        const float DashWidth = 0.09f;

        Transform _root;

        void Awake()
        {
            _root = new GameObject("Template").transform;
            _root.SetParent(transform, false);
        }

        public void Show(TemplateShape t)
        {
            Clear();
            for (int i = 0; i < t.Strokes.Count; i++)
            {
                var s = t.Strokes[i];
                DrawDashed(s);
                DrawStartMarker(s, i);
            }
        }

        public void SetVisible(bool v) => _root.gameObject.SetActive(v);

        public void Clear()
        {
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
            _root.gameObject.SetActive(true);
        }

        void DrawDashed(List<Vector2> stroke)
        {
            var dense = ScoreCalculator.ResampleBySpacing(stroke, 0.02f);
            float acc = 0f;
            bool on = true;
            var current = new List<Vector2> { dense[0] };
            for (int i = 1; i < dense.Count; i++)
            {
                acc += Vector2.Distance(dense[i - 1], dense[i]);
                if (on) current.Add(dense[i]);
                float limit = on ? GameConfig.DashLength : GameConfig.DashGap;
                if (acc >= limit)
                {
                    if (on) Emit(current);
                    on = !on;
                    acc = 0f;
                    current = new List<Vector2> { dense[i] };
                }
            }
            if (on && current.Count > 1) Emit(current);
        }

        void Emit(List<Vector2> pts)
        {
            if (pts.Count < 2) return;
            var lr = RenderUtil.CreateLine(_root, "Dash", DashColor, DashWidth, 0);
            lr.numCapVertices = 2;
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
        }

        /// <summary>Chấm tròn xanh tại điểm đầu + mũi tên đặt cách điểm đầu một đoạn, xoay theo tiếp tuyến.</summary>
        void DrawStartMarker(List<Vector2> stroke, int index)
        {
            var dot = RenderUtil.CreateSprite(_root, "Start" + index, RenderUtil.Circle, StartColor, index == 0 ? 0.42f : 0.32f, 2);
            dot.transform.position = stroke[0];

            // Tìm điểm cách điểm đầu ~0.7 đơn vị theo đường đi để đặt mũi tên
            float target = Mathf.Min(0.7f, StrokeMath.PathLength(stroke) * 0.3f), acc = 0f;
            int k = 1;
            for (; k < stroke.Count; k++)
            {
                acc += Vector2.Distance(stroke[k - 1], stroke[k]);
                if (acc >= target) break;
            }
            k = Mathf.Clamp(k, 1, stroke.Count - 1);
            Vector2 dir = (stroke[k] - stroke[k - 1]).normalized;
            var arrow = RenderUtil.CreateSprite(_root, "Arrow" + index, RenderUtil.Triangle, StartColor, 0.36f, 2);
            arrow.transform.position = stroke[k];
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
    }
}
