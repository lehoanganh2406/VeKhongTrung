using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;
using VeCuChiTay.Play;

namespace VeCuChiTay.UI
{
    /// <summary>Sổ sticker: lưới các con vật; đã mở = hình màu, chưa mở = ổ khóa + số sao cần.</summary>
    public class StickerBookUI : MonoBehaviour
    {
        RectTransform _root;
        ScrollArea _scroll;
        Text _info;
        readonly List<RectTransform> _cells = new List<RectTransform>();
        Vector2 _lastSize;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "StickerBook");
            UIFactory.Stretch(_root);
            var bg = _root.gameObject.AddComponent<Image>();
            bg.sprite = RenderUtil.White;
            bg.color = new Color(0.06f, 0.08f, 0.16f, 0.96f);
            UIHitTest.Register(_root);

            var title = UIFactory.CreateText(_root, "Title", "SỔ STICKER CỦA BÉ", 60, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1100, 90));
            _info = UIFactory.CreateText(_root, "Info", "", 32, Color.white);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -115), new Vector2(1100, 50));
            float icon = Mathf.Max(100f, UIMetrics.MinTouch);
            var close = UIFactory.CreateIconButton(_root, "Close", "close", "", Vector2.one * icon, Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-20, -20), close.Rect.sizeDelta);

            _scroll = ScrollArea.Create(_root, "Grid");
            UIFactory.Stretch(_scroll.Viewport);
            _scroll.Viewport.offsetMin = new Vector2(30, 20);
            _scroll.Viewport.offsetMax = new Vector2(-30, -170);
            _root.gameObject.SetActive(false);
        }

        public void Show()
        {
            foreach (var c in _cells) Destroy(c.gameObject);
            _cells.Clear();
            int stars = ProgressData.TotalStars(LevelRepository.Themes);
            var all = Stickers.All();
            int unlocked = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                bool have = ProgressData.HasSticker(s.Id) || stars >= s.Required;
                if (have) unlocked++;
                var cell = UIFactory.CreateRoundedPanel(_scroll.Content, "Sticker" + i,
                    have ? UITheme.Bright[i % UITheme.Bright.Length] : new Color(1, 1, 1, 0.08f));
                var img = UIFactory.CreateImage(cell.transform, "Img", have ? Color.white : new Color(1, 1, 1, 0.15f),
                    IconFactory.FromStrokes("sticker_" + s.Id, s.Strokes, 0.08f));
                img.preserveAspect = true;
                img.rectTransform.anchorMin = new Vector2(0.1f, 0.25f);
                img.rectTransform.anchorMax = new Vector2(0.9f, 0.95f);
                img.rectTransform.offsetMin = img.rectTransform.offsetMax = Vector2.zero;
                var t = UIFactory.CreateText(cell.transform, "Name", have ? s.Name : $"Cần {s.Required} sao", 28, Color.white,
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                t.rectTransform.anchorMin = Vector2.zero;
                t.rectTransform.anchorMax = new Vector2(1f, 0.25f);
                t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
                if (!have)
                {
                    var lk = UIFactory.CreateImage(cell.transform, "Lock", Color.white, IconFactory.Get("lock"));
                    lk.preserveAspect = true;
                    lk.rectTransform.anchorMin = new Vector2(0.32f, 0.4f);
                    lk.rectTransform.anchorMax = new Vector2(0.68f, 0.8f);
                    lk.rectTransform.offsetMin = lk.rectTransform.offsetMax = Vector2.zero;
                }
                _cells.Add(cell.rectTransform);
            }
            _info.text = $"Đã có {unlocked}/{all.Count} sticker   ·   Tổng sao: {stars}";
            _lastSize = Vector2.zero;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
        }

        public void Hide() => _root.gameObject.SetActive(false);
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        void Update()
        {
            var size = _scroll.Viewport.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _lastSize = size;
            _scroll.LayoutGrid(_cells, new Vector2(300, 320), 24f);
        }
    }
}
