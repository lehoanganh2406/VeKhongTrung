using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VeCuChiTay.UI
{
    /// <summary>Chuyển cảnh mượt 2D ↔ 3D: phủ màn hình tối dần (0.25s) → đổi cảnh → sáng dần.</summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }
        [SerializeField] Image _img;
        Coroutine _running;

        public void Build(Transform canvas)
        {
            Instance = this;
            _img = UIFactory.CreateImage(canvas, "Fader", new Color(0.92f, 0.97f, 1f, 0f));   // chuyển cảnh: mờ dần qua màu trời nhạt
            UIFactory.Stretch(_img.rectTransform);
            _img.raycastTarget = false;
            var tg = _img.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
            _img.gameObject.SetActive(false);
        }

        public void Fade(Action midpoint, float duration = 0.25f)
        {
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(Run(midpoint, duration));
        }

        IEnumerator Run(Action midpoint, float d)
        {
            _img.gameObject.SetActive(true);
            _img.transform.SetAsLastSibling();
            transform.SetAsLastSibling();
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / d) { SetA(t); yield return null; }
            SetA(1f);
            midpoint?.Invoke();
            yield return null;
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / d) { SetA(t); yield return null; }
            SetA(0f);
            _img.gameObject.SetActive(false);
            _running = null;
        }

        void SetA(float a)
        {
            var c = _img.color;
            c.a = Mathf.SmoothStep(0f, 1f, a);
            _img.color = c;
        }
    }
}
