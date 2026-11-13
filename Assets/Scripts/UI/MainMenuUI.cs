using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Menu chính: lưới thẻ chế độ chơi (biểu tượng + tên, nhiều màu), nút Cài đặt và bật/tắt âm thanh.
    /// Các thẻ chuẩn (Entries) được dựng sẵn trong Build → có trong prefab MainMenuScreen để chỉnh trong Editor;
    /// lúc chạy GameScene chỉ gắn hành động (SetAction) và ẩn thẻ không dùng (SetEntryVisible).
    /// Lưới tự chọn 2–4 cột theo bề ngang ([ExecuteAlways]: đổi tỉ lệ khung hình trong Editor là thấy ngay;
    /// tắt "Auto Layout" để tự xếp thẻ bằng tay).
    /// </summary>
    [ExecuteAlways]
    public class MainMenuUI : MonoBehaviour
    {
        /// <summary>Thẻ chuẩn: id, tên, biểu tượng, chỉ số màu tươi trong theme.</summary>
        public static readonly (string id, string name, string label, string icon, int color)[] Entries =
        {
            ("free", "FreeDraw", "Tự do", "palette", 4),
            ("kid", "KidDraw", "Bé tập vẽ", "letter", 3),
            ("ai_guess", "AiGuess", "AI đoán hình", "ai", 5),
            ("duel", "Duel", "Thách đấu", "duel", 1),
            ("collection", "Collection3D", "Bộ sưu tập 3D", "cube", 6),
            ("ar", "ArExhibit", "Triển lãm AR", "ar", 2),
            ("quit", "Quit", "Thoát", "close", 0),
        };

        [SerializeField] RectTransform _root, _grid;
        [SerializeField] DwellButton _soundBtn, _settingsBtn, _profileBtn;
        [SerializeField] UnityEngine.UI.Image _syncDot;
        [SerializeField] Text _syncText;
        /// <summary>Bấm nút hồ sơ (avatar góc trên trái).</summary>
        public event Action ProfileClicked;
        [SerializeField] Text _subtitle;
        [SerializeField] bool autoLayout = true;
        [SerializeField] List<DwellButton> _entries = new List<DwellButton>();
        readonly Dictionary<string, DwellButton> _byId = new Dictionary<string, DwellButton>();
        Vector2 _lastSize;

        public void Build(Transform parent, Action onSettings)
        {
            _entries.Clear();
            _byId.Clear();
            _root = UIFactory.CreateRect(parent, "MainMenu");
            UIFactory.Stretch(_root);

            var title = UIFactory.CreateText(_root, "TitleText", "VẼ BẰNG CỬ CHỈ TAY", 88, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            float corner = UIMetrics.AtLeast(new Vector2(110, 110)).x * 2f + 80f;   // chừa chỗ 2 nút góc phải
            UIFactory.TopStretch(title.rectTransform, -40, 120, corner);
            UIFactory.AddShadow(title);
            _subtitle = UIFactory.CreateText(_root, "SubtitleText", "", 30, UITheme.TextDim);
            UIFactory.TopStretch(_subtitle.rectTransform, -150, 50, 60f);
            // Phụ đề theo nền tảng (logic) → luôn đặt lại
            _subtitle.text = Application.isMobilePlatform ? "Chạm và vẽ bằng ngón tay — AI sẽ đoán bé vẽ gì!"
                                                         : "Vẽ bằng ngón tay trên không trung hoặc bằng chuột — AI sẽ đoán bé vẽ gì!";

            var icon = UIMetrics.AtLeast(new Vector2(110, 110));
            _settingsBtn = UIFactory.CreateIconButton(_root, "SettingsButton", "gear", "", icon, onSettings);
            UIFactory.Place(_settingsBtn.Rect, new Vector2(1f, 1f), new Vector2(-24, -24), icon);
            _soundBtn = UIFactory.CreateIconButton(_root, "SoundButton", "sound_on", "", icon, ToggleSound);
            UIFactory.Place(_soundBtn.Rect, new Vector2(1f, 1f), new Vector2(-48 - icon.x, -24), icon);
            // Góc trên trái: avatar + tên (mở Hồ sơ) và huy hiệu đồng bộ
            var pSize = new Vector2(Mathf.Max(260f, icon.x * 2.4f), icon.y);
            _profileBtn = UIFactory.CreateIconButton(_root, "ProfileButton", "user", "Bé", pSize, () => ProfileClicked?.Invoke());
            UIFactory.Place(_profileBtn.Rect, new Vector2(0f, 1f), new Vector2(24, -24), pSize);
            if (UIFactory.IsNew(_profileBtn) && _profileBtn.Icon != null)
            {
                var irt = _profileBtn.Icon.rectTransform;
                irt.anchorMin = new Vector2(0.04f, 0.1f); irt.anchorMax = new Vector2(0.38f, 0.9f);
                var lrt = _profileBtn.Label.rectTransform;
                lrt.anchorMin = new Vector2(0.4f, 0f); lrt.anchorMax = new Vector2(0.98f, 1f);
                _profileBtn.Label.alignment = TextAnchor.MiddleLeft;
                _profileBtn.Label.fontSize = UITheme.ScaleFontSize(30);
                _profileBtn.Label.resizeTextMaxSize = _profileBtn.Label.fontSize;
            }
            _syncDot = UIFactory.CreateImage(_root, "SyncDot", new Color(0.7f, 0.7f, 0.75f), RenderUtil.Circle);
            UIFactory.Place(_syncDot.rectTransform, new Vector2(0f, 1f), new Vector2(30, -40 - icon.y), new Vector2(22, 22));
            var dtg = _syncDot.GetComponent<ThemedGraphic>(); if (dtg != null) dtg.color = ThemeColor.None;
            _syncText = UIFactory.CreateText(_root, "SyncText", "", 24, UITheme.TextDim, TextAnchor.MiddleLeft);
            UIFactory.Place(_syncText.rectTransform, new Vector2(0f, 1f), new Vector2(62, -32 - icon.y), new Vector2(420, 40));
            RefreshSound();
            GameSettings.Changed -= RefreshSound;
            GameSettings.Changed += RefreshSound;

            _grid = UIFactory.CreateRect(_root, "ModeGrid");
            UIFactory.Anchors(_grid, Vector2.zero, Vector2.one, new Vector2(40, 30), new Vector2(-40, -210));

            foreach (var e in Entries) _byId[e.id] = AddEntry(e.label, e.icon, UITheme.Bright[e.color % UITheme.Bright.Length], null, e.name);
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        /// <summary>Thêm một thẻ chế độ chơi (hoặc dùng lại thẻ cùng tên đã có trong scene).</summary>
        /// <param name="objectName">Tên object trong Hierarchy (tiếng Anh); bỏ trống = theo label.</param>
        public DwellButton AddEntry(string label, string icon, Color color, Action onClick, string objectName = null)
        {
            var b = UIFactory.CreateIconButton(_grid, "Mode_" + (objectName ?? UIFactory.SafeName(label)), icon, label, new Vector2(300, 220), onClick);
            if (UIFactory.IsNew(b))
            {
                b.NormalColor = color;
                b.Label.fontSize = UITheme.ScaleFontSize(34);
                b.Label.resizeTextMaxSize = b.Label.fontSize;
                var tg = b.Label.GetComponent<ThemedGraphic>();
                if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = 34; }
            }
            if (!_entries.Contains(b)) _entries.Add(b);
            _lastSize = Vector2.zero;
            return b;
        }

        /// <summary>Gắn hành động cho thẻ chuẩn (id trong Entries).</summary>
        public void SetAction(string id, Action onClick)
        {
            if (_byId.TryGetValue(id, out var b)) b.SetOnClick(onClick);
        }

        public DwellButton Entry(string id) => _byId.TryGetValue(id, out var b) ? b : null;

        public void SetEntryVisible(string id, bool v) => SetEntryVisible(Entry(id), v);

        /// <summary>Ẩn/hiện một thẻ (ví dụ "Triển lãm AR" khi thiết bị không hỗ trợ AR).</summary>
        public void SetEntryVisible(DwellButton b, bool v)
        {
            if (b == null) return;
            b.gameObject.SetActive(v);
            if (v && !_entries.Contains(b)) _entries.Add(b);
            if (!v) _entries.Remove(b);
            _lastSize = Vector2.zero;
        }

        void Update()
        {
            if (_grid == null || !autoLayout) return;
            var size = _grid.rect.size;
            if (size == _lastSize || size.x < 10) return;
            _entries.RemoveAll(e => e == null);
            var shown = _entries.FindAll(e => e.gameObject.activeSelf);
            if (shown.Count == 0) return;
            _lastSize = size;
            int n = shown.Count;
            int cols = Mathf.Clamp(Mathf.FloorToInt(size.x / 380f), 2, 4);
            if (n <= cols) cols = n;
            int rows = Mathf.CeilToInt(n / (float)cols);
            float gap = 24f;
            float w = (size.x - gap * (cols - 1)) / cols;
            float h = Mathf.Min((size.y - gap * (rows - 1)) / rows, w * 0.7f);
            h = Mathf.Max(h, UIMetrics.MinTouch);
            float totalH = rows * h + (rows - 1) * gap;
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, c = i % cols;
                int inRow = Mathf.Min(cols, n - r * cols);
                float rowW = inRow * w + (inRow - 1) * gap;
                var rt = shown[i].Rect;
                var pos = new Vector2((size.x - rowW) / 2f + c * (w + gap), -(size.y - totalH) / 2f - r * (h + gap));
                if (rt.anchorMin != new Vector2(0f, 1f)) rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
                if (rt.sizeDelta != new Vector2(w, h)) rt.sizeDelta = new Vector2(w, h);
            }
        }

        /// <summary>Xếp lại ngay (trình sinh scene gọi trước khi lưu prefab).</summary>
        public void ForceLayout()
        {
            _lastSize = Vector2.zero;
            Update();
        }

        /// <summary>Avatar + tên trên nút hồ sơ.</summary>
        public void SetProfile(Sprite avatar, Color background, string name)
        {
            if (_profileBtn == null) return;
            if (_profileBtn.Icon != null && avatar != null) _profileBtn.Icon.sprite = avatar;
            _profileBtn.NormalColor = background;
            _profileBtn.SetLabel(string.IsNullOrEmpty(name) ? "Bé" : name);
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
            _root.gameObject.SetActive(v);
            if (v) _lastSize = Vector2.zero;
        }
    }
}
