using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// "Xem mẫu": một bàn tay hoạt họa tự vẽ các nét theo đúng thứ tự và hướng.
    /// Mỗi nét vẽ với tốc độ ~DemoSpeed đơn vị/giây (tối thiểu 0.5 giây/nét), để lại vệt màu, nghỉ ngắn giữa các nét;
    /// vẽ xong các vệt mờ dần.
    /// </summary>
    public class DemoAnimator : MonoBehaviour
    {
        const float DemoSpeed = 4.5f;
        Transform _root;
        SpriteRenderer _hand;
        Coroutine _routine;
        readonly List<LineRenderer> _trails = new List<LineRenderer>();

        public bool Playing => _routine != null;

        void Awake()
        {
            _root = new GameObject("Demo").transform;
            _root.SetParent(transform, false);
            _hand = RenderUtil.CreateSprite(_root, "Hand", IconFactory.Get("hand"), new Color(1f, 0.85f, 0.7f), 1.1f, 60);
            _hand.gameObject.SetActive(false);
        }

        public void Play(List<List<Vector2>> strokes, Color color, float width, Action onDone)
        {
            Stop();
            _routine = StartCoroutine(Run(strokes, color, width, onDone));
        }

        public void Stop()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            foreach (var t in _trails) if (t != null) Destroy(t.gameObject);
            _trails.Clear();
            _hand.gameObject.SetActive(false);
        }

        /// <summary>Đầu ngón trỏ trong hình bàn tay ở khoảng (0.36, 0.92) của ô 0..1 → dịch sprite để đầu ngón trùng điểm vẽ.</summary>
        void PlaceHand(Vector2 p)
        {
            float size = _hand.transform.localScale.x;
            _hand.transform.position = (Vector3)(p - new Vector2(0.36f - 0.5f, 0.92f - 0.5f) * size) + new Vector3(0, 0, -0.1f);
        }

        IEnumerator Run(List<List<Vector2>> strokes, Color color, float width, Action onDone)
        {
            _hand.gameObject.SetActive(true);
            foreach (var s in strokes)
            {
                if (s.Count == 0) continue;
                var trail = RenderUtil.CreateLine(_root, "Trail", color, width, 55);
                _trails.Add(trail);
                float len = StrokeMath.PathLength(s);
                float dur = Mathf.Max(0.5f, len / DemoSpeed);
                var dense = StrokeMath.Resample(s, Mathf.Max(2, Mathf.CeilToInt(len / 0.05f)));
                PlaceHand(dense[0]);
                yield return new WaitForSeconds(0.25f);
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / dur;
                    int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(t) * (dense.Count - 1)) + 1, 1, dense.Count);
                    trail.positionCount = Mathf.Max(2, n);
                    for (int i = 0; i < n; i++) trail.SetPosition(i, dense[i]);
                    if (n == 1) trail.SetPosition(1, dense[0]);
                    PlaceHand(dense[n - 1]);
                    yield return null;
                }
                yield return new WaitForSeconds(0.2f);
            }
            _hand.gameObject.SetActive(false);
            // Mờ dần các vệt
            float f = 1f;
            while (f > 0f)
            {
                f -= Time.deltaTime / 0.6f;
                foreach (var tr in _trails)
                {
                    var c = color;
                    c.a = Mathf.Clamp01(f);
                    tr.startColor = tr.endColor = c;
                }
                yield return null;
            }
            foreach (var tr in _trails) Destroy(tr.gameObject);
            _trails.Clear();
            _routine = null;
            onDone?.Invoke();
        }
    }
}
