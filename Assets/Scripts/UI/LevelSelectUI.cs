using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn "Chọn màn" dạng BẢN ĐỒ HÀNH TRÌNH: các trạm tròn nối nhau bằng đường chấm uốn lượn từ trên xuống (cuộn dọc).
    /// Mỗi trạm: hình xem trước (chữ/hình của màn), huy hiệu số thứ tự, 0–3 sao bên dưới. Màn đã mở sáng màu chủ đề, màn
    /// khóa xám có ổ khóa. Bi Bút Chì đứng cạnh trạm hiện tại (màn mở đầu tiên chưa có sao) và tự cuộn tới đó.
    /// Trạm sinh lúc chạy từ prefab khuôn LevelCard (sửa ở Assets/Prefabs/UI/Templates/LevelCard.prefab).
    /// Vị trí: x = giữa + sin(0.9·i)·biên độ (đường lượn), y = i·bước; tự xếp lại khi bề ngang đổi.
    /// </summary>
    public class LevelSelectUI : MonoBehaviour
    {
        const float Node = 180f, Step = 230f, DotsPerGap = 3;

        [SerializeField] RectTransform _root;
        [SerializeField] ScrollArea _scroll;
        [SerializeField] Text _title;
        [SerializeField] MascotView _mascot;
        ThemeDefinition _theme;
        readonly List<GameObject> _cells = new List<GameObject>();
        readonly List<RectTransform> _dots = new List<RectTransform>();
        LayoutElement _contentSize;
        float _lastWidth;
        int _current;

        public event Action<LevelDefinition> LevelPicked;
        public event Action BackClicked;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "LevelSelect");
            UIFactory.Stretch(_root);
            float icon = Mathf.Max(120f, UIMetrics.MinTouch);
            var back = KidUI.RoundButton(_root, "BackButton", "back", KidPalette.Blue, icon, () => BackClicked?.Invoke());
            UIFactory.Place(back.Rect, new Vector2(0f, 1f), new Vector2(24, -20), Vector2.one * icon);
            _title = KidUI.Title(_root, "TitleText", "", 72);
            UIFactory.TopStretch(_title.rectTransform, -18, 110, icon + 50f);

            _scroll = ScrollArea.Create(_root, "LevelScroll");
            UIFactory.Stretch(_scroll.Viewport, new Vector2(20, 0), new Vector2(-20, -140));
            _contentSize = UIFactory.GetOrAdd<LayoutElement>(_scroll.Content.gameObject);
            _root.gameObject.SetActive(false);
        }

        public void Show(ThemeDefinition theme)
        {
            if (_theme != theme) Rebuild(theme);
            Refresh();
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(true);
            if (!was) UITween.SlideFadeIn(_root, new Vector2(120f, 0f));
            _lastWidth = 0f;
            Relayout();
            ScrollToCurrent();
        }

        public void Hide() => _root.gameObject.SetActive(false);
        public ThemeDefinition Theme => _theme;

        void Rebuild(ThemeDefinition theme)
        {
            _theme = theme;
            foreach (var c in _cells) { c.transform.SetParent(null, false); Destroy(c); }
            foreach (var d in _dots) if (d != null) { d.SetParent(null, false); Destroy(d.gameObject); }
            if (_mascot != null) { Destroy(_mascot.gameObject); _mascot = null; }
            _cells.Clear();
            _dots.Clear();
            _title.text = theme.Name;
            // Đường chấm trước (nằm dưới các trạm)
            for (int i = 0; i + 1 < theme.Levels.Count; i++)
                for (int k = 0; k < DotsPerGap; k++)
                {
                    var dot = UIFactory.CreateImage(_scroll.Content, $"Dot_{i}_{k}", Color.white, KidArt.Get("PathDot"));
                    dot.preserveAspect = true;
                    var tg = dot.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                    var rt = dot.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.sizeDelta = new Vector2(34, 34);
                    _dots.Add(rt);
                }
            foreach (var l in theme.Levels)
            {
                var level = l;
                var go = UIFactory.FromTemplate(UITemplateLibrary.LevelCard, _scroll.Content, "Level_" + l.Id, BuildCardTemplate);
                var b = go.GetComponent<DwellButton>();
                b.SetOnClick(() => LevelPicked?.Invoke(level));
                b.ClipRect = _scroll.Viewport;
                b.NormalColor = theme.Color;
                b.HoverColor = KidPalette.Lighter(theme.Color, 0.2f);
                var preview = level.Type == LevelType.FreeCheck ? IconFactory.Get("teach")
                    : IconFactory.FromStrokes("level_" + l.Id, l.Strokes, 0.1f);
                var img = go.transform.Find("Preview")?.GetComponent<Image>();
                if (img != null) img.sprite = preview;
                if (b.Label != null) b.Label.text = (l.Index + 1).ToString();
                KidUI.PlayfulTilt(go.transform, l.Index);
                _cells.Add(go);
            }
            _mascot = MascotView.Create(_scroll.Content, "Mascot", 200f, null);
            _mascot.Rect.anchorMin = _mascot.Rect.anchorMax = new Vector2(0f, 1f);
            _mascot.Rect.sizeDelta = new Vector2(134f, 200f);
            _scroll.ScrollToTop();
        }

        void Update()
        {
            if (_root != null && _root.gameObject.activeSelf && _scroll != null && !Mathf.Approximately(_scroll.Viewport.rect.width, _lastWidth))
                Relayout();
        }

        Vector2 NodePos(int i, float width)
        {
            float amp = Mathf.Min(width * 0.3f, 520f);
            return new Vector2(width * 0.5f + Mathf.Sin(i * 0.9f) * amp, -(140f + i * Step));
        }

        /// <summary>Đặt trạm, chấm đường đi và Bi theo bề ngang hiện tại.</summary>
        void Relayout()
        {
            if (_theme == null || _scroll == null) return;
            float w = _scroll.Viewport.rect.width;
            if (w < 10f) return;
            _lastWidth = w;
            int n = _cells.Count;
            for (int i = 0; i < n; i++)
            {
                var rt = (RectTransform)_cells[i].transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(Node, Node);
                rt.anchoredPosition = NodePos(i, w);
            }
            int d = 0;
            for (int i = 0; i + 1 < n; i++)
            {
                var a = NodePos(i, w);
                var b = NodePos(i + 1, w);
                for (int k = 0; k < DotsPerGap && d < _dots.Count; k++, d++)
                    _dots[d].anchoredPosition = Vector2.Lerp(a, b, (k + 1f) / (DotsPerGap + 1f));
            }
            if (_contentSize != null) _contentSize.preferredHeight = 140f + n * Step + 80f;
            if (_mascot != null && n > 0)
            {
                var p = NodePos(_current, w);
                bool left = p.x > w * 0.5f;
                _mascot.Rect.anchoredPosition = p + new Vector2(left ? -Node * 0.95f : Node * 0.95f, 10f);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.Content);
        }

        void ScrollToCurrent()
        {
            if (_scroll?.Scroll == null || _cells.Count == 0) return;
            Canvas.ForceUpdateCanvases();
            float contentH = _scroll.Content.rect.height, viewH = _scroll.Viewport.rect.height;
            if (contentH <= viewH) { _scroll.ScrollToTop(); return; }
            float y = -NodePos(_current, _lastWidth).y - viewH * 0.4f;
            _scroll.Scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(y / (contentH - viewH));
        }

        /// <summary>Trạm (dùng để tạo prefab khuôn LevelCard và khi không có khuôn).</summary>
        public static GameObject BuildCardTemplate(Transform parent)
        {
            var b = UIFactory.BuildButton(parent, "LevelCard");
            b.Rect.sizeDelta = new Vector2(Node, Node);
            b.Background.sprite = KidArt.Get("CandyCircle");
            b.Background.type = Image.Type.Simple;
            b.Background.preserveAspect = true;
            b.HoverScale = 1.08f;
            var img = UIFactory.CreateImage(b.Rect, "Preview", Color.white, IconFactory.Get("letter"));
            img.preserveAspect = true;
            var ptg = img.GetComponent<ThemedGraphic>(); if (ptg != null) ptg.color = ThemeColor.None;
            var irt = img.rectTransform;
            irt.anchorMin = new Vector2(0.24f, 0.3f); irt.anchorMax = new Vector2(0.76f, 0.82f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            // Huy hiệu số thứ tự (góc trên phải)
            var badge = UIFactory.CreateImage(b.Rect, "NumberBadge", Color.white, KidArt.Get("CandyCircle"));
            badge.preserveAspect = true;
            var btg = badge.GetComponent<ThemedGraphic>(); if (btg != null) btg.color = ThemeColor.None;
            badge.rectTransform.anchorMin = new Vector2(0.66f, 0.66f); badge.rectTransform.anchorMax = new Vector2(1.06f, 1.06f);
            badge.rectTransform.offsetMin = badge.rectTransform.offsetMax = Vector2.zero;
            b.Label.transform.SetAsLastSibling();
            var lrt = b.Label.rectTransform;
            lrt.anchorMin = new Vector2(0.66f, 0.68f); lrt.anchorMax = new Vector2(1.06f, 1.04f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            b.Label.text = "1";
            b.Label.fontSize = 40;
            b.Label.resizeTextMaxSize = 40;
            b.Label.color = KidPalette.Ink;
            var lo = b.Label.GetComponent<Outline>(); if (lo != null) lo.enabled = false;
            b.AutoContrast = false;
            var ltg = b.Label.GetComponent<ThemedGraphic>();
            if (ltg != null) { ltg.fontSize = ThemeFontSize.Custom; ltg.baseSize = 40; ltg.color = ThemeColor.Text; }
            // 3 sao dưới trạm
            for (int s = 0; s < 3; s++)
            {
                var star = UIFactory.CreateImage(b.Rect, "Star" + s, Color.white, KidArt.Get("StarEmpty"));
                star.preserveAspect = true;
                var stg = star.GetComponent<ThemedGraphic>(); if (stg != null) stg.color = ThemeColor.None;
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0.5f + (s - 1) * 0.3f, s == 1 ? -0.1f : -0.04f);
                star.rectTransform.sizeDelta = new Vector2(58, 58);
            }
            var lockImg = UIFactory.CreateImage(b.Rect, "Lock", Color.white, KidArt.Get("LockBadge"));
            lockImg.preserveAspect = true;
            var ktg = lockImg.GetComponent<ThemedGraphic>(); if (ktg != null) ktg.color = ThemeColor.None;
            var krt = lockImg.rectTransform;
            krt.anchorMin = new Vector2(0.22f, 0.24f); krt.anchorMax = new Vector2(0.78f, 0.84f);
            krt.offsetMin = krt.offsetMax = Vector2.zero;
            return b.gameObject;
        }

        void Refresh()
        {
            _current = 0;
            bool found = false;
            for (int i = 0; i < _cells.Count && i < _theme.Levels.Count; i++)
            {
                var l = _theme.Levels[i];
                var b = _cells[i].GetComponent<DwellButton>();
                bool unlocked = ProgressData.IsUnlocked(l);
                int stars = ProgressData.GetStars(l.Id);
                if (unlocked) { if (!found) _current = i; if (stars == 0 && !found) { _current = i; found = true; } }
                b.Interactable = unlocked;
                var tr = _cells[i].transform;
                tr.Find("Lock")?.gameObject.SetActive(!unlocked);
                var pv = tr.Find("Preview")?.GetComponent<Image>();
                if (pv != null) pv.color = unlocked ? Color.white : new Color(1, 1, 1, 0.35f);
                for (int s = 0; s < 3; s++)
                {
                    var st = tr.Find("Star" + s)?.GetComponent<Image>();
                    if (st != null) st.sprite = KidArt.Get(s < stars ? "StarGold" : "StarEmpty");
                }
            }
            if (!found)
                for (int i = _theme.Levels.Count - 1; i >= 0; i--)
                    if (ProgressData.IsUnlocked(_theme.Levels[i])) { _current = i; break; }
            if (_mascot != null) _mascot.SetMood(MascotMood.Happy);
        }
    }
}
