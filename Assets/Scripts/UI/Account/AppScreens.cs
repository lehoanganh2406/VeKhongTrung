using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hướng dẫn lần đầu (3 trang cử chỉ), có "Bỏ qua". Đã xem → GameSettings.onboardingDone (không hiện lại).
    /// </summary>
    public class OnboardingUI : MonoBehaviour
    {
        public static readonly (string icon, string title, string text)[] Pages =
        {
            ("hand", "Giơ NGÓN TRỎ để vẽ", "Đưa ngón trỏ trước camera và di chuyển — nét vẽ đi theo ngón tay.\nTrên điện thoại: chạm và kéo ngón tay trên màn hình."),
            ("eye", "Hai ngón để DI CHUYỂN, xòe tay để XÓA", "Giơ ngón trỏ + ngón giữa: con trỏ di chuyển mà không vẽ.\nXòe cả bàn tay giữ 1 giây: xóa hết bảng vẽ."),
            ("magic", "Giữ YÊN để AI nắn hình", "Vẽ xong giữ ngón tay đứng yên một chút: AI nắn thành hình tròn, chữ cái…\nGiữ con trỏ trên nút 1 giây để bấm nút."),
        };

        [SerializeField] RectTransform _root;
        [SerializeField] Image _icon;
        [SerializeField] Text _title, _text, _pageText;
        [SerializeField] DwellButton _next, _skip;
        int _page;
        Action _done;

        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public static bool ShouldShow => !GameSettings.Current.onboardingDone;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "Onboarding");
            UIFactory.Stretch(_root);
            UIFactory.AddBackdrop(_root, new Color(0.06f, 0.08f, 0.16f, 1f));
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.12f, 0.06f), new Vector2(0.88f, 0.94f));
            UIHitTest.Register(panel.rectTransform);
            var pt = panel.rectTransform;
            _icon = UIFactory.CreateImage(pt, "PageIcon", UITheme.Accent, IconFactory.Get("hand"));
            if (UIFactory.IsNew(_icon)) _icon.preserveAspect = true;
            UIFactory.Fraction(_icon.rectTransform, new Vector2(0.38f, 0.56f), new Vector2(0.62f, 0.92f));
            _title = UIFactory.CreateText(pt, "TitleText", "", 60, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Fraction(_title.rectTransform, new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.55f));
            _text = UIFactory.CreateText(pt, "BodyText", "", 36, UITheme.TextColor);
            UIFactory.Fraction(_text.rectTransform, new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.44f));
            _pageText = UIFactory.CreateText(pt, "PageText", "", 30, UITheme.TextDim);
            UIFactory.Fraction(_pageText.rectTransform, new Vector2(0.3f, 0.17f), new Vector2(0.7f, 0.23f));
            float h = Mathf.Max(110f, UIMetrics.MinTouch);
            var row = UIFactory.CreateRect(pt, "Buttons");
            UIFactory.BottomStretch(row, 30f, h, 40f);
            UIFactory.Row(row, 40f);
            _skip = UIFactory.CreateButton(row, "SkipButton", "Bỏ qua", new Vector2(320, h), Finish, 36);
            UIFactory.Element(_skip, 320, h);
            _next = UIFactory.CreateButton(row, "NextButton", "Tiếp", new Vector2(380, h), Next, 40);
            if (UIFactory.IsNew(_next)) _next.NormalColor = UITheme.Bright[3];
            UIFactory.Element(_next, 380, h);
            _root.gameObject.SetActive(false);
        }

        public void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        public void Show(Action done)
        {
            _done = done;
            _page = 0;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Render();
        }

        void Render()
        {
            var p = Pages[_page];
            _icon.sprite = IconFactory.Get(p.icon);
            _title.text = p.title;
            _text.text = p.text;
            _pageText.text = $"{_page + 1} / {Pages.Length}";
            _next.SetLabel(_page == Pages.Length - 1 ? "Bắt đầu vẽ!" : "Tiếp");
            _skip.gameObject.SetActive(_page < Pages.Length - 1);
        }

        void Next()
        {
            if (_page < Pages.Length - 1) { _page++; Render(); }
            else Finish();
        }

        void Finish()
        {
            GameSettings.Current.onboardingDone = true;
            GameSettings.Current.Save();
            _root.gameObject.SetActive(false);
            var d = _done;
            _done = null;
            d?.Invoke();
        }
    }

    /// <summary>App cũ hơn min_version của máy chủ → bắt buộc cập nhật (nút mở cửa hàng).</summary>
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
            UIFactory.AddBackdrop(_root, new Color(0.06f, 0.08f, 0.16f, 1f));
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.2f, 0.15f), new Vector2(0.8f, 0.85f));
            UIHitTest.Register(panel.rectTransform);
            var pt = panel.rectTransform;
            var icon = UIFactory.CreateImage(pt, "Icon", UITheme.Accent, IconFactory.Get("next"));
            if (UIFactory.IsNew(icon)) icon.preserveAspect = true;
            UIFactory.Fraction(icon.rectTransform, new Vector2(0.4f, 0.62f), new Vector2(0.6f, 0.9f));
            var title = UIFactory.CreateText(pt, "TitleText", "CẦN CẬP NHẬT", 64, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Fraction(title.rectTransform, new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.6f));
            _detail = UIFactory.CreateText(pt, "DetailText", "", 34, UITheme.TextColor);
            UIFactory.Fraction(_detail.rectTransform, new Vector2(0.08f, 0.26f), new Vector2(0.92f, 0.47f));
            float h = Mathf.Max(110f, UIMetrics.MinTouch);
            var b = UIFactory.CreateButton(pt, "UpdateButton", "Cập nhật ngay", new Vector2(480, h), () =>
            {
                if (!string.IsNullOrEmpty(_url)) Application.OpenURL(_url);
            }, 40);
            if (UIFactory.IsNew(b)) b.NormalColor = UITheme.Bright[3];
            UIFactory.Place(b.Rect, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(480, h));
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

    /// <summary>
    /// Rung (bật/tắt trong Cài đặt — GameSettings.vibrationOn): Tap() nhẹ khi bấm nút (Android, 15 ms), Success() khi
    /// hoàn thành màn / thắng trận.
    /// </summary>
    public static class Haptics
    {
        public static void Tap()
        {
            if (!GameSettings.Current.vibrationOn || !Application.isMobilePlatform) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vib = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                    vib?.Call("vibrate", 15L);
            }
            catch (Exception) { }
#endif
        }

        public static void Success()
        {
            if (!GameSettings.Current.vibrationOn || !Application.isMobilePlatform) return;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
