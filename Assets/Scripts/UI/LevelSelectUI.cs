using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn "Chọn màn": lưới ô cuộn được; mỗi ô có hình xem trước, tên, 3 sao; màn chưa mở có ổ khóa.
    /// Ô màn sinh lúc chạy từ prefab khuôn LevelCard (sửa bố cục ô ở Assets/Prefabs/UI/Templates/LevelCard.prefab).
    /// </summary>
    public class LevelSelectUI : MonoBehaviour
    {
        static readonly Color StarOn = new Color(1f, 0.82f, 0.2f);
        static readonly Color StarOff = new Color(1f, 1f, 1f, 0.18f);

        [SerializeField] RectTransform _root;
        [SerializeField] ScrollArea _scroll;
        [SerializeField] Text _title;
        ThemeDefinition _theme;
        readonly List<GameObject> _cells = new List<GameObject>();


        public event Action<LevelDefinition> LevelPicked;
        public event Action BackClicked;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "LevelSelect");
            UIFactory.Stretch(_root);
            float icon = Mathf.Max(100f, UIMetrics.MinTouch);
            var back = UIFactory.CreateIconButton(_root, "BackButton", "back", "", Vector2.one * icon, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(20, -20), back.Rect.sizeDelta);
            _title = UIFactory.CreateText(_root, "TitleText", "", 60, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStretch(_title.rectTransform, -30, 90, icon + 40f);
            UIFactory.AddShadow(_title);

            _scroll = ScrollArea.Create(_root, "LevelScroll");
            UIFactory.Stretch(_scroll.Viewport, new Vector2(20, 10), new Vector2(-20, -140));
            // Ô màn rộng 200–260 (≥ 1.6 × cỡ chạm tối thiểu), cao = 1.15 × rộng; số cột theo bề ngang
            _scroll.ConfigureGrid(200f, 260f, 1.15f, 20f, 0f, 0, 1.6f);
            _root.gameObject.SetActive(false);
        }

        public void Show(ThemeDefinition theme)
        {
            if (_theme != theme) Rebuild(theme);
            Refresh();
            _root.gameObject.SetActive(true);
            _scroll.Rebuild();
        }

        public void Hide() => _root.gameObject.SetActive(false);
        public ThemeDefinition Theme => _theme;

        void Rebuild(ThemeDefinition theme)
        {
            _theme = theme;
            foreach (var c in _cells) { c.transform.SetParent(null, false); Destroy(c); }
            _cells.Clear();
            _title.text = theme.Name;
            _scroll.ScrollToTop();
            foreach (var l in theme.Levels)
            {
                var level = l;
                var go = UIFactory.FromTemplate(UITemplateLibrary.LevelCard, _scroll.Content, "Level_" + l.Id, BuildCardTemplate);
                var b = go.GetComponent<DwellButton>();
                b.SetOnClick(() => LevelPicked?.Invoke(level));
                b.ClipRect = _scroll.Viewport;
                b.NormalColor = Color.Lerp(theme.Color, Color.black, 0.15f);
                b.HoverColor = theme.Color;
                var preview = level.Type == LevelType.FreeCheck ? IconFactory.Get("teach")
                    : IconFactory.FromStrokes("level_" + l.Id, l.Strokes, 0.08f);
                var img = go.transform.Find("Preview")?.GetComponent<Image>();
                if (img != null) img.sprite = preview;
                if (b.Label != null) b.Label.text = $"{l.Index + 1}. {l.Name}";
                _cells.Add(go);
            }
        }

        /// <summary>Bố cục ô màn (dùng để tạo prefab khuôn LevelCard và khi không có khuôn).</summary>
        public static GameObject BuildCardTemplate(Transform parent)
        {
            var b = UIFactory.BuildButton(parent, "LevelCard");
            b.Rect.sizeDelta = new Vector2(220, 250);
            b.Label.fontSize = 26;
            b.Label.resizeTextMaxSize = 26;
            var ltg = b.Label.GetComponent<ThemedGraphic>();
            if (ltg != null) { ltg.fontSize = ThemeFontSize.Custom; ltg.baseSize = 26; }
            var img = UIFactory.CreateImage(b.Rect, "Preview", Color.white, IconFactory.Get("letter"));
            img.preserveAspect = true;
            var ptg = img.GetComponent<ThemedGraphic>();
            if (ptg != null) ptg.color = ThemeColor.None;   // mờ đi khi màn bị khóa (code đặt)
            var irt = img.rectTransform;
            irt.anchorMin = new Vector2(0.12f, 0.38f);
            irt.anchorMax = new Vector2(0.88f, 0.95f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;

            var lrt = b.Label.rectTransform;
            b.Label.text = "1. Màn";
            lrt.anchorMin = new Vector2(0f, 0.17f);
            lrt.anchorMax = new Vector2(1f, 0.38f);
            lrt.offsetMin = new Vector2(6, 0);
            lrt.offsetMax = new Vector2(-6, 0);

            for (int s = 0; s < 3; s++)
            {
                var star = UIFactory.CreateImage(b.Rect, "Star" + s, StarOff, RenderUtil.Star);
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0.5f + (s - 1) * 0.24f, 0.09f);
                star.rectTransform.sizeDelta = new Vector2(40, 40);
            }
            var lockImg = UIFactory.CreateImage(b.Rect, "Lock", new Color(1, 1, 1, 0.95f), IconFactory.Get("lock"));
            lockImg.preserveAspect = true;
            var krt = lockImg.rectTransform;
            krt.anchorMin = new Vector2(0.3f, 0.45f);
            krt.anchorMax = new Vector2(0.7f, 0.9f);
            krt.offsetMin = krt.offsetMax = Vector2.zero;
            return b.gameObject;
        }

        void Refresh()
        {
            for (int i = 0; i < _cells.Count && i < _theme.Levels.Count; i++)
            {
                var l = _theme.Levels[i];
                var b = _cells[i].GetComponent<DwellButton>();
                bool unlocked = ProgressData.IsUnlocked(l);
                int stars = ProgressData.GetStars(l.Id);
                b.Interactable = unlocked;
                var tr = _cells[i].transform;
                tr.Find("Lock")?.gameObject.SetActive(!unlocked);
                var pv = tr.Find("Preview")?.GetComponent<Image>();
                if (pv != null) pv.color = unlocked ? Color.white : new Color(1, 1, 1, 0.25f);
                for (int s = 0; s < 3; s++)
                {
                    var st = tr.Find("Star" + s)?.GetComponent<Image>();
                    if (st != null) st.color = s < stars ? StarOn : StarOff;
                }
            }
        }

    }
}
