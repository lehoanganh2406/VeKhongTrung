using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Hình mẫu nằm BÊN DƯỚI để bé tự vẽ theo: mọi nét cùng một màu mờ (không chấm đầu, không số thứ tự, không mũi tên —
    /// bé vẽ theo thứ tự / hướng nào cũng được). Độ khó: Dễ (đậm, dày), Vừa, Khó (mờ, mảnh).
    /// Bấm ✓ khi chưa tô xong → <see cref="HighlightMissing"/> tô cam nhấp nháy các đoạn còn thiếu vài giây.
    /// </summary>
    public class GuideRenderer : MonoBehaviour
    {
        static readonly Color MissingColor = new Color(1f, 0.55f, 0.15f, 1f);
        const float MissingSeconds = 3f;

        Transform _root;
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
        /// <summary>Đang hiện hình mẫu (tờ giấy vẽ hiện theo).</summary>
        public bool HasGuide => _lines.Count > 0;
        /// <summary>Màu hình mẫu trên giấy trắng: xanh xám nhạt (độ đậm theo độ khó, GameConfig.GuideAlpha).</summary>
        public static readonly Color GuideColor = new Color(0.36f, 0.55f, 0.75f);
        readonly List<LineRenderer> _missing = new List<LineRenderer>();
        float _missingUntil;
        Difficulty _difficulty;

        public void Init(Camera cam)
        {
            _root = new GameObject("Guide").transform;
            _root.SetParent(transform, false);
        }

        /// <summary>Dựng hình mẫu từ danh sách nét (world).</summary>
        public void Show(List<List<Vector2>> strokes, Difficulty difficulty)
        {
            Clear();
            _difficulty = difficulty;
            int d = (int)difficulty;
            var c = GuideColor;
            c.a = GameConfig.GuideAlpha[d];
            for (int i = 0; i < strokes.Count; i++)
            {
                var lr = CreateLine("Guide" + i, strokes[i], c, GameConfig.GuideWidth[d], 1);
                _lines.Add(lr);
            }
        }

        /// <summary>Tô cam nhấp nháy các đoạn hình mẫu chưa được vẽ (tự tắt sau vài giây hoặc khi bé vẽ tiếp).</summary>
        public void HighlightMissing(List<List<Vector2>> parts)
        {
            ClearMissing();
            float w = GameConfig.GuideWidth[(int)_difficulty] * 1.3f;
            for (int i = 0; i < parts.Count; i++)
                _missing.Add(CreateLine("Missing" + i, parts[i], MissingColor, w, 2));
            _missingUntil = Time.time + MissingSeconds;
        }

        public void ClearMissing()
        {
            foreach (var l in _missing) if (l != null) Destroy(l.gameObject);
            _missing.Clear();
        }

        public void SetVisible(bool v)
        {
            _root.gameObject.SetActive(v);
            if (!v) ClearMissing();
        }

        void LateUpdate()
        {
            if (_missing.Count == 0) return;
            if (Time.time > _missingUntil) { ClearMissing(); return; }
            var c = MissingColor;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 5f));
            foreach (var l in _missing) l.startColor = l.endColor = c;
        }

        LineRenderer CreateLine(string name, List<Vector2> pts, Color color, float width, int order)
        {
            var lr = RenderUtil.CreateLine(_root, name, color, width, order);
            lr.positionCount = pts.Count;
            for (int k = 0; k < pts.Count; k++) lr.SetPosition(k, pts[k]);
            return lr;
        }

        public void Clear()
        {
            ClearMissing();
            foreach (var l in _lines) if (l != null) Destroy(l.gameObject);
            _lines.Clear();
            _root.gameObject.SetActive(true);
        }
    }
}
