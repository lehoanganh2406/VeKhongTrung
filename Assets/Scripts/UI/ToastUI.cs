using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Dòng chữ thông báo hiện trong một khoảng thời gian rồi mờ dần.
    /// Có thể đặt ở vị trí cố định (anchor) hoặc tại một điểm trên màn hình (ví dụ cạnh hình vừa nắn).
    /// </summary>
    public class ToastUI : MonoBehaviour
    {
        Text _text;
        Image _bg;
        float _remaining, _duration;
        Vector2 _defaultAnchor, _defaultPos;

        public static ToastUI Create(Transform parent, string name, Vector2 anchor, Vector2 pos, int fontSize, bool background)
        {
            var rt = UIFactory.CreateRect(parent, name);
            UIFactory.Place(rt, anchor, pos, new Vector2(1500, fontSize * 3.6f));
            var toast = rt.gameObject.AddComponent<ToastUI>();
            toast._defaultAnchor = anchor;
            toast._defaultPos = pos;
            if (background)
            {
                toast._bg = rt.gameObject.AddComponent<Image>();
                toast._bg.sprite = RenderUtil.White;
                toast._bg.raycastTarget = false;
            }
            toast._text = UIFactory.CreateText(rt, "Text", "", fontSize, Color.white);
            UIFactory.Stretch(toast._text.rectTransform);
            UIFactory.AddShadow(toast._text);
            toast.SetAlpha(0f);
            return toast;
        }

        /// <summary>Hiện chữ ở vị trí mặc định.</summary>
        public void Show(string message, float duration, Color? color = null)
        {
            var rt = (RectTransform)transform;
            UIFactory.Place(rt, _defaultAnchor, _defaultPos, rt.sizeDelta);
            ShowInternal(message, duration, color);
        }

        /// <summary>Hiện chữ tại điểm màn hình (pixel).</summary>
        public void ShowAtScreen(string message, Vector2 screenPos, float duration, Color? color = null)
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.position = screenPos;
            ShowInternal(message, duration, color);
        }

        void ShowInternal(string message, float duration, Color? color)
        {
            _text.text = message;
            _text.color = color ?? Color.white;
            _duration = Mathf.Max(0.1f, duration);
            _remaining = _duration;
            SetAlpha(1f);
        }

        public void Hide()
        {
            _remaining = 0f;
            SetAlpha(0f);
        }

        void Update()
        {
            if (_remaining <= 0f) return;
            _remaining -= Time.unscaledDeltaTime;
            // Mờ dần trong 30% thời gian cuối
            float a = Mathf.Clamp01(_remaining / (_duration * 0.3f));
            SetAlpha(a);
        }

        void SetAlpha(float a)
        {
            if (_text != null)
            {
                var c = _text.color; c.a = a; _text.color = c;
            }
            if (_bg != null) _bg.color = new Color(0f, 0f, 0f, 0.55f * a);
        }
    }
}
