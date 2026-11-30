using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hướng dẫn lần đầu (3 trang cử chỉ), có "Bỏ qua". Đã xem → GameSettings.onboardingDone (không hiện lại).
    /// Bi Bút Chì dẫn dắt từng trang (biểu cảm đổi theo trang), biểu tượng cử chỉ lớn trong bong bóng màu.
    /// </summary>
    public class OnboardingUI : MonoBehaviour
    {
        public static readonly (string icon, string title, string text)[] Pages =
        {
            ("hand", "CHỤM ngón cái và ngón trỏ để vẽ", "Chụm đầu ngón cái chạm đầu ngón trỏ rồi di chuyển — nét vẽ đi theo. Thả ra là dừng vẽ.\nTrên điện thoại: chạm và kéo ngón tay trên màn hình."),
            ("eye", "Giơ ngón trỏ để DI CHUYỂN, xòe tay để XÓA", "Giơ ngón trỏ (không chụm): con trỏ di chuyển mà không vẽ.\nXòe cả bàn tay giữ 1 giây: xóa hết bảng vẽ."),
            ("magic", "Giữ YÊN để AI nắn hình", "Vẽ xong giữ ngón tay đứng yên một chút: AI nắn thành hình tròn, chữ cái…\nGiữ con trỏ trên nút 1 giây để bấm nút."),
        };

        /// <summary>
        /// Hướng dẫn dùng CAMERA (hiện khi bé / bố mẹ chọn "Camera" trong Cài đặt): đặt máy, chụm để vẽ, ngón trỏ để di chuyển
        /// và bấm nút bằng cách giữ con trỏ, xòe tay để xóa.
        /// </summary>
        public static readonly (string icon, string title, string text)[] CameraPages =
        {
            ("camera", "Cho camera thấy BÀN TAY", "Đặt máy đứng yên, bé ngồi cách khoảng một cánh tay (40–60 cm), chỗ đủ sáng.\nGiơ một bàn tay trước camera — khung nhỏ ở góc dưới phải cho bé thấy tay mình (chạm để thu nhỏ)."),
            ("hand", "CHỤM ngón cái + ngón trỏ để VẼ", "Chụm đầu ngón cái chạm đầu ngón trỏ rồi di chuyển tay — nét vẽ đi theo.\nMở hai ngón ra là dừng vẽ."),
            ("eye", "Giơ NGÓN TRỎ để di chuyển và bấm nút", "Chỉ giơ ngón trỏ: con trỏ đi theo mà không vẽ.\nĐưa con trỏ lên một nút và GIỮ YÊN 1 giây (vòng tròn chạy đầy) là bấm được nút."),
            ("trash", "XÒE cả bàn tay để xóa hết", "Xòe năm ngón và giữ 1 giây: xóa hết bảng vẽ.\nVẽ xong giữ ngón tay đứng yên một chút: AI nắn thành hình đẹp."),
        };

        (string icon, string title, string text)[] _pages = Pages;
        bool _cameraGuide;

        [SerializeField] RectTransform _root;
        [SerializeField] Image _icon, _iconBubble;
        [SerializeField] MascotView _mascot;
        static readonly Color[] PageColors = { KidPalette.Orange, KidPalette.Blue, KidPalette.Purple };
        static readonly MascotMood[] PageMoods = { MascotMood.Happy, MascotMood.Surprised, MascotMood.Cheer };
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
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            UIFactory.Untheme(sky);
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.1f, 0.05f), new Vector2(0.9f, 0.95f));
            UIHitTest.Register(panel.rectTransform);
            var pt = panel.rectTransform;
            _mascot = MascotView.Create(pt, "Mascot", 380f, null);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 0.5f), new Vector2(50f, 60f), new Vector2(253f, 380f));
            _iconBubble = UIFactory.CreateImage(pt, "IconBubble", KidPalette.Orange, KidArt.Get("CandyCircle"));
            if (UIFactory.IsNew(_iconBubble)) _iconBubble.preserveAspect = true;
            UIFactory.Fraction(_iconBubble.rectTransform, new Vector2(0.42f, 0.58f), new Vector2(0.64f, 0.95f));
            UIFactory.Untheme(_iconBubble);
            _icon = UIFactory.CreateImage(_iconBubble.transform, "PageIcon", Color.white, IconFactory.Get("hand"));
            if (UIFactory.IsNew(_icon)) _icon.preserveAspect = true;
            UIFactory.Fraction(_icon.rectTransform, new Vector2(0.22f, 0.26f), new Vector2(0.78f, 0.82f));
            _title = KidUI.Title(pt, "TitleText", "", 64);
            UIFactory.Fraction(_title.rectTransform, new Vector2(0.26f, 0.44f), new Vector2(0.97f, 0.57f));
            _text = UIFactory.CreateText(pt, "BodyText", "", 38, UITheme.TextDim);
            UIFactory.Fraction(_text.rectTransform, new Vector2(0.28f, 0.24f), new Vector2(0.95f, 0.44f));
            _pageText = UIFactory.CreateText(pt, "PageText", "", 32, UITheme.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Fraction(_pageText.rectTransform, new Vector2(0.3f, 0.17f), new Vector2(0.7f, 0.23f));
            float h = Mathf.Max(110f, UIMetrics.MinTouch);
            var row = UIFactory.CreateRect(pt, "Buttons");
            UIFactory.BottomStretch(row, 30f, h, 40f);
            UIFactory.Row(row, 40f);
            _skip = KidUI.PillButton(row, "SkipButton", "close", "Bỏ qua", KidPalette.Blue, new Vector2(320, h), Finish, 36);
            UIFactory.Element(_skip, 320, h);
            _next = KidUI.PillButton(row, "NextButton", "next", "Tiếp", UITheme.Primary, new Vector2(420, h), Next, 42);
            UIFactory.Element(_next, 420, h);
            _root.gameObject.SetActive(false);
        }

        public void Hide() { if (_root != null) _root.gameObject.SetActive(false); }

        public void Show(Action done) => Show(done, Pages, false);

        /// <summary>Hướng dẫn dùng camera (Cài đặt → Điều khiển → Camera). Không đổi cờ onboardingDone.</summary>
        public void ShowCameraGuide(Action done = null) => Show(done, CameraPages, true);

        /// <summary>Đang hiện hướng dẫn camera (test).</summary>
        public bool ShowingCameraGuide => Visible && _cameraGuide;

        void Show(Action done, (string icon, string title, string text)[] pages, bool cameraGuide)
        {
            _pages = pages;
            _cameraGuide = cameraGuide;
            _done = done;
            _page = 0;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Render();
        }

        void Render()
        {
            var p = _pages[_page];
            _icon.sprite = IconFactory.Get(p.icon);
            _title.text = p.title;
            _text.text = p.text;
            _pageText.text = (_cameraGuide ? "Dùng camera · " : "") + $"{_page + 1} / {_pages.Length}";
            _next.SetLabel(_page == _pages.Length - 1 ? (_cameraGuide ? "Thử ngay!" : "Vẽ thôi!") : "Tiếp");
            _skip.gameObject.SetActive(_page < _pages.Length - 1);
            if (_iconBubble != null) _iconBubble.color = PageColors[_page % PageColors.Length];
            if (_mascot != null) _mascot.SetMood(PageMoods[_page % PageMoods.Length]);
            if (_iconBubble != null) UITween.PopIn(_iconBubble.transform);
        }

        void Next()
        {
            if (_page < _pages.Length - 1) { _page++; Render(); }
            else Finish();
        }

        void Finish()
        {
            if (!_cameraGuide)
            {
                GameSettings.Current.onboardingDone = true;
                GameSettings.Current.Save();
            }
            _root.gameObject.SetActive(false);
            var d = _done;
            _done = null;
            d?.Invoke();
        }
    }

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
