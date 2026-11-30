using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn khởi động: Bi Bút Chì (nghiêng như đang viết) chạy từ trái sang phải VẼ RA logo tên game — chữ hiện dần ngay sau
    /// ngòi bút (RectMask2D mở rộng theo bút) kèm nét gạch chân màu cam — rồi nhảy lên vui mừng. Dưới: vòng tải, trạng thái
    /// (đang kết nối / ngoại tuyến), phiên bản. Giảm chuyển động → hiện ngay logo đầy đủ.
    /// </summary>
    public class SplashUI : MonoBehaviour
    {
        const float DrawTime = 1.6f;
        [SerializeField] RectTransform _root, _ring, _mask, _underline;
        [SerializeField] Text _status, _version;
        [SerializeField] MascotView _pen;
        float _start = -100f;
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "Splash");
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            UIFactory.Untheme(sky);
            // Vùng chữ: mặt nạ mở rộng dần theo bút
            var area = UIFactory.CreateRect(_root, "LogoArea");
            UIFactory.Fraction(area, new Vector2(0.08f, 0.42f), new Vector2(0.92f, 0.72f));
            _mask = UIFactory.CreateRect(area, "LogoMask");
            UIFactory.GetOrAdd<RectMask2D>(_mask.gameObject);
            UIFactory.Layout(_mask, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 0f));
            var name = KidUI.RainbowTitle(_mask, "AppNameText", "Lớp Vẽ Của Bé", 170);
            UIFactory.Layout(name.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1600f, 0f));
            var under = UIFactory.CreateImage(_mask, "Underline", KidPalette.Orange, KidArt.Get("Pill"));
            _underline = under.rectTransform;
            if (UIFactory.IsNew(under)) under.type = Image.Type.Sliced;
            UIFactory.Layout(_underline, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(120f, 6f), new Vector2(1360f, 26f));
            var tagline = KidUI.Title(_root, "TaglineText", "Bé vẽ cùng AI", 56);
            UIFactory.Fraction(tagline.rectTransform, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.4f));
            _pen = MascotView.Create(area, "Pen", 300f, null);
            UIFactory.Layout(_pen.Rect, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.06f), new Vector2(0f, 0f), new Vector2(200f, 300f));
            var ring = UIFactory.CreateImage(_root, "LoadingRing", KidPalette.Blue, RenderUtil.Ring);
            _ring = ring.rectTransform;
            UIFactory.Place(_ring, new Vector2(0.5f, 0.2f), Vector2.zero, new Vector2(110, 110));
            ring.type = Image.Type.Filled;
            ring.fillAmount = 0.75f;
            _status = UIFactory.CreateText(_root, "StatusText", "Đang khởi động…", 34, UITheme.TextDim);
            UIFactory.Fraction(_status.rectTransform, new Vector2(0.1f, 0.06f), new Vector2(0.9f, 0.14f));
            _version = UIFactory.CreateText(_root, "VersionText", "", 26, UITheme.TextDim, TextAnchor.LowerRight);
            UIFactory.Layout(_version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24, 16), new Vector2(500, 50));
            _version.text = BuildInfo.Label;
            _root.gameObject.SetActive(false);
        }

        public void Show(string status = null)
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetStatus(status ?? "Đang khởi động…");
            if (!was) { _start = Time.realtimeSinceStartup; if (_pen != null) _pen.SetMood(MascotMood.Happy); }
        }

        public void SetStatus(string s) { if (_status != null) _status.text = s; }
        public void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        void Update()
        {
            if (!Visible) return;
            if (_ring != null) _ring.Rotate(0f, 0f, -240f * Time.unscaledDeltaTime);
            if (_mask == null || _pen == null) return;
            var area = (RectTransform)_mask.parent;
            float w = area.rect.width;
            float t = Time.realtimeSinceStartup - _start;
            float k = UITween.ReduceMotion ? 1f : Mathf.Clamp01(t / DrawTime);
            float e = Ease.InOutSine(k);
            _mask.sizeDelta = new Vector2(w * e, 0f);
            // Bút nghiêng 35° chạy theo mép chữ, nhấp nhô như đang viết; viết xong → đứng thẳng, nhảy mừng
            bool writing = k < 1f;
            float bob = writing ? Mathf.Sin(t * 26f) * 14f : 0f;
            _pen.Rect.anchoredPosition = new Vector2(Mathf.Min(w * e + 30f, w + 40f), area.rect.height * 0.18f + bob);
            _pen.Rect.localEulerAngles = new Vector3(0, 0, writing ? 35f : 0f);
            if (!writing && _pen.Mood != MascotMood.Cheer) _pen.SetMood(MascotMood.Cheer);
        }
    }
}
