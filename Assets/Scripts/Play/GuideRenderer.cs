using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Vẽ hướng dẫn nét cho bé:
    /// - Nét ĐANG cần vẽ: sáng, nhấp nháy nhẹ, có chấm xanh ở điểm đầu + SỐ THỨ TỰ + mũi tên hướng vẽ.
    /// - Nét CHƯA tới: mờ. Nét ĐÃ xong: xanh lá.
    /// - Độ khó: Dễ (nét đậm), Vừa, Khó (nét mờ, ẩn số thứ tự).
    /// Số thứ tự là chữ UI (canvas overlay) bám theo vị trí world của điểm đầu nét.
    /// </summary>
    public class GuideRenderer : MonoBehaviour
    {
        static readonly Color DoneColor = new Color(0.3f, 0.9f, 0.4f, 1f);
        static readonly Color StartColor = new Color(0.25f, 0.95f, 0.45f, 1f);

        Transform _root;
        RectTransform _labelLayer;
        Camera _cam;
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
        readonly List<SpriteRenderer> _dots = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> _arrows = new List<SpriteRenderer>();
        readonly List<RectTransform> _labels = new List<RectTransform>();
        readonly List<Vector2> _starts = new List<Vector2>();
        int _current = -1;
        Difficulty _difficulty;
        bool _visible = true;

        public void Init(Camera cam, RectTransform labelLayer)
        {
            _cam = cam;
            _labelLayer = labelLayer;
            _root = new GameObject("Guide").transform;
            _root.SetParent(transform, false);
        }

        /// <summary>Dựng hướng dẫn cho danh sách nét (world).</summary>
        public void Show(List<List<Vector2>> strokes, Difficulty difficulty)
        {
            Clear();
            _difficulty = difficulty;
            int d = (int)difficulty;
            for (int i = 0; i < strokes.Count; i++)
            {
                var s = strokes[i];
                var lr = RenderUtil.CreateLine(_root, "Guide" + i, Color.white, GameConfig.GuideWidth[d], 1);
                lr.positionCount = s.Count;
                for (int k = 0; k < s.Count; k++) lr.SetPosition(k, s[k]);
                _lines.Add(lr);

                var dot = RenderUtil.CreateSprite(_root, "Start" + i, RenderUtil.Circle, StartColor, GameConfig.GuideWidth[d] * 2.2f, 3);
                dot.transform.position = s[0];
                _dots.Add(dot);
                _starts.Add(s[0]);

                var arrow = RenderUtil.CreateSprite(_root, "Arrow" + i, RenderUtil.Triangle, StartColor, GameConfig.GuideWidth[d] * 1.8f, 3);
                PlaceArrow(arrow.transform, s);
                _arrows.Add(arrow);

                var label = UIFactory.CreateImage(_labelLayer, "Num" + i, new Color(0.15f, 0.2f, 0.35f, 0.9f), RenderUtil.Circle);
                label.rectTransform.sizeDelta = new Vector2(54, 54);
                var t = UIFactory.CreateText(label.transform, "T", (i + 1).ToString(), 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Stretch(t.rectTransform);
                _labels.Add(label.rectTransform);
            }
            SetCurrent(0);
        }

        /// <summary>Đặt mũi tên cách điểm đầu ~25% (tối đa 0.9 đơn vị) theo đường đi, xoay theo tiếp tuyến.</summary>
        static void PlaceArrow(Transform arrow, List<Vector2> s)
        {
            if (s.Count < 2) { arrow.gameObject.SetActive(false); return; }
            float target = Mathf.Min(0.9f, StrokeMath.PathLength(s) * 0.25f), acc = 0f;
            int k = 1;
            for (; k < s.Count; k++)
            {
                acc += Vector2.Distance(s[k - 1], s[k]);
                if (acc >= target) break;
            }
            k = Mathf.Clamp(k, 1, s.Count - 1);
            Vector2 dir = (s[k] - s[k - 1]).normalized;
            arrow.position = s[k];
            arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        /// <summary>Nét thứ i là nét đang cần vẽ; các nét trước đã xong.</summary>
        public void SetCurrent(int i)
        {
            _current = i;
            Refresh(0f);
        }

        public void SetVisible(bool v)
        {
            _visible = v;
            _root.gameObject.SetActive(v);
            foreach (var l in _labels) l.gameObject.SetActive(v);
            if (v) Refresh(0f);
        }

        void Refresh(float pulse)
        {
            int d = (int)_difficulty;
            float alpha = GameConfig.GuideAlpha[d];
            for (int i = 0; i < _lines.Count; i++)
            {
                bool done = i < _current, cur = i == _current;
                Color c = done ? DoneColor : Color.white;
                c.a = done ? 0.95f : cur ? Mathf.Clamp01(alpha + 0.12f * pulse) : alpha * 0.35f;
                _lines[i].startColor = _lines[i].endColor = c;
                _lines[i].sortingOrder = cur ? 2 : 1;
                _dots[i].gameObject.SetActive(cur);
                _arrows[i].gameObject.SetActive(cur);
                bool showNum = GameConfig.ShowStrokeNumbers[d] && !done && _visible;
                _labels[i].gameObject.SetActive(showNum);
                if (showNum) _labels[i].GetComponent<Image>().color = cur ? new Color(0.95f, 0.45f, 0.2f, 0.95f) : new Color(0.15f, 0.2f, 0.35f, 0.75f);
            }
        }

        void LateUpdate()
        {
            if (_lines.Count == 0 || !_visible) return;
            Refresh(Mathf.Sin(Time.time * 5f));
            // Số thứ tự đặt lệch lên trên-trái điểm đầu nét
            for (int i = 0; i < _labels.Count; i++)
            {
                if (!_labels[i].gameObject.activeSelf) continue;
                Vector3 sp = _cam.WorldToScreenPoint(_starts[i]);
                UIFactory.SetScreenPosition(_labels[i], (Vector2)sp + new Vector2(-34f, 34f) * UIMetrics.CanvasScale);
            }
        }

        public void Clear()
        {
            foreach (var l in _lines) if (l != null) Destroy(l.gameObject);
            foreach (var d in _dots) if (d != null) Destroy(d.gameObject);
            foreach (var a in _arrows) if (a != null) Destroy(a.gameObject);
            foreach (var l in _labels) if (l != null) Destroy(l.gameObject);
            _lines.Clear();
            _dots.Clear();
            _arrows.Clear();
            _labels.Clear();
            _starts.Clear();
            _current = -1;
            _visible = true;
            _root.gameObject.SetActive(true);
        }
    }
}
