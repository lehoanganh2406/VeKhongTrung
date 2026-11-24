using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn "Chọn chủ đề": mỗi chủ đề là một KHINH KHÍ CẦU màu riêng (Chữ cái = xanh dương, Tiếng Việt = hồng, Số = vàng,
    /// Hình học = tím, Con vật = xanh lá, Đồ vật = cam) có biểu tượng lớn, giỏ ghi số sao, tên trên viên trắng; xếp một
    /// hàng VUỐT NGANG để xem. Khinh khí cầu trôi lên xuống nhẹ, xuất hiện lần lượt. Bi Bút Chì gợi ý ở góc dưới trái.
    /// Mỗi khinh khí cầu là instance của prefab khuôn ThemeCard (Assets/Prefabs/UI/Templates) → sửa bố cục ở prefab;
    /// code chỉ điền dữ liệu (tên, màu chủ đề, biểu tượng, số sao).
    /// </summary>
    public class ThemeSelectUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root;
        [SerializeField] ScrollArea _scroll;
        [SerializeField] Text _totalStars;
        [SerializeField] MascotView _mascot;
        [SerializeField] List<DwellButton> _cards = new List<DwellButton>();
        readonly List<Text> _cardStars = new List<Text>();

        public event Action<ThemeDefinition> ThemePicked;
        public event Action BackClicked;
        public event Action StickersClicked;

        public void Build(Transform parent)
        {
            _cards.Clear();
            _cardStars.Clear();
            _root = UIFactory.CreateRect(parent, "ThemeSelect");
            UIFactory.Stretch(_root);

            float icon = Mathf.Max(120f, UIMetrics.MinTouch);
            var back = KidUI.RoundButton(_root, "BackButton", "home", KidPalette.Blue, icon, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(24, -20), Vector2.one * icon);
            var stickers = KidUI.RoundButton(_root, "StickerBookButton", "gift", KidPalette.Pink, icon, () => StickersClicked?.Invoke());
            UIFactory.Place(stickers.Rect, new Vector2(1f, 1f), new Vector2(-24, -20), Vector2.one * icon);

            float side = icon + 50f;
            var title = KidUI.Title(_root, "TitleText", "Bé chọn chủ đề nào?", 76);
            UIFactory.TopStretch(title.rectTransform, -18, 110, side);
            _totalStars = KidUI.StarCounter(_root, "TotalStars", new Vector2(250, 64));
            UIFactory.Place((RectTransform)_totalStars.transform.parent, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(250, 64));

            _scroll = ScrollArea.Create(_root, "CardScroll");
            // Dải dưới (cao 220) dành cho Bi + bong bóng thoại → không đè lên khinh khí cầu
            UIFactory.Stretch(_scroll.Viewport, new Vector2(0, 220), new Vector2(0, -200));
            _scroll.ConfigureHorizontal(380f, 30f, 90);

            foreach (var t in LevelRepository.Themes)
            {
                var theme = t;
                var go = UIFactory.FromTemplate(UITemplateLibrary.ThemeCard, _scroll.Content, "Theme_" + t.Id, BuildCardTemplate);
                var card = go.GetComponent<DwellButton>();
                card.SetOnClick(() => ThemePicked?.Invoke(theme));
                card.ClipRect = _scroll.Viewport;
                UIFactory.Element(card, 380f, -1);
                // Dữ liệu chủ đề (JSON) → luôn điền
                var balloon = Find<Image>(go.transform, "Balloon");
                if (balloon != null) balloon.color = t.Color;
                if (card.Label != null) card.Label.text = t.Name;
                var img = Find<Image>(go.transform, "Icon");
                if (img != null) img.sprite = IconFactory.FromStrokes("theme_" + t.Id, t.IconStrokes, 0.09f);
                _cards.Add(card);
                _cardStars.Add(Find<Text>(go.transform, "Stars"));
                if (balloon != null) KidUI.PlayfulTilt(balloon.transform, _cards.Count);
            }

            _mascot = MascotView.Create(_root, "Mascot", 200f, MascotView.BubbleSide.Right, 420f);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 0f), new Vector2(40f, 12f), new Vector2(133f, 200f));
            _root.gameObject.SetActive(false);
        }

        static T Find<T>(Transform t, string name) where T : Component
        {
            var c = t.Find(name);
            return c != null ? c.GetComponent<T>() : null;
        }

        /// <summary>Khinh khí cầu chủ đề (dùng để tạo prefab khuôn ThemeCard và khi không có khuôn).</summary>
        public static GameObject BuildCardTemplate(Transform parent)
        {
            var card = UIFactory.BuildButton(parent, "ThemeCard");
            card.Rect.sizeDelta = new Vector2(380, 600);
            card.TintBackground = false;
            card.AutoContrast = false;
            card.HoverScale = 1.06f;
            card.Background.sprite = RenderUtil.White;
            card.Background.type = Image.Type.Simple;
            card.Background.color = new Color(1f, 1f, 1f, 0f);   // trong suốt nhưng vẫn nhận chạm

            Image Part(string name, Sprite sprite, Color color, Vector2 min, Vector2 max)
            {
                var img = UIFactory.CreateImage(card.Rect, name, color, sprite);
                img.preserveAspect = true;
                var tg = img.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                img.rectTransform.anchorMin = min; img.rectTransform.anchorMax = max;
                img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;
                return img;
            }
            var basket = Part("Basket", KidArt.Get("Basket"), Color.white, new Vector2(0.26f, 0.22f), new Vector2(0.74f, 0.36f));
            var balloon = Part("Balloon", KidArt.Get("Balloon"), KidPalette.Blue, new Vector2(0.04f, 0.34f), new Vector2(0.96f, 1f));
            Part("Shine", KidArt.Get("Shine"), Color.white, new Vector2(0.2f, 0.78f), new Vector2(0.42f, 0.92f));
            // Biểu tượng chủ đề (trắng) ở giữa bóng
            var icon = UIFactory.CreateImage(card.Rect, "Icon", Color.white, IconFactory.Get("star"));
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = new Vector2(0.24f, 0.55f); icon.rectTransform.anchorMax = new Vector2(0.76f, 0.9f);
            icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
            var outline = icon.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f);
            outline.effectDistance = new Vector2(3, -3);
            // Số sao trên giỏ
            var star = Part("StarIcon", KidArt.Get("StarGold"), Color.white, new Vector2(0.27f, 0.235f), new Vector2(0.43f, 0.34f));
            var st = UIFactory.CreateText(card.Rect, "Stars", "0/0", 32, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            st.rectTransform.anchorMin = new Vector2(0.43f, 0.235f); st.rectTransform.anchorMax = new Vector2(0.78f, 0.34f);
            st.rectTransform.offsetMin = st.rectTransform.offsetMax = Vector2.zero;
            var stg = st.GetComponent<ThemedGraphic>(); if (stg != null) stg.color = ThemeColor.None;
            UIFactory.AddShadow(st);
            // Tên chủ đề trên viên trắng
            var pill = UIFactory.CreateImage(card.Rect, "LabelPill", Color.white, KidArt.Get("PillOutlined"));
            pill.type = Image.Type.Sliced;
            var ptg = pill.GetComponent<ThemedGraphic>(); if (ptg != null) ptg.color = ThemeColor.None;
            pill.rectTransform.anchorMin = new Vector2(0.02f, 0f); pill.rectTransform.anchorMax = new Vector2(0.98f, 0.19f);
            pill.rectTransform.offsetMin = pill.rectTransform.offsetMax = Vector2.zero;
            card.Label.transform.SetAsLastSibling();
            var lrt = card.Label.rectTransform;
            lrt.anchorMin = new Vector2(0.06f, 0.01f); lrt.anchorMax = new Vector2(0.94f, 0.18f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            card.Label.text = "Chủ đề";
            card.Label.color = KidPalette.Ink;
            card.Label.fontSize = 40;
            card.Label.resizeTextMaxSize = 40;
            var o = card.Label.GetComponent<Outline>(); if (o != null) o.enabled = false;
            var ltg = card.Label.GetComponent<ThemedGraphic>();
            if (ltg != null) { ltg.fontSize = ThemeFontSize.Custom; ltg.baseSize = 40; ltg.color = ThemeColor.Text; }
            return card.gameObject;
        }

        public void Show()
        {
            Refresh();
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            if (was) return;
            UITween.SlideFadeIn(_root, new Vector2(120f, 0f));
            var items = new List<Transform>();
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] == null) continue;
                items.Add(_cards[i].transform);
                // Khinh khí cầu trôi lên xuống, lệch pha nhau
                foreach (var n in new[] { "Balloon", "Shine", "Icon", "Basket", "StarIcon", "Stars" })
                {
                    var rt = _cards[i].transform.Find(n) as RectTransform;
                    if (rt != null) UITween.Float(rt, 12f, 3.2f, i * 0.21f % 1f, Vector2.zero);
                }
            }
            UITween.StaggerIn(items);
            if (_mascot != null)
            {
                _mascot.SetMood(MascotMood.Happy);
                _mascot.Say("Vuốt ngang để xem thêm nhé!", 5f);
            }
        }

        public void Hide() => _root.gameObject.SetActive(false);

        void Refresh()
        {
            var themes = LevelRepository.Themes;
            int total = 0;
            for (int i = 0; i < themes.Count && i < _cardStars.Count; i++)
            {
                int s = ProgressData.ThemeStars(themes[i]);
                int m = themes[i].Levels.Count * 3;
                total += s;
                if (_cardStars[i] != null) _cardStars[i].text = $"{s}/{m}";
            }
            _totalStars.text = total.ToString();
        }

        /// <summary>Giữ cho trình sinh scene.</summary>
        public void ForceLayout() => _scroll?.Rebuild();
    }
}
