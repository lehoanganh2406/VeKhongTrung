using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>App cũ hơn min_version của máy chủ → bắt buộc cập nhật: Bi ngạc nhiên + MỘT nút "Cập nhật" (mở cửa hàng).</summary>
    public class UpdateRequiredUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root;
        [SerializeField] Text _detail;
        string _url;

        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "UpdateRequired");
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            UIFactory.Untheme(sky);
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.18f, 0.12f), new Vector2(0.82f, 0.88f));
            UIHitTest.Register(panel.rectTransform);
            var pt = panel.rectTransform;
            var bi = MascotView.Create(pt, "Mascot", 300f, null);
            UIFactory.Place(bi.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(200f, 300f));
            bi.SetMood(MascotMood.Surprised);
            var title = KidUI.Title(pt, "TitleText", "Có bản mới rồi!", 64);
            UIFactory.Fraction(title.rectTransform, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.54f));
            _detail = UIFactory.CreateText(pt, "DetailText", "", 34, UITheme.TextDim);
            UIFactory.Fraction(_detail.rectTransform, new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.42f));
            float h = Mathf.Max(120f, UIMetrics.MinTouch);
            var b = KidUI.PillButton(pt, "UpdateButton", "next", "Cập nhật", UITheme.Primary, new Vector2(440, h), () =>
            {
                if (!string.IsNullOrEmpty(_url)) Application.OpenURL(_url);
            }, 44);
            UIFactory.Place(b.Rect, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(440, h));
            _root.gameObject.SetActive(false);
        }

        public void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        public void Show(AppConfig cfg)
        {
            _url = cfg == null ? "" : Application.platform == RuntimePlatform.IPhonePlayer ? cfg.store_url_ios : cfg.store_url_android;
            _detail.text = $"Bé đang dùng phiên bản {Application.version}. Cần phiên bản {(cfg != null ? cfg.min_version : "?")} trở lên " +
                           "để chơi Thách đấu và đồng bộ tiến độ.\nBố mẹ cập nhật ứng dụng trong cửa hàng giúp bé nhé!";
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }
    }
}
