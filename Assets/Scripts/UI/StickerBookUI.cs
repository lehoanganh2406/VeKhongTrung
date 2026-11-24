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

        public void Build(Transform parent)
        {
            _root = UIFactory.CreateRect(parent, "StickerBook");
            UIFactory.Stretch(_root);
            var sky = UIFactory.AddBackdrop(_root, Color.white);
            if (UIFactory.IsNew(sky)) sky.sprite = KidArt.Get("Sky");
            var stg = sky.GetComponent<ThemedGraphic>(); if (stg != null) stg.color = ThemeColor.None;
            UIHitTest.Register(_root);

            float icon = Mathf.Max(120f, UIMetrics.MinTouch);
            var title = KidUI.Title(_root, "TitleText", "Sổ sticker của bé", 72);
            UIFactory.TopStretch(title.rectTransform, -20, 100, icon + 40f);
            _info = UIFactory.CreateText(_root, "InfoText", "", 34, UITheme.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStretch(_info.rectTransform, -118, 50, icon + 40f);
            var close = KidUI.RoundButton(_root, "CloseButton", "close", KidPalette.TryAgain, icon, Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-24, -20), Vector2.one * icon);

            _scroll = ScrollArea.Create(_root, "StickerScroll");
            UIFactory.Stretch(_scroll.Viewport, new Vector2(30, 20), new Vector2(-30, -170));
            _scroll.ConfigureGrid(260f, 340f, 1.07f, 24f);
            _root.gameObject.SetActive(false);
        }

        public void Show()
        {
            foreach (var c in _cells) { c.SetParent(null, false); Destroy(c.gameObject); }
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
                // Thẻ trắng: sticker đã có = nét màu tươi + viền màu; chưa có = xám mờ + ổ khóa
                var color = KidPalette.Bright[i % 6];
                var rim = cellGo.transform.Find("Rim")?.GetComponent<Image>();
                if (rim != null) rim.color = have ? color : KidPalette.Locked;
                var img = cellGo.transform.Find("Img")?.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = IconFactory.FromStrokes("sticker_" + s.Id, s.Strokes, 0.09f);
                    img.color = have ? KidPalette.Darker(color, 0.9f) : new Color(0.72f, 0.75f, 0.8f, 0.45f);
                }
                var t = cellGo.transform.Find("Name")?.GetComponent<Text>();
                if (t != null) t.text = have ? s.Name : $"Cần {s.Required} sao";
                cellGo.transform.Find("Lock")?.gameObject.SetActive(!have);
                KidUI.PlayfulTilt(cellGo.transform, i);
                _cells.Add((RectTransform)cellGo.transform);
            }
            _info.text = $"Đã có {unlocked}/{all.Count} sticker   ·   Tổng sao: {stars}";
            UITween.StaggerIn(_cells.ConvertAll(c => (Transform)c));
            _root.gameObject.SetActive(true);
            _scroll.Rebuild();
            transform.SetAsLastSibling();
        }

        /// <summary>Bố cục ô sticker (prefab khuôn StickerCell).</summary>
        public static GameObject BuildCellTemplate(Transform parent)
        {
            var cell = UIFactory.CreateCard(parent, "StickerCell", KidPalette.Pink);
            cell.rectTransform.sizeDelta = new Vector2(300, 320);
            var img = UIFactory.CreateImage(cell.transform, "Img", Color.white, IconFactory.Get("star"));
            img.preserveAspect = true;
            var itg = img.GetComponent<ThemedGraphic>();
            if (itg != null) itg.color = ThemeColor.None;   // mờ đi khi sticker chưa mở (code đặt)
            UIFactory.Anchors(img.rectTransform, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 0.95f), Vector2.zero, Vector2.zero);
            var t = UIFactory.CreateText(cell.transform, "Name", "Sticker", 30, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Anchors(t.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.26f), Vector2.zero, Vector2.zero);
            var lk = UIFactory.CreateImage(cell.transform, "Lock", Color.white, KidArt.Get("LockBadge"));
            var ltg = lk.GetComponent<ThemedGraphic>(); if (ltg != null) ltg.color = ThemeColor.None;
            lk.preserveAspect = true;
            UIFactory.Anchors(lk.rectTransform, new Vector2(0.32f, 0.4f), new Vector2(0.68f, 0.8f), Vector2.zero, Vector2.zero);
            return cell.gameObject;
        }

        public void Hide() => _root.gameObject.SetActive(false);
        public bool Visible => _root != null && _root.gameObject.activeSelf;

    }
}
