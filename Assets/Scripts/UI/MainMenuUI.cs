using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Menu chính kiểu "bầu trời bút màu" (bầu trời + mây là SkyBackdrop phía sau):
    /// - Dải trên: viên hồ sơ (avatar + tên + sao) · logo nhiều màu · âm thanh + cài đặt.
    /// - Giữa: các chế độ dạng HÒN ĐẢO NỔI (bong bóng kẹo màu chứa biểu tượng trôi nhẹ trên đảo cỏ + viên nhãn trắng).
    ///   Màn rộng: một hàng hình vòm — "Bé tập vẽ" TO NHẤT ở giữa, cao nhất; Vẽ tự do, Kiểm tra bên trái; Thách đấu, AR bên
    ///   phải, thấp dần ra hai mép. Màn vuông hơn (iPad): "Bé tập vẽ" giữa phía trên, các đảo còn lại một hàng bên dưới.
    /// - Dải dưới: Bi Bút Chì + bong bóng gợi ý bên trái; mục phụ là nút tròn nhỏ có chữ bên dưới (Bộ sưu tập, AI đoán,
    ///   Thoát) xếp ngang bên phải.
    /// Các thẻ chuẩn (Entries) dựng sẵn trong Build → có trong prefab MainMenuScreen; lúc chạy GameScene chỉ gắn hành
    /// động (SetAction) và ẩn thẻ không dùng (AR khi máy không hỗ trợ → lưới tự xếp lại). [ExecuteAlways]: tự xếp lại khi
    /// đổi tỉ lệ khung hình (tắt Auto Layout để tự xếp tay trong Editor).
    /// </summary>
    [ExecuteAlways]
    public class MainMenuUI : MonoBehaviour
    {
        /// <summary>Thẻ chuẩn: id, tên object, nhãn (1–2 từ), biểu tượng, màu (KidPalette.Bright), chính/phụ.</summary>
        public static readonly (string id, string name, string label, string icon, int color, bool primary)[] Entries =
        {
            ("kid", "KidDraw", "Bé tập vẽ", "pencil", 0, true),
            ("free", "FreeDraw", "Vẽ tự do", "palette", 1, true),
            ("quiz", "Quiz", "Kiểm tra", "quiz", 2, true),
            ("duel", "Duel", "Thách đấu", "duel", 4, true),
            ("ar", "ArExhibit", "AR", "ar", 5, true),
            ("collection", "Collection3D", "Bộ sưu tập", "cube", 3, false),
            ("ai_guess", "AiGuess", "AI đoán", "ai", 1, false),
            ("quit", "Quit", "Thoát", "close", 6, false),
        };

        static readonly string[] Tips =
        {
            "Chào bé! Hôm nay mình vẽ gì nhỉ?",
            "Chạm vào hòn đảo to để tập vẽ nhé!",
            "Vào \"Kiểm tra\" để ôn lại những gì đã học!",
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
        float _lastReserve;
        int _tip;

        public void Build(Transform parent, Action onSettings)
        {
            _entries.Clear();
            _byId.Clear();
            _isPrimary.Clear();
            _root = UIFactory.CreateRect(parent, "MainMenu");
            UIFactory.Stretch(_root);

            var title = KidUI.RainbowTitle(_root, "TitleText", "Lớp Vẽ Của Bé", 110);
            float corner = UIMetrics.AtLeast(new Vector2(120, 120)).x * 2f + 80f;
            UIFactory.TopStretch(title.rectTransform, -18, 150, Mathf.Max(corner, 460f));

            float icon = UIMetrics.AtLeast(new Vector2(124, 124)).x;
            _settingsBtn = KidUI.RoundButton(_root, "SettingsButton", "gear", KidPalette.Purple, icon, onSettings);
            UIFactory.Place(_settingsBtn.Rect, new Vector2(1f, 1f), new Vector2(-24, -20), Vector2.one * icon);
            _soundBtn = KidUI.RoundButton(_root, "SoundButton", "sound_on", KidPalette.Blue, icon, null);
            SoundToggle.Attach(_soundBtn);
            UIFactory.Place(_soundBtn.Rect, new Vector2(1f, 1f), new Vector2(-40 - icon, -20), Vector2.one * icon);

            BuildProfile(icon);

            _grid = UIFactory.CreateRect(_root, "ModeGrid");
            UIFactory.Anchors(_grid, Vector2.zero, Vector2.one, new Vector2(30, 20), new Vector2(-30, -190));
            foreach (var e in Entries)
            {
                var b = AddEntry(e.label, e.icon, KidPalette.Bright[e.color % KidPalette.Bright.Length], null, e.name, e.primary);
                _byId[e.id] = b;
            }

            _mascot = MascotView.Create(_root, "Mascot", MascotHeight, MascotView.BubbleSide.Right, 460f);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 0f), new Vector2(34f, 18f), new Vector2(MascotHeight * 2f / 3f, MascotHeight));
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
                UIFactory.Untheme(star);
                UIFactory.Layout(star.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(icon + 4f, KidArt.CandyLip + 6f), new Vector2(40f, 40f));
            }
            _starsText = UIFactory.CreateText(_profileBtn.transform, "StarsText", "0", 30, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Layout(_starsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(icon + 50f, KidArt.CandyLip + 4f), new Vector2(-(icon + 70f), 44f));
            // Huy hiệu đồng bộ (chấm + chữ nhỏ dưới viên hồ sơ)
            _syncDot = UIFactory.CreateImage(_root, "SyncDot", new Color(0.7f, 0.7f, 0.75f), RenderUtil.Circle);
            UIFactory.Place(_syncDot.rectTransform, new Vector2(0f, 1f), new Vector2(36, -34 - icon), new Vector2(22, 22));
            UIFactory.Untheme(_syncDot);
            _syncText = UIFactory.CreateText(_root, "SyncText", "", 26, UITheme.TextDim, TextAnchor.MiddleLeft);
            UIFactory.Place(_syncText.rectTransform, new Vector2(0f, 1f), new Vector2(66, -26 - icon), new Vector2(420, 40));
        }

        /// <summary>Chiều cao Bi ở dải dưới (cũng là chiều cao dải dưới).</summary>
        const float MascotHeight = 180f;

        /// <summary>Thêm một chế độ chơi (hoặc dùng lại cái cùng tên đã có trong scene). primary = thẻ lớn/vừa.</summary>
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
        /// lơ lửng phía trên, nhãn chữ mực trên viên trắng. Toàn bộ phóng to nhẹ khi trỏ vào.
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
            island.raycastTarget = false;
            island.transform.SetSiblingIndex(0);
            UIFactory.Anchors(island.rectTransform, new Vector2(0.02f, 0.1f), new Vector2(0.98f, 0.46f), Vector2.zero, Vector2.zero);
            UIFactory.Untheme(island);
            var bubble = UIFactory.CreateImage(b.transform, "Bubble", color, KidArt.Get("CandyCircle"));
            bubble.preserveAspect = true;
            bubble.raycastTarget = false;
            bubble.transform.SetSiblingIndex(1);
            UIFactory.Anchors(bubble.rectTransform, new Vector2(0.17f, 0.33f), new Vector2(0.83f, 0.99f), Vector2.zero, Vector2.zero);
            var tgB = bubble.GetComponent<ThemedGraphic>(); if (tgB != null) tgB.color = UITheme.RoleOf(color);
            // Biểu tượng + nhãn là con của prefab khuôn → chỉ đặt anchor (không đổi cha): biểu tượng giữa bong bóng
            var irt = b.Icon.rectTransform;
            irt.anchorMin = new Vector2(0.33f, 0.5f); irt.anchorMax = new Vector2(0.67f, 0.87f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            b.Icon.preserveAspect = true;
            b.Icon.color = Color.white;
            var pill = UIFactory.CreateImage(b.transform, "LabelPill", Color.white, KidArt.Get("PillOutlined"));
            pill.type = Image.Type.Sliced;
            pill.raycastTarget = false;
            UIFactory.Untheme(pill);
            UIFactory.Anchors(pill.rectTransform, new Vector2(0.06f, 0f), new Vector2(0.94f, 0.17f), Vector2.zero, Vector2.zero);
            pill.transform.SetSiblingIndex(2);
            var lrt = b.Label.rectTransform;
            lrt.anchorMin = new Vector2(0.06f, 0f); lrt.anchorMax = new Vector2(0.94f, 0.17f);
            lrt.offsetMin = new Vector2(12, 6); lrt.offsetMax = new Vector2(-12, -4);
            b.Label.color = KidPalette.Ink;
            b.Label.fontSize = UITheme.ScaleFontSize(46);
            b.Label.resizeTextMaxSize = b.Label.fontSize;
            var o = b.Label.GetComponent<Outline>(); if (o != null) o.enabled = false;
            var tg = b.Label.GetComponent<ThemedGraphic>();
            if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = 46; tg.color = ThemeColor.Text; }
        }

        /// <summary>Mục phụ: nút tròn kẹo nhỏ + chữ mực trên viên trắng nhỏ ngay bên dưới (không đè lên nhau).</summary>
        static void StyleSmall(DwellButton b, Color color)
        {
            b.Background.sprite = KidArt.Get("CandyCircle");
            b.Background.type = Image.Type.Simple;
            b.Background.preserveAspect = true;
            b.NormalColor = color;
            b.HoverScale = 1.08f;
            b.AutoContrast = false;   // chữ nằm DƯỚI nút (trên nền trời) → luôn chữ mực, biểu tượng trắng
            b.Icon.color = Color.white;
            var irt = b.Icon.rectTransform;
            irt.anchorMin = new Vector2(0.24f, 0.3f); irt.anchorMax = new Vector2(0.76f, 0.82f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            b.Icon.preserveAspect = true;
            var lrt = b.Label.rectTransform;
            lrt.anchorMin = new Vector2(-0.3f, -0.4f); lrt.anchorMax = new Vector2(1.3f, -0.04f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            b.Label.color = KidPalette.Ink;
            var o = b.Label.GetComponent<Outline>(); if (o != null) o.enabled = false;
            b.Label.fontSize = UITheme.ScaleFontSize(30);
            b.Label.resizeTextMaxSize = b.Label.fontSize;
            var tg = b.Label.GetComponent<ThemedGraphic>();
            if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = 30; tg.color = ThemeColor.Text; }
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
            float reserve = CameraPreviewUI.BottomRightReserve;
            if ((size == _lastSize && Mathf.Approximately(reserve, _lastReserve)) || size.x < 10) return;
            _lastReserve = reserve;
            _entries.RemoveAll(e => e == null);
            _lastSize = size;
            var cards = _entries.FindAll(e => e.gameObject.activeSelf && Primary(e));
            var small = _entries.FindAll(e => e.gameObject.activeSelf && !Primary(e));
            LayoutHome(cards, small, size, reserve);
        }

        /// <summary>
        /// Bố cục: dải dưới cao MascotHeight (Bi + bong bóng trái, nút tròn mục phụ phải); phần trên dành cho các đảo.
        /// - Màn rộng (chỗ trống rộng ≥ 2.3 lần cao): MỘT HÀNG hình vòm — đảo đầu (Bé tập vẽ) to nhất ở giữa sát trên; các
        ///   đảo còn lại chia đều hai bên, càng ra mép càng thấp (vòm).
        /// - Màn vuông hơn: đảo đầu giữa phía trên, các đảo còn lại một hàng căn giữa bên dưới.
        /// Đảo là ô vuông (rộng = cao); cỡ tính theo chỗ trống để không đảo nào chạm nhau / chạm dải dưới.
        /// Khung camera góc dưới phải (CameraPreviewUI.BottomRightReserve) → nút mục phụ dồn sang trái ngay sau Bi (ẩn bong bóng).
        /// </summary>
        void LayoutHome(List<DwellButton> islands, List<DwellButton> small, Vector2 size, float reserve)
        {
            float d = Mathf.Max(100f, UIMetrics.MinTouch);       // nút tròn mục phụ
            float rowH = Mathf.Max(MascotHeight, d + 50f);        // dải dưới (nút + chữ bên dưới)
            float gap = 56f;                                      // thoáng giữa các đảo (không trải kín màn hình)
            float mainH = size.y - rowH - 16f;
            if (islands.Count > 0)
            {
                int rest = islands.Count - 1;
                const float bigK = 1.4f;                          // đảo lớn = 1.4 × đảo nhỏ
                // Một hàng: 2 nửa hai bên đảo lớn
                float sRow = (size.x - gap * rest) / (rest + bigK);
                sRow = Mathf.Min(sRow, mainH / bigK);
                // Hai hàng: đảo lớn trên, hàng dưới các đảo nhỏ
                float sTwo = rest > 0 ? Mathf.Min((size.x - gap * (rest - 1)) / rest, mainH / (1f + bigK * 0.92f)) : mainH / bigK;
                bool oneRow = rest == 0 || sRow >= sTwo * 0.95f;
                if (oneRow)
                {
                    float s = Mathf.Min(sRow, 340f), big = s * bigK;
                    int left = Mathf.CeilToInt(rest / 2f), right = rest - left;
                    float total = big + rest * s + rest * gap;
                    float x = (size.x - total) * 0.5f;
                    float drop = Mathf.Max(0f, mainH - big);      // đảo lớn sát trên, đảo nhỏ trải xuống tới đáy vùng giữa
                    var order = new List<DwellButton>();
                    for (int i = 0; i < left; i++) order.Add(islands[1 + i]);
                    order.Add(islands[0]);
                    for (int i = 0; i < right; i++) order.Add(islands[1 + left + i]);
                    int mid = left;
                    for (int i = 0; i < order.Count; i++)
                    {
                        bool isBig = i == mid;
                        float w = isBig ? big : s;
                        // Vòm: đảo cạnh đảo lớn thấp hơn một nửa phần dư, đảo ngoài cùng sát đáy
                        int far = Mathf.Abs(i - mid);
                        int maxFar = Mathf.Max(left, right);
                        float bottom = isBig ? big : mainH - (maxFar > 1 ? (maxFar - far) / (float)(maxFar) * Mathf.Min(drop, s * 0.35f) : 0f);
                        float cy = isBig ? -big * 0.5f : -(bottom - s * 0.5f);
                        Set(order[i], new Vector2(x + w * 0.5f, cy), new Vector2(w, w));
                        x += w + gap;
                    }
                }
                else
                {
                    float s = Mathf.Min(sTwo, 380f), big = Mathf.Min(s * bigK, mainH - s - 10f);
                    Set(islands[0], new Vector2(size.x * 0.5f, -big * 0.5f), new Vector2(big, big));
                    float total = rest * s + Mathf.Max(0, rest - 1) * gap;
                    for (int i = 0; i < rest; i++)
                    {
                        float x = (size.x - total) * 0.5f + i * (s + gap) + s * 0.5f;
                        Set(islands[i + 1], new Vector2(x, -mainH + s * 0.5f), new Vector2(s, s));
                    }
                }
            }
            // Dải dưới: nút tròn mục phụ xếp ngang (chữ dưới nút) — sát phải, hoặc ngay sau Bi khi có khung camera
            float pitch = d * 1.75f;
            float totalW = small.Count * pitch;
            bool camera = reserve > 1f;
            float startX = camera ? MascotHeight * 2f / 3f + 40f : size.x - totalW;
            float cyRow = -size.y + rowH - d * 0.5f - 4f;
            for (int i = 0; i < small.Count; i++)
                Set(small[i], new Vector2(startX + i * pitch + pitch * 0.5f, cyRow), new Vector2(d, d));
            if (_mascot != null && camera && Application.isPlaying) _mascot.HideBubble();   // nhường chỗ cho nút mục phụ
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

        public void SetVisible(bool v)
        {
            bool was = _root.gameObject.activeSelf;
            _root.gameObject.SetActive(v);
            if (!v) return;
            _lastSize = Vector2.zero;
            // Lần đầu hiện menu (root trong prefab vốn đã bật) cũng phải chạy hiệu ứng → nhớ bằng _entered
            if (was && _entered) return;
            _entered = true;
            // Vào menu: trượt + mờ vào, các đảo bật ra lần lượt, bong bóng trôi lên xuống, Bi chào
            UITween.SlideFadeIn(_root, new Vector2(-120f, 0f));
            Update();
            var items = new List<Transform>();
            foreach (var e in _entries) if (e != null && e.gameObject.activeSelf) items.Add(e.transform);
            UITween.StaggerIn(items, 0.05f);
            StartFloating();
            if (_mascot != null)
            {
                _mascot.SetMood(MascotMood.Happy);
                if (CameraPreviewUI.BottomRightReserve <= 1f) _mascot.Say(Tips[_tip++ % Tips.Length]);
            }
            RefreshStars();
        }

        bool _entered;

        /// <summary>
        /// Hiệu ứng đảo nổi: CẢ HÒN ĐẢO (đảo cỏ + bong bóng + biểu tượng + viên nhãn) bồng bềnh lên xuống chậm như trôi trên
        /// trời; bong bóng nhấp nhô thêm một chút so với đảo (trễ nhịp nhẹ) cho cảm giác nhẹ tênh. Mỗi đảo lệch pha nhau.
        /// Chỉ dịch các CON (vị trí nút do bố cục quản) — vị trí gốc mỗi con lưu một lần (_floatHome) để gọi lại không bị trôi.
        /// </summary>
        void StartFloating()
        {
            int k = 0;
            foreach (var e in _entries)
            {
                if (e == null || e.transform.Find("Island") == null) continue;
                float phase = (k++ * 0.37f) % 1f;
                float size = Mathf.Max(e.Rect.sizeDelta.y, 200f);
                float amp = size * 0.045f;                 // đảo nhỏ ~14 đv, đảo lớn ~20 đv
                float period = 3.2f + (k % 3) * 0.35f;     // nhịp hơi khác nhau → không nhún đồng loạt
                foreach (Transform c in e.transform)
                {
                    var rt = c as RectTransform;
                    if (rt == null) continue;
                    bool light = c.name == "Bubble" || (e.Icon != null && c == e.Icon.transform);
                    if (!_floatHome.TryGetValue(rt, out var home)) _floatHome[rt] = home = rt.anchoredPosition;
                    UITween.Float(rt, light ? amp * 1.35f : amp, period, light ? (phase + 0.08f) % 1f : phase, home);
                }
            }
        }

        readonly Dictionary<RectTransform, Vector2> _floatHome = new Dictionary<RectTransform, Vector2>();

        void RefreshStars()
        {
            int total = 0;
            foreach (var t in Levels.LevelRepository.Themes) total += Levels.ProgressData.ThemeStars(t);
            SetStars(total);
        }
    }
}
