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
        [SerializeField] RectTransform _root;
        [SerializeField] ScrollArea _scroll;
        [SerializeField] Text _info;
        readonly List<RectTransform> _cells = new List<RectTransform>();
        Vector2 _lastSize;

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "StickerBook");
            UIFactory.Stretch(_root);
            UIFactory.AddBackground(_root.gameObject, new Color(0.06f, 0.08f, 0.16f, 0.96f));
            UIHitTest.Register(_root);

            var title = UIFactory.CreateText(_root, "Title", "SỔ STICKER CỦA BÉ", 60, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1100, 90));
            _info = UIFactory.CreateText(_root, "Info", "", 32, Color.white);
            UIFactory.Place(_info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -115), new Vector2(1100, 50));
            float icon = Mathf.Max(100f, UIMetrics.MinTouch);
            var close = UIFactory.CreateIconButton(_root, "Close", "close", "", Vector2.one * icon, Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-20, -20), close.Rect.sizeDelta);

            _scroll = ScrollArea.Create(_root, "Grid");
            UIFactory.Stretch(_scroll.Viewport, new Vector2(30, 20), new Vector2(-30, -170));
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
                // Ô sticker sinh lúc chạy từ prefab khuôn StickerCell; code chỉ điền dữ liệu
                var cellGo = UIFactory.FromTemplate(UITemplateLibrary.StickerCell, _scroll.Content, "Sticker" + i, BuildCellTemplate);
                var cell = cellGo.GetComponent<Image>();
                if (cell != null) cell.color = have ? UITheme.Bright[i % UITheme.Bright.Length] : new Color(1, 1, 1, 0.08f);
                var img = cellGo.transform.Find("Img")?.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = IconFactory.FromStrokes("sticker_" + s.Id, s.Strokes, 0.08f);
                    img.color = have ? Color.white : new Color(1, 1, 1, 0.15f);
                }
                var t = cellGo.transform.Find("Name")?.GetComponent<Text>();
                if (t != null) t.text = have ? s.Name : $"Cần {s.Required} sao";
                cellGo.transform.Find("Lock")?.gameObject.SetActive(!have);
                _cells.Add((RectTransform)cellGo.transform);
            }
            _info.text = $"Đã có {unlocked}/{all.Count} sticker   ·   Tổng sao: {stars}";
            _lastSize = Vector2.zero;
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        /// <summary>Bố cục ô sticker (prefab khuôn StickerCell).</summary>
        public static GameObject BuildCellTemplate(Transform parent)
        {
            var cell = UIFactory.CreateRoundedPanel(parent, "StickerCell", UITheme.Bright[0]);
            var ctg = cell.GetComponent<ThemedGraphic>();
            if (ctg != null) ctg.color = ThemeColor.None;
            cell.rectTransform.sizeDelta = new Vector2(300, 320);
            var img = UIFactory.CreateImage(cell.transform, "Img", Color.white, IconFactory.Get("star"));
            img.preserveAspect = true;
            var itg = img.GetComponent<ThemedGraphic>();
            if (itg != null) itg.color = ThemeColor.None;   // mờ đi khi sticker chưa mở (code đặt)
            UIFactory.Anchors(img.rectTransform, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 0.95f), Vector2.zero, Vector2.zero);
            var t = UIFactory.CreateText(cell.transform, "Name", "Sticker", 28, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Anchors(t.rectTransform, Vector2.zero, new Vector2(1f, 0.25f), Vector2.zero, Vector2.zero);
            var lk = UIFactory.CreateImage(cell.transform, "Lock", Color.white, IconFactory.Get("lock"));
            lk.preserveAspect = true;
            UIFactory.Anchors(lk.rectTransform, new Vector2(0.32f, 0.4f), new Vector2(0.68f, 0.8f), Vector2.zero, Vector2.zero);
            return cell.gameObject;
        }

        public void Hide() => _root.gameObject.SetActive(false);
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        void Update()
        {
            if (_scroll == null) return;
            var size = _scroll.Viewport.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _lastSize = size;
            _scroll.LayoutGrid(_cells, new Vector2(300, 320), 24f);
        }
    }
}
