using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hiển thị con trỏ: chấm tròn đổi màu theo cử chỉ + vòng tiến trình.
    /// Nhiều hệ thống (DwellButton, HoldDetector, xóa bằng xòe tay) cùng báo tiến trình qua
    /// ReportProgress() trong Update; LateUpdate hiển thị giá trị lớn nhất rồi đặt lại.
    /// Vẽ hai tay: con trỏ thứ hai (bản sao của con trỏ chính, tạo khi cần, có vòng nền để phân biệt) theo tay còn lại.
    /// </summary>
    public class CursorView : MonoBehaviour
    {
        static float _progress;
        static Color _progressColor = Color.white;

        [SerializeField] Image _dot, _ring, _ringBg;
        [SerializeField] RectTransform _root;
        RectTransform _root2;
        Image _dot2;

        public static void ReportProgress(float value, Color color)
        {
            value = Mathf.Clamp01(value);
            if (value > _progress)
            {
                _progress = value;
                _progressColor = color;
            }
        }

        public static Color GestureColor(GestureType g)
        {
            switch (g)
            {
                case GestureType.Draw: return new Color(0.3f, 1f, 0.45f);
                case GestureType.Hover: return new Color(0.35f, 0.85f, 1f);
                case GestureType.Palm: return new Color(1f, 0.85f, 0.2f);
                case GestureType.Fist: return new Color(1f, 0.45f, 0.4f);
                default: return new Color(1f, 1f, 1f, 0.35f);
            }
        }

        public void Build(Canvas canvas) => Build(canvas.transform);

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "Cursor");
            if (UIFactory.IsNew(_root)) _root.sizeDelta = new Vector2(80, 80);
            _ringBg = UIFactory.CreateImage(_root, "RingBg", new Color(1, 1, 1, 0.15f), RenderUtil.Ring);
            if (UIFactory.IsNew(_ringBg)) _ringBg.rectTransform.sizeDelta = new Vector2(72, 72);
            _ring = UIFactory.CreateImage(_root, "Ring", Color.white, RenderUtil.Ring);
            if (UIFactory.IsNew(_ring)) _ring.rectTransform.sizeDelta = new Vector2(72, 72);
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _ring.fillClockwise = true;
            _dot = UIFactory.CreateImage(_root, "Dot", Color.white, RenderUtil.Circle);
            if (UIFactory.IsNew(_dot)) _dot.rectTransform.sizeDelta = new Vector2(26, 26);
            // Màu con trỏ đổi theo cử chỉ (logic) → không theo theme
            foreach (var g in new Graphic[] { _ringBg, _ring, _dot })
            {
                var tg = g.GetComponent<ThemedGraphic>();
                if (tg != null) tg.color = ThemeColor.None;
            }
        }

        void LateUpdate()
        {
            var input = HandInput.Instance;
            if (input == null || _root == null) return;

            UIFactory.SetScreenPosition(_root, input.ScreenPosition);
            Color c = GestureColor(input.Gesture);
            if (!input.PointerVisible) c.a = input.Source == InputSource.Mouse && InputCompat.IsMobile ? 0f : 0.25f;
            _dot.color = c;
            float s = input.Gesture == GestureType.Draw ? 0.75f : 1f;   // chấm nhỏ lại khi đang vẽ
            _dot.rectTransform.localScale = Vector3.one * s;

            bool show = _progress > 0.001f;
            _ring.enabled = _ringBg.enabled = show;
            if (show)
            {
                _ring.fillAmount = _progress;
                _ring.color = _progressColor;
            }
            _progress = 0f;
            UpdateSecondCursor(input);
        }

        void UpdateSecondCursor(HandInput input)
        {
            var other = input.Hands[1 - input.PrimarySlot];
            bool show = input.TwoHandsActive && other.Visible;
            if (!show)
            {
                if (_root2 != null && _root2.gameObject.activeSelf) _root2.gameObject.SetActive(false);
                return;
            }
            if (_root2 == null)
            {
                _root2 = Instantiate(_root.gameObject, _root.parent).GetComponent<RectTransform>();
                _root2.name = "Cursor2";
                foreach (var img in _root2.GetComponentsInChildren<Image>(true))
                {
                    img.raycastTarget = false;
                    if (img.name == "Dot") _dot2 = img;
                    else if (img.name == "Ring") img.enabled = false;
                    else if (img.name == "RingBg") { img.enabled = true; img.color = new Color(1f, 1f, 1f, 0.35f); }
                }
            }
            if (!_root2.gameObject.activeSelf) _root2.gameObject.SetActive(true);
            UIFactory.SetScreenPosition(_root2, other.ScreenPosition);
            if (_dot2 == null) return;
            _dot2.color = GestureColor(other.Gesture);
            _dot2.rectTransform.localScale = Vector3.one * (other.Gesture == GestureType.Draw ? 0.75f : 1f);
        }
    }
}
