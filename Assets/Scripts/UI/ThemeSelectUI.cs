using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn "Chọn chủ đề": thẻ lớn nhiều màu (biểu tượng, tên, tổng sao), cuộn được.
    /// Mỗi thẻ là instance của prefab khuôn ThemeCard (Assets/Prefabs/UI/Templates) → sửa bố cục thẻ ở prefab;
    /// code chỉ điền dữ liệu (tên, màu chủ đề, biểu tượng, số sao).
    /// [ExecuteAlways]: lưới thẻ tự xếp lại trong Editor khi đổi tỉ lệ khung hình.
    /// </summary>
    [ExecuteAlways]
    public class ThemeSelectUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root;
        [SerializeField] ScrollArea _scroll;
        [SerializeField] Text _totalStars;
        [SerializeField] List<DwellButton> _cards = new List<DwellButton>();
        readonly List<Text> _cardStars = new List<Text>();
        Vector2 _lastSize;

        public event Action<ThemeDefinition> ThemePicked;
        public event Action BackClicked;
        public event Action StickersClicked;

        public void Build(Transform parent)
        {
            _cards.Clear();
            _cardStars.Clear();
            _root = UIFactory.CreateRect(parent, "ThemeSelect");
            UIFactory.Stretch(_root);

            float icon = Mathf.Max(100f, UIMetrics.MinTouch);
            var back = UIFactory.CreateIconButton(_root, "Back", "home", "", Vector2.one * icon, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -20), back.Rect.sizeDelta);
            var stickers = UIFactory.CreateIconButton(_root, "Stickers", "trophy", "", Vector2.one * icon, () => StickersClicked?.Invoke());
            if (UIFactory.IsNew(stickers)) stickers.NormalColor = UITheme.Bright[2];
            UIFactory.Place(stickers.Rect, new Vector2(1f, 1f), new Vector2(-20, -20), stickers.Rect.sizeDelta);

            var title = UIFactory.CreateText(_root, "Title", "BÉ CHỌN CHỦ ĐỀ NÀO?", 64, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1100, 90));
            UIFactory.AddShadow(title);
            _totalStars = UIFactory.CreateText(_root, "Total", "", 34, Color.white);
            UIFactory.Place(_totalStars.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -115), new Vector2(800, 50));

            _scroll = ScrollArea.Create(_root, "Cards");
            UIFactory.Stretch(_scroll.Viewport, new Vector2(20, 10), new Vector2(-20, -170));

            foreach (var t in LevelRepository.Themes)
            {
                var theme = t;
                var go = UIFactory.FromTemplate(UITemplateLibrary.ThemeCard, _scroll.Content, "Theme_" + t.Id, BuildCardTemplate);
                var card = go.GetComponent<DwellButton>();
                card.SetOnClick(() => ThemePicked?.Invoke(theme));
                card.ClipRect = _scroll.Viewport;
                // Dữ liệu chủ đề (JSON) → luôn điền
                card.NormalColor = t.Color;
                card.HoverColor = Color.Lerp(t.Color, Color.white, 0.25f);
                if (card.Label != null) card.Label.text = t.Name;
                var img = Find<Image>(go.transform, "Icon");
                if (img != null) img.sprite = IconFactory.FromStrokes("theme_" + t.Id, t.IconStrokes, 0.09f);
                _cards.Add(card);
                _cardStars.Add(Find<Text>(go.transform, "Stars"));
            }
            _root.gameObject.SetActive(false);
        }

        static T Find<T>(Transform t, string name) where T : Component
        {
            var c = t.Find(name);
            return c != null ? c.GetComponent<T>() : null;
        }

        /// <summary>Bố cục thẻ chủ đề (dùng để tạo prefab khuôn ThemeCard và khi không có khuôn).</summary>
        public static GameObject BuildCardTemplate(Transform parent)
        {
            var card = UIFactory.BuildButton(parent, "ThemeCard");
            card.Rect.sizeDelta = new Vector2(500, 300);
            card.NormalColor = UITheme.Bright[4];

            var img = UIFactory.CreateImage(card.Rect, "Icon", Color.white, IconFactory.Get("star"));
            img.preserveAspect = true;
            img.rectTransform.anchorMin = new Vector2(0.05f, 0.3f);
            img.rectTransform.anchorMax = new Vector2(0.45f, 0.95f);
            img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;

            var lrt = card.Label.rectTransform;
            card.Label.text = "Chủ đề";
            card.Label.fontSize = 40;
            card.Label.resizeTextMaxSize = 40;
            card.Label.alignment = TextAnchor.MiddleLeft;
            var ltg = card.Label.GetComponent<ThemedGraphic>();
            if (ltg != null) { ltg.fontSize = ThemeFontSize.Custom; ltg.baseSize = 40; }
            lrt.anchorMin = new Vector2(0.47f, 0.3f);
            lrt.anchorMax = new Vector2(0.97f, 0.95f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            UIFactory.AddShadow(card.Label);

            var star = UIFactory.CreateImage(card.Rect, "Star", UITheme.Accent, RenderUtil.Star);
            star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0.08f, 0.15f);
            star.rectTransform.sizeDelta = new Vector2(56, 56);
            var st = UIFactory.CreateText(card.Rect, "Stars", "0 / 0", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            st.rectTransform.anchorMin = new Vector2(0.15f, 0.02f);
            st.rectTransform.anchorMax = new Vector2(0.97f, 0.28f);
            st.rectTransform.offsetMin = st.rectTransform.offsetMax = Vector2.zero;
            UIFactory.AddShadow(st);
            return card.gameObject;
        }

        public void Show()
        {
            Refresh();
            _root.gameObject.SetActive(true);
            _lastSize = Vector2.zero;
        }

        public void Hide() => _root.gameObject.SetActive(false);

        void Refresh()
        {
            var themes = LevelRepository.Themes;
            int total = 0, max = 0;
            for (int i = 0; i < themes.Count && i < _cardStars.Count; i++)
            {
                int s = ProgressData.ThemeStars(themes[i]);
                int m = themes[i].Levels.Count * 3;
                total += s;
                max += m;
                if (_cardStars[i] != null) _cardStars[i].text = $"{s} / {m}   ·   {themes[i].Levels.Count} màn";
            }
            _totalStars.text = $"Tổng số sao: {total} / {max}";
        }

        void Update()
        {
            if (_scroll == null || _scroll.Viewport == null) return;
            var size = _scroll.Viewport.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _lastSize = size;
            float w = Mathf.Clamp((size.x - 4 * 24f) / 3f, 380f, 600f);
            var rts = new List<RectTransform>();
            foreach (var c in _cards) if (c != null) rts.Add(c.Rect);
            _scroll.LayoutGrid(rts, new Vector2(w, Mathf.Max(w * 0.58f, UIMetrics.MinTouch)), 24f);
        }

        /// <summary>Xếp lại ngay (trình sinh scene gọi trước khi lưu prefab).</summary>
        public void ForceLayout()
        {
            _lastSize = Vector2.zero;
            Update();
        }
    }
}
