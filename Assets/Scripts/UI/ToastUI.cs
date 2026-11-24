using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Dòng chữ thông báo hiện trong một khoảng thời gian rồi mờ dần.
    /// Có thể đặt ở vị trí cố định (anchor) hoặc tại một điểm trên màn hình (ví dụ cạnh hình vừa nắn).
    /// Kiểu trẻ em: thông báo chuẩn = viên kẹo trắng bo tròn, chữ mực #2B2D42, màu truyền vào tô nhạt nền (xanh = tốt,
    /// cam/đỏ dịu = nhắc nhở) — chữ luôn đủ tương phản; nhãn nổi (không nền) = chữ trắng viền mực. Hiện ra kiểu "bật".
    /// </summary>
    public class ToastUI : MonoBehaviour
    {
        [SerializeField] Text _text;
        [SerializeField] Image _bg;
        float _remaining, _duration;
        // Bố cục mặc định (lấy từ object — chỉnh trong Editor được) để khôi phục sau ShowAtScreen
        Vector2 _defMin, _defMax, _defPivot, _defPos, _defSize;

        /// <summary>
        /// Tạo (hoặc dùng lại object cùng tên có sẵn trong scene). Vị trí mặc định = vị trí của object
        /// (chỉnh trong Editor được).
        /// </summary>
        public static ToastUI Create(Transform parent, string name, Vector2 anchor, Vector2 pos, int fontSize, bool background)
        {
            var rt = UIFactory.CreateRect(parent, name);
            if (background)
                // Thông báo chuẩn: bám theo anchor, rộng 60% màn hình (không cố định pixel, tránh thanh công cụ dọc)
                UIFactory.Layout(rt, new Vector2(0.2f, anchor.y), new Vector2(0.8f, anchor.y), anchor, pos, new Vector2(0f, fontSize * 3.6f));
            else
                UIFactory.Place(rt, anchor, pos, new Vector2(1500, fontSize * 3.6f));
            var toast = UIFactory.GetOrAdd<ToastUI>(rt.gameObject);
            toast._defMin = rt.anchorMin;
            toast._defMax = rt.anchorMax;
            toast._defPivot = rt.pivot;
            toast._defPos = rt.anchoredPosition;
            toast._defSize = rt.sizeDelta;
            if (background && UIFactory.IsNew(rt))
            {
                toast._bg = rt.gameObject.AddComponent<Image>();
                toast._bg.sprite = KidArt.Get("PillOutlined");
                toast._bg.type = Image.Type.Sliced;
                toast._bg.raycastTarget = false;
            }
            if (toast._bg == null) toast._bg = rt.GetComponent<Image>();
            toast._text = UIFactory.CreateText(rt, "Text", "", fontSize, background ? KidPalette.Ink : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(toast._text.rectTransform, new Vector2(40, 8), new Vector2(-40, -8));
            if (!background) UIFactory.AddShadow(toast._text);
            // Màu chữ do code đặt mỗi lần hiện → không theo theme
            var tg = toast._text.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
            toast.SetAlpha(0f);
            return toast;
        }

        /// <summary>Hiện chữ ở vị trí mặc định.</summary>
        public void Show(string message, float duration, Color? color = null)
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = _defMin;
            rt.anchorMax = _defMax;
            rt.pivot = _defPivot;
            rt.anchoredPosition = _defPos;
            rt.sizeDelta = _defSize;
            ShowInternal(message, duration, color);
        }

        /// <summary>Hiện chữ tại điểm màn hình (pixel).</summary>
        public void ShowAtScreen(string message, Vector2 screenPos, float duration, Color? color = null)
        {
            var rt = (RectTransform)transform;
            var size = rt.rect.size;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            UIFactory.SetScreenPosition(rt, screenPos);
            ShowInternal(message, duration, color);
        }

        Color _tint = Color.white;

        void ShowInternal(string message, float duration, Color? color)
        {
            _text.text = message;
            if (_bg != null)
            {
                // Có nền: chữ mực, màu nhấn tô nhạt nền viên kẹo
                _text.color = KidPalette.Ink;
                _tint = color.HasValue ? Color.Lerp(Color.white, color.Value, 0.45f) : Color.white;
            }
            else _text.color = color ?? Color.white;
            bool wasHidden = _remaining <= 0f;
            _duration = Mathf.Max(0.1f, duration);
            _remaining = _duration;
            SetAlpha(1f);
            if (wasHidden) UITween.PopIn(transform, 0f, UITween.Fast);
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
            if (_bg != null) _bg.color = new Color(_tint.r, _tint.g, _tint.b, 0.97f * a);
        }
    }
}
