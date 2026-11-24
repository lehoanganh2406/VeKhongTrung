using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Bầu trời phía sau MỌI màn hình 2D (gắn vào camera chính, world space, sau nét vẽ): gradient dọc #BDE7FF → #EAF7FF
    /// phủ kín khung nhìn + vài đám mây trắng trôi chậm sang phải (quay vòng). Giao diện (canvas) nằm trên nên menu,
    /// chọn màn... đều "bay" trên bầu trời. Giảm chuyển động → mây đứng yên.
    /// Sắp lớp: trời −1000, mây −990 (nét vẽ 10, hình mẫu 1–2, giấy vẽ −50).
    /// </summary>
    public class SkyBackdrop : MonoBehaviour
    {
        Camera _cam;
        SpriteRenderer _sky;
        readonly List<(Transform t, float speed, float y)> _clouds = new List<(Transform, float, float)>();
        float _lastW, _lastH;

        public static SkyBackdrop Attach(Camera cam)
        {
            if (cam == null) return null;
            var existing = cam.GetComponentInChildren<SkyBackdrop>();
            if (existing != null) return existing;
            var go = new GameObject("SkyBackdrop");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 50f);
            var sb = go.AddComponent<SkyBackdrop>();
            sb._cam = cam;
            sb.Build();
            return sb;
        }

        void Build()
        {
            _sky = Sprite("Sky", KidArt.Get("Sky"), -1000);
            // Mây: kích thước, độ cao (tỉ lệ khung nhìn) và tốc độ khác nhau → có chiều sâu
            float[] ys = { 0.82f, 0.62f, 0.9f, 0.4f, 0.72f };
            float[] sizes = { 3.2f, 2.2f, 1.6f, 2.6f, 1.3f };
            for (int i = 0; i < ys.Length; i++)
            {
                var sr = Sprite("Cloud" + i, KidArt.Get("Cloud"), -990 + i);
                sr.color = new Color(1f, 1f, 1f, 0.75f + 0.05f * i);
                sr.transform.localScale = Vector3.one * sizes[i];
                _clouds.Add((sr.transform, 0.08f + 0.05f * (i % 3), ys[i]));
                sr.transform.localPosition = new Vector3(Mathf.Lerp(-8f, 8f, (i * 0.37f) % 1f), 0f, -1f - i * 0.01f);
            }
        }

        SpriteRenderer Sprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = RenderUtil.LineMaterial;
            sr.sortingOrder = order;
            return sr;
        }

        void LateUpdate()
        {
            if (_cam == null || !_cam.orthographic) return;
            float h = _cam.orthographicSize * 2f, w = h * _cam.aspect;
            if (!Mathf.Approximately(w, _lastW) || !Mathf.Approximately(h, _lastH))
            {
                _lastW = w; _lastH = h;
                var b = _sky.sprite.bounds.size;
                _sky.transform.localScale = new Vector3(w / b.x * 1.02f, h / b.y * 1.02f, 1f);
            }
            bool move = !UITween.ReduceMotion;
            for (int i = 0; i < _clouds.Count; i++)
            {
                var (t, speed, y) = _clouds[i];
                var p = t.localPosition;
                if (move) p.x += speed * Time.unscaledDeltaTime;
                float half = w * 0.5f + 2.5f * t.localScale.x * 0.6f;
                if (p.x > half) p.x = -half;
                p.y = (y - 0.5f) * h;
                t.localPosition = p;
            }
        }
    }
}
