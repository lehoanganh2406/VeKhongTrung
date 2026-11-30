using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Khung CAMERA ở góc dưới phải khi điều khiển bằng camera (AI bàn tay trong app): bé thấy tay mình để điều khiển.
    /// - Hình webcam LẬT GƯƠNG (giơ tay phải → bên phải), đúng hướng như con trỏ (CameraCoords.ToViewport, không lề).
    /// - Chấm 21 khớp tay (tối đa 2 tay) màu theo cử chỉ; đầu ngón cái + trỏ to hơn (chụm = vẽ).
    /// - Câu nhắc: chưa có quyền / đang mở camera / "Đưa tay vào khung nhé!" / "Chụm ngón cái + trỏ để vẽ" / "Đang vẽ!" …
    /// - Chạm khung → thu nhỏ thành nút tròn camera (chạm lại để mở). Đang hiện → PlayArea coi là vùng che (giấy vẽ tránh ra).
    /// Hiện khi chế độ điều khiển là Camera (điện thoại: khác Chạm), nguồn camera là InferenceHandSource, không ở AR.
    /// </summary>
    public class CameraPreviewUI : MonoBehaviour
    {
        const int Joints = 21, MaxHands = 2;
        /// <summary>Chiều cao góc dưới phải đang bị khung chiếm (menu xếp nút phụ lên trên khung).</summary>
        public static float BottomRightReserve { get; private set; }

        [SerializeField] RectTransform _card, _holder, _dotsLayer;
        [SerializeField] RawImage _feed;
        [SerializeField] Text _status;
        [SerializeField] DwellButton _expand;
        readonly List<Image> _dots = new List<Image>();
        bool _minimized, _shown;

        public RectTransform Card => _card;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => BottomRightReserve = 0f;

        public void Build(Transform parent)
        {
            var card = UIFactory.CreateCard(parent, "CameraPreview", KidPalette.Blue);
            _card = card.rectTransform;
            UIFactory.Layout(_card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 16f), new Vector2(380f, 330f));
            card.raycastTarget = true;
            var toggle = UIFactory.GetOrAdd<DwellButton>(card.gameObject);
            toggle.TintBackground = false;   // đặt TRƯỚC Setup: thẻ giữ màu trắng (không tô màu nút)
            toggle.AutoContrast = false;
            toggle.HoverScale = 1.02f;
            toggle.Setup(card, null, () => SetMinimized(true));
            card.color = Color.white;

            _holder = UIFactory.CreateRect(_card, "FeedHolder");
            UIFactory.Anchors(_holder, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(22f, 78f), new Vector2(-22f, -22f));
            UIFactory.GetOrAdd<RectMask2D>(_holder.gameObject);
            // Nền chờ (khi chưa có hình camera): xám xanh nhạt + biểu tượng camera
            var waitBg = UIFactory.CreateImage(_holder, "WaitBackground", KidPalette.Hex("#DCE7F2"), RenderUtil.White);
            UIFactory.Stretch(waitBg.rectTransform);
            UIFactory.Untheme(waitBg);
            var camIcon = UIFactory.CreateImage(waitBg.transform, "CameraIcon", KidPalette.Hex("#9DB4C8"), IconFactory.Get("camera"));
            if (UIFactory.IsNew(camIcon)) camIcon.preserveAspect = true;
            UIFactory.Fraction(camIcon.rectTransform, new Vector2(0.35f, 0.3f), new Vector2(0.65f, 0.7f));
            UIFactory.Untheme(camIcon);
            _feed = UIFactory.GetOrAdd<RawImage>(UIFactory.CreateRect(_holder, "Feed").gameObject);
            UIFactory.Stretch(_feed.rectTransform);
            _feed.raycastTarget = false;
            _feed.color = Color.white;
            _dotsLayer = UIFactory.CreateRect(_holder, "Joints");
            UIFactory.Stretch(_dotsLayer);

            _status = UIFactory.CreateText(_card, "StatusText", "", 30, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Anchors(_status.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 18f), new Vector2(-18f, 76f));

            _expand = KidUI.RoundButton(parent, "CameraExpandButton", "camera", KidPalette.Blue, Mathf.Max(110f, UIMetrics.MinTouch), () => SetMinimized(false));
            UIFactory.Place(_expand.Rect, new Vector2(1f, 0f), new Vector2(-16f, 16f), Vector2.one * Mathf.Max(110f, UIMetrics.MinTouch));

            _card.gameObject.SetActive(false);
            _expand.gameObject.SetActive(false);
        }

        void SetMinimized(bool v)
        {
            _minimized = v;
            if (!v && _card != null) UITween.PopIn(_card, 0f, UITween.Fast);
        }

        static InferenceHandSource Source => HandInput.Instance != null ? HandInput.Instance.MobileCamera as InferenceHandSource : null;

        static bool Wanted
        {
            get
            {
                if (HandInput.ForcePointer || GameSettings.Current == null) return false;
                var mode = GameSettings.Current.inputMode;
                return Application.isMobilePlatform ? mode != InputMode.Pointer : mode == InputMode.Camera;
            }
        }

        void LateUpdate()
        {
            if (_card == null) return;
            var src = Source;
            bool show = src != null && Wanted;
            if (show && !_shown) transform.SetAsLastSibling();   // nằm trên các màn chơi (hộp thoại ở CursorCanvas vẫn trên cùng)
            _shown = show;
            if (_card.gameObject.activeSelf != (show && !_minimized)) _card.gameObject.SetActive(show && !_minimized);
            if (_expand.gameObject.activeSelf != (show && _minimized)) _expand.gameObject.SetActive(show && _minimized);
            BottomRightReserve = !show ? 0f : _minimized ? _expand.Rect.sizeDelta.y + 24f : _card.sizeDelta.y + 24f;
            if (!show || _minimized) return;

            UpdateFeed(src);
            UpdateJoints(src);
            _status.text = StatusOf(src);
        }

        /// <summary>Lật gương theo chiều ngang (như soi gương); ảnh camera lật dọc / xoay → chỉnh uv + xoay.</summary>
        void UpdateFeed(InferenceHandSource src)
        {
            var tex = src.Feed;
            _feed.texture = tex;
            _feed.enabled = tex != null && src.Running;
            if (tex == null) return;
            int rot = ((src.RotationAngle % 360) + 360) % 360;
            bool vflip = src.VerticallyMirrored;
            // Xoay theo góc cảm biến, lật gương ngang bằng uv (máy tính / điện thoại nằm ngang: góc 0 hoặc 180)
            _feed.rectTransform.localEulerAngles = new Vector3(0, 0, -rot);
            _feed.uvRect = new Rect(1f, vflip ? 1f : 0f, -1f, vflip ? -1f : 1f);
        }

        void UpdateJoints(InferenceHandSource src)
        {
            int hands = src.Running ? Mathf.Min(src.HandCount, MaxHands) : 0;
            while (_dots.Count < hands * Joints)
            {
                var d = UIFactory.CreateImage(_dotsLayer, "Joint" + _dots.Count, Color.white, RenderUtil.Circle);
                d.raycastTarget = false;
                var o = d.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.8f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
                var rt = d.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                _dots.Add(d);
            }
            var size = _dotsLayer.rect.size;
            for (int i = 0; i < _dots.Count; i++)
            {
                int k = i / Joints, j = i % Joints;
                bool on = k < hands;
                if (_dots[i].gameObject.activeSelf != on) _dots[i].gameObject.SetActive(on);
                if (!on) continue;
                var lm = src.HandLandmarks(k);
                if (lm == null || lm.Count < Joints) { _dots[i].gameObject.SetActive(false); continue; }
                var vp = CameraCoords.ToViewport(lm[j], src.RotationAngle, true, 0f);
                var g = src.HandGesture(k);
                bool tip = j == 4 || j == 8;
                _dots[i].color = tip ? CursorView.GestureColor(g == GestureType.None ? GestureType.Hover : g) : new Color(1f, 1f, 1f, 0.9f);
                _dots[i].rectTransform.sizeDelta = Vector2.one * (tip ? 18f : 9f);
                _dots[i].rectTransform.anchoredPosition = new Vector2(vp.x * size.x, vp.y * size.y);
            }
        }

        static string StatusOf(InferenceHandSource src)
        {
            if (src.Failed)
            {
                if (src.Status.Contains("quyền")) return "Bố mẹ cho phép dùng camera nhé!";
                return "Đang mở lại camera…";
            }
            if (!src.Running) return "Đang mở camera…";
            if (src.HandCount == 0) return "Đưa tay vào khung nhé!";
            switch (src.HandGesture(0))
            {
                case GestureType.Draw: return "Đang vẽ!";
                case GestureType.Palm: return "Giữ xòe tay để xóa";
                case GestureType.Fist: return "Nắm tay: nghỉ";
                default: return "Chụm ngón cái + trỏ để vẽ";
            }
        }
    }
}
