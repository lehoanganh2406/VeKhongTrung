using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Menu chính kiểu "bầu trời bút màu" (bầu trời + mây là SkyBackdrop phía sau):
    /// - Logo nhiều màu; góc trên trái: avatar tròn + tên + số sao (mở Hồ sơ); góc trên phải: âm thanh + cài đặt
    ///   (cài đặt qua cổng phụ huynh — GameScene nối).
    /// - 4 chế độ lớn dạng HÒN ĐẢO NỔI có bong bóng biểu tượng trôi nhẹ: "Bé tập vẽ" TO NHẤT ở giữa phía trên;
    ///   "Vẽ tự do", "Thách đấu", "AR" ở hàng dưới. Mục phụ (Bộ sưu tập, AI đoán hình, Thoát) là nút tròn nhỏ góc dưới phải.
    /// - Bi Bút Chì đứng góc dưới trái với bong bóng thoại gợi ý.
    /// Các thẻ chuẩn (Entries) dựng sẵn trong Build → có trong prefab MainMenuScreen; lúc chạy GameScene chỉ gắn hành
    /// động (SetAction) và ẩn thẻ không dùng. [ExecuteAlways]: tự xếp lại khi đổi tỉ lệ khung hình (tắt Auto Layout để
    /// tự xếp tay trong Editor).
    /// </summary>
    [ExecuteAlways]
    public class MainMenuUI : MonoBehaviour
    {
        /// <summary>Thẻ chuẩn: id, tên object, nhãn (1–2 từ), biểu tượng, màu (KidPalette.Bright), chính/phụ.</summary>
        public static readonly (string id, string name, string label, string icon, int color, bool primary)[] Entries =
        {
            ("kid", "KidDraw", "Bé tập vẽ", "pencil", 0, true),
            ("free", "FreeDraw", "Vẽ tự do", "palette", 1, true),
            ("duel", "Duel", "Thách đấu", "duel", 4, true),
            ("ar", "ArExhibit", "AR", "ar", 5, true),
            ("collection", "Collection3D", "Bộ sưu tập", "cube", 2, false),
            ("ai_guess", "AiGuess", "AI đoán", "ai", 3, false),
            ("quit", "Quit", "Thoát", "close", 6, false),
        };

        static readonly string[] Tips =
        {
            "Chào bé! Hôm nay mình vẽ gì nhỉ?",
            "Chạm vào hòn đảo to để tập vẽ nhé!",
            "Vẽ đẹp sẽ nhận được sao vàng đó!",
            "Thử thách đấu với bạn xem ai vẽ nhanh hơn!",
        };

        [SerializeField] RectTransform _root, _grid;
        [SerializeField] DwellButton _soundBtn, _settingsBtn, _profileBtn;
        [SerializeField] Image _syncDot;
        [SerializeField] Text _syncText, _starsText;
        [SerializeField] MascotView _mascot;
        /// <summary>Bấm nút hồ sơ (avatar góc trên trái).</summary>
        public event Action ProfileClicked;
        [SerializeField] bool autoLayout = true;
        [SerializeField] List<DwellButton> _entries = new List<DwellButton>();
        readonly Dictionary<string, DwellButton> _byId = new Dictionary<string, DwellButton>();
        readonly Dictionary<DwellButton, bool> _isPrimary = new Dictionary<DwellButton, bool>();
        Vector2 _lastSize;
        int _tip;

        public void Build(Transform parent, Action onSettings)
        {
            _entries.Clear();
            _byId.Clear();
            _isPrimary.Clear();
            _root = UIFactory.CreateRect(parent, "MainMenu");
            UIFactory.Stretch(_root);

            var title = KidUI.RainbowTitle(_root, "TitleText", "Vẽ Cử Chỉ Tay", 110);
            float corner = UIMetrics.AtLeast(new Vector2(120, 120)).x * 2f + 80f;
            UIFactory.TopStretch(title.rectTransform, -18, 150, Mathf.Max(corner, 460f));

            float icon = UIMetrics.AtLeast(new Vector2(124, 124)).x;
            _settingsBtn = KidUI.RoundButton(_root, "SettingsButton", "gear", KidPalette.Purple, icon, onSettings);
            UIFactory.Place(_settingsBtn.Rect, new Vector2(1f, 1f), new Vector2(-24, -20), Vector2.one * icon);
            _soundBtn = KidUI.RoundButton(_root, "SoundButton", "sound_on", KidPalette.Blue, icon, ToggleSound);
            UIFactory.Place(_soundBtn.Rect, new Vector2(1f, 1f), new Vector2(-40 - icon, -20), Vector2.one * icon);

            BuildProfile(icon);
            RefreshSound();
            GameSettings.Changed -= RefreshSound;
            GameSettings.Changed += RefreshSound;

            _grid = UIFactory.CreateRect(_root, "ModeGrid");
            UIFactory.Anchors(_grid, Vector2.zero, Vector2.one, new Vector2(30, 20), new Vector2(-30, -190));
            foreach (var e in Entries)
            {
                var b = AddEntry(e.label, e.icon, KidPalette.Bright[e.color % KidPalette.Bright.Length], null, e.name, e.primary);
                _byId[e.id] = b;
            }

            _mascot = MascotView.Create(_root, "Mascot", 260f, MascotView.BubbleSide.TopRight, 360f);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 0f), new Vector2(40f, 24f), new Vector2(173f, 260f));
        }

        /// <summary>Góc trên trái: viên trắng có avatar tròn, tên bé và số sao.</summary>
        void BuildProfile(float icon)
        {
            var size = new Vector2(Mathf.Max(400f, icon * 3.2f), icon);
            _profileBtn = UIFactory.CreateIconButton(_root, "ProfileButton", "user", "Bé", size, () => ProfileClicked?.Invoke());
            UIFactory.Place(_profileBtn.Rect, new Vector2(0f, 1f), new Vector2(24, -20), size);
            if (UIFactory.IsNew(_profileBtn))
            {
                _profileBtn.NormalColor = Color.white;
                _profileBtn.ContrastIcon = false;   // avatar là ảnh màu
                // Vòng tròn avatar (con mới thêm → đặt trước biểu tượng của khuôn; KHÔNG đổi cha con của prefab khuôn)
                var ring = UIFactory.CreateImage(_profileBtn.transform, "AvatarCircle", KidPalette.Orange, KidArt.Get("CandyCircle"));
                ring.preserveAspect = true;
                ring.transform.SetSiblingIndex(0);
                float d = icon - 12f;
                UIFactory.Layout(ring.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, KidArt.CandyLip * 0.3f), Vector2.one * d);
                var irt = _profileBtn.Icon.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = new Vector2(8f + d * 0.5f, KidArt.CandyLip * 0.3f + d * 0.04f);
                irt.sizeDelta = Vector2.one * d * 0.72f;
                var lrt = _profileBtn.Label.rectTransform;
                lrt.anchorMin = new Vector2(0f, 0.45f); lrt.anchorMax = new Vector2(1f, 1f);
                lrt.offsetMin = new Vector2(icon + 6f, 0f); lrt.offsetMax = new Vector2(-16f, -8f);
                _profileBtn.Label.alignment = TextAnchor.MiddleLeft;
                _profileBtn.Label.fontSize = UITheme.ScaleFontSize(36);
                _profileBtn.Label.resizeTextMaxSize = _profileBtn.Label.fontSize;
                var ltg = _profileBtn.Label.GetComponent<ThemedGraphic>();
                if (ltg != null) { ltg.fontSize = ThemeFontSize.Custom; ltg.baseSize = 36; }
            }
            var star = UIFactory.CreateImage(_profileBtn.transform, "StarIcon", Color.white, KidArt.Get("StarGold"));
            if (UIFactory.IsNew(star))
            {
                star.preserveAspect = true;
                var tg = star.GetComponent<ThemedGraphic>(); if (tg != null) tg.color = ThemeColor.None;
                UIFactory.Layout(star.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(icon + 4f, KidArt.CandyLip + 6f), new Vector2(40f, 40f));
            }
            _starsText = UIFactory.CreateText(_profileBtn.transform, "StarsText", "0", 30, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Layout(_starsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(icon + 50f, KidArt.CandyLip + 4f), new Vector2(-(icon + 70f), 44f));
            // Huy hiệu đồng bộ (chấm + chữ nhỏ dưới viên hồ sơ)
            _syncDot = UIFactory.CreateImage(_root, "SyncDot", new Color(0.7f, 0.7f, 0.75f), RenderUtil.Circle);
            UIFactory.Place(_syncDot.rectTransform, new Vector2(0f, 1f), new Vector2(36, -34 - icon), new Vector2(22, 22));
            var dtg = _syncDot.GetComponent<ThemedGraphic>(); if (dtg != null) dtg.color = ThemeColor.None;
            _syncText = UIFactory.CreateText(_root, "SyncText", "", 26, UITheme.TextDim, TextAnchor.MiddleLeft);
            UIFactory.Place(_syncText.rectTransform, new Vector2(0f, 1f), new Vector2(66, -26 - icon), new Vector2(420, 40));
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        /// <summary>Thêm một chế độ chơi (hoặc dùng lại cái cùng tên đã có trong scene). primary = hòn đảo lớn.</summary>
        /// <param name="objectName">Tên object trong Hierarchy (tiếng Anh); bỏ trống = theo label.</param>
        public DwellButton AddEntry(string label, string icon, Color color, Action onClick, string objectName = null, bool primary = false)
        {
            string goName = "Mode_" + (objectName ?? UIFactory.SafeName(label));
            var b = UIFactory.CreateIconButton(_grid, goName, icon, label, new Vector2(300, 300), onClick);
            if (UIFactory.IsNew(b))
            {
                if (primary) StyleIsland(b, color);
                else StyleSmall(b, color);
            }
            _isPrimary[b] = primary || b.transform.Find("Island") != null;
            if (!_entries.Contains(b)) _entries.Add(b);
            _lastSize = Vector2.zero;
            return b;
        }

        /// <summary>
        /// Hòn đảo nổi: nền nút trong suốt (vẫn nhận chạm), đảo cỏ ở dưới, bong bóng kẹo tròn màu chế độ chứa biểu tượng
        /// lơ lửng phía trên, nhãn chữ mực trên viên trắng. Toàn bộ phóng to 1.05 khi trỏ vào.
        /// </summary>
        static void StyleIsland(DwellButton b, Color color)
        {
            b.TintBackground = false;
            b.AutoContrast = false;
            b.HoverScale = 1.06f;
            b.Background.sprite = RenderUtil.White;
            b.Background.type = Image.Type.Simple;
            b.Background.color = new Color(1f, 1f, 1f, 0f);
            var island = UIFactory.CreateImage(b.transform, "Island", Color.white, KidArt.Get("Island"));
            island.preserveAspect = true;
            island.transform.SetSiblingIndex(0);
            UIFactory.Anchors(island.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.42f), Vector2.zero, Vector2.zero);
            var tgI = island.GetComponent<ThemedGraphic>(); if (tgI != null) tgI.color = ThemeColor.None;
            var bubble = UIFactory.CreateImage(b.transform, "Bubble", color, KidArt.Get("CandyCircle"));
            bubble.preserveAspect = true;
            bubble.transform.SetSiblingIndex(1);
            UIFactory.Anchors(bubble.rectTransform, new Vector2(0.18f, 0.3f), new Vector2(0.82f, 0.98f), Vector2.zero, Vector2.zero);
            var tgB = bubble.GetComponent<ThemedGraphic>(); if (tgB != null) tgB.color = UITheme.RoleOf(color);
            // Biểu tượng + nhãn là con của prefab khuôn → chỉ đặt anchor (không đổi cha): biểu tượng giữa bong bóng
            var irt = b.Icon.rectTransform;
            irt.anchorMin = new Vector2(0.33f, 0.47f); irt.anchorMax = new Vector2(0.67f, 0.86f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            b.Icon.color = Color.white;
            var pill = UIFactory.CreateImage(b.transform, "LabelPill", Color.white, KidArt.Get("PillOutlined"));
            pill.type = Image.Type.Sliced;
            var tgP = pill.GetComponent<ThemedGraphic>(); if (tgP != null) tgP.color = ThemeColor.None;
            UIFactory.Anchors(pill.rectTransform, new Vector2(0.1f, 0.02f), new Vector2(0.9f, 0.2f), Vector2.zero, Vector2.zero);
            pill.transform.SetSiblingIndex(2);
            var lrt = b.Label.rectTransform;
            lrt.anchorMin = new Vector2(0.1f, 0.02f); lrt.anchorMax = new Vector2(0.9f, 0.2f);
            lrt.offsetMin = new Vector2(12, 6); lrt.offsetMax = new Vector2(-12, -4);
            b.Label.color = KidPalette.Ink;
            b.Label.fontSize = UITheme.ScaleFontSize(44);
            b.Label.resizeTextMaxSize = b.Label.fontSize;
            var o = b.Label.GetComponent<Outline>(); if (o != null) o.enabled = false;
            var tg = b.Label.GetComponent<ThemedGraphic>();
            if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = 44; tg.color = ThemeColor.Text; }
        }

        /// <summary>Mục phụ: nút tròn kẹo nhỏ + chữ mực bên dưới.</summary>
        static void StyleSmall(DwellButton b, Color color)
        {
            b.Background.sprite = KidArt.Get("CandyCircle");
            b.Background.type = Image.Type.Simple;
            b.Background.preserveAspect = true;
            b.NormalColor = color;
            b.HoverScale = 1.08f;
            var irt = b.Icon.rectTransform;
            irt.anchorMin = new Vector2(0.22f, 0.3f); irt.anchorMax = new Vector2(0.78f, 0.82f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            var lrt = b.Label.rectTransform;
            lrt.anchorMin = new Vector2(-0.4f, -0.42f); lrt.anchorMax = new Vector2(1.4f, -0.02f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            b.Label.fontSize = UITheme.ScaleFontSize(30);
            b.Label.resizeTextMaxSize = b.Label.fontSize;
            var tg = b.Label.GetComponent<ThemedGraphic>();
            if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = 30; }
        }

        /// <summary>Gắn hành động cho thẻ chuẩn (id trong Entries).</summary>
        public void SetAction(string id, Action onClick)
        {
            if (_byId.TryGetValue(id, out var b)) b.SetOnClick(onClick);
        }

        public DwellButton Entry(string id) => _byId.TryGetValue(id, out var b) ? b : null;

        public void SetEntryVisible(string id, bool v) => SetEntryVisible(Entry(id), v);

        /// <summary>Ẩn/hiện một thẻ (ví dụ "AR" khi thiết bị không hỗ trợ AR).</summary>
        public void SetEntryVisible(DwellButton b, bool v)
        {
            if (b == null) return;
            b.gameObject.SetActive(v);
            if (v && !_entries.Contains(b)) _entries.Add(b);
            if (!v) _entries.Remove(b);
            _lastSize = Vector2.zero;
        }

        bool Primary(DwellButton b) => _isPrimary.TryGetValue(b, out var p) ? p : b.transform.Find("Island") != null;

        void Update()
        {
            if (_grid == null || !autoLayout) return;
            var size = _grid.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _entries.RemoveAll(e => e == null);
            _lastSize = size;
            var big = _entries.FindAll(e => e.gameObject.activeSelf && Primary(e));
            var small = _entries.FindAll(e => e.gameObject.activeSelf && !Primary(e));
            LayoutIslands(big, size);
            LayoutSmall(small, size);
        }

        /// <summary>
        /// Đảo đầu tiên (Bé tập vẽ) to nhất ở giữa phía trên; các đảo còn lại xếp một hàng phía dưới, căn giữa.
        /// Kích thước theo chỗ trống (chừa góc dưới trái cho Bi, góc dưới phải cho mục phụ).
        /// </summary>
        void LayoutIslands(List<DwellButton> islands, Vector2 size)
        {
            if (islands.Count == 0) return;
            int rest = islands.Count - 1;
            // Hàng dưới nằm giữa cột Bi + bong bóng (trái) và cột nút phụ (phải)
            float leftReserve = Mathf.Min(420f, size.x * 0.24f);
            float rightReserve = Mathf.Max(110f, UIMetrics.MinTouch) + 50f;
            float rowW = size.x - leftReserve - rightReserve;
            float gap = 30f;
            float small = Mathf.Min((rowW - gap * Mathf.Max(0, rest - 1)) / Mathf.Max(1, rest), size.y * 0.46f);
            float bigH = Mathf.Min(size.y - small - 10f, small * 1.45f);
            small = Mathf.Max(small, UIMetrics.MinTouch * 1.6f);
            Set(islands[0], new Vector2(size.x * 0.5f, -bigH * 0.5f), new Vector2(bigH, bigH));
            float total = rest * small + (rest - 1) * gap;
            for (int i = 0; i < rest; i++)
            {
                float x = leftReserve + (rowW - total) * 0.5f + i * (small + gap) + small * 0.5f;
                // hàng dưới hơi lượn: hai đảo ngoài thấp hơn đảo giữa một chút
                float wave = rest >= 3 && (i == 0 || i == rest - 1) ? small * 0.08f : 0f;
                Set(islands[i + 1], new Vector2(x, -size.y + small * 0.5f + 6f - wave), new Vector2(small, small));
            }
        }

        /// <summary>Mục phụ: nút tròn nhỏ xếp ngang ở góc dưới phải (chữ bên dưới).</summary>
        void LayoutSmall(List<DwellButton> items, Vector2 size)
        {
            float d = Mathf.Max(110f, UIMetrics.MinTouch);
            float gap = 46f;
            for (int i = 0; i < items.Count; i++)
            {
                int k = items.Count - 1 - i;
                // cột dọc ở mép phải nếu hàng dưới không đủ chỗ
                Set(items[i], new Vector2(size.x - d * 0.5f - 10f, -size.y + d * 0.5f + 46f + k * (d + gap)), new Vector2(d, d));
            }
        }

        static void Set(DwellButton b, Vector2 center, Vector2 s)
        {
            var rt = b.Rect;
            var tl = new Vector2(0f, 1f);
            if (rt.anchorMin != tl || rt.anchorMax != tl) rt.anchorMin = rt.anchorMax = tl;
            if (rt.pivot != new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
            if (rt.anchoredPosition != center) rt.anchoredPosition = center;
            if (rt.sizeDelta != s) rt.sizeDelta = s;
        }

        /// <summary>Xếp lại ngay (trình sinh scene gọi trước khi lưu prefab).</summary>
        public void ForceLayout()
        {
            _lastSize = Vector2.zero;
            Update();
        }

        /// <summary>Avatar + tên trên nút hồ sơ (vòng tròn avatar mang màu riêng của avatar).</summary>
        public void SetProfile(Sprite avatar, Color background, string name)
        {
            if (_profileBtn == null) return;
            if (_profileBtn.Icon != null && avatar != null) _profileBtn.Icon.sprite = avatar;
            var ring = _profileBtn.transform.Find("AvatarCircle")?.GetComponent<Image>();
            if (ring != null) ring.color = background;
            _profileBtn.SetLabel(string.IsNullOrEmpty(name) ? "Bé" : name);
        }

        /// <summary>Tổng số sao của bé (dưới tên).</summary>
        public void SetStars(int stars)
        {
            if (_starsText != null) _starsText.text = stars.ToString();
        }

        public void SetSync(string text, Color color)
        {
            if (_syncText != null) _syncText.text = text;
            if (_syncDot != null) _syncDot.color = color;
        }

        void ToggleSound()
        {
            GameSettings.Current.soundOn = !GameSettings.Current.soundOn;
            GameSettings.Current.Save();
        }

        void RefreshSound()
        {
            if (_soundBtn != null) UIFactory.SetIcon(_soundBtn, GameSettings.Current.soundOn ? "sound_on" : "sound_off");
        }

        public void SetVisible(bool v)
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(v);
            if (!v) return;
            _lastSize = Vector2.zero;
            if (was) return;
            // Vào menu: trượt + mờ vào, các đảo bật ra lần lượt, bong bóng trôi nhẹ, Bi chào
            UITween.SlideFadeIn(_root, new Vector2(-120f, 0f));
            Update();
            var items = new List<Transform>();
            foreach (var e in _entries) if (e != null && e.gameObject.activeSelf) items.Add(e.transform);
            UITween.StaggerIn(items, 0.05f);
            int k = 0;
            foreach (var e in _entries)
            {
                var bubble = e != null ? e.transform.Find("Bubble") as RectTransform : null;
                if (bubble != null) UITween.Float(bubble, 10f, 2.6f, (k++ * 0.31f) % 1f, Vector2.zero);
            }
            if (_mascot != null)
            {
                _mascot.SetMood(MascotMood.Happy);
                _mascot.Say(Tips[_tip++ % Tips.Length]);
            }
            RefreshStars();
        }

        void RefreshStars()
        {
            int total = 0;
            foreach (var t in Levels.LevelRepository.Themes) total += Levels.ProgressData.ThemeStars(t);
            SetStars(total);
        }
    }
}
