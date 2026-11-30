using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn Cài đặt (lớp phủ; mở từ menu qua CỔNG PHỤ HUYNH — ParentGate). Bảng trắng bo tròn, mỗi dòng: biểu tượng tròn màu
    /// + chữ ngắn + điều khiển: công tắc lớn (Bật/Tắt) hoặc nhóm nút lựa chọn / nút hành động.
    /// Mọi dòng được dựng sẵn trong Build (có trong prefab SettingsScreen để chỉnh trong Editor); dòng cần đối tượng khác
    /// (mở bảng Dạy mẫu) báo qua sự kiện. Thêm dòng: AddToggleRow / AddChoiceRow / AddActionRow / AddTextRow.
    /// Thay đổi lưu ngay vào GameSettings (settings.json).
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _content, _panel;
        readonly List<Action> _refreshers = new List<Action>();
        public event Action Closed;
        /// <summary>Nút "Mở bảng Dạy mẫu".</summary>
        public event Action OpenTeachClicked;
        /// <summary>Vừa đổi "Điều khiển" sang Camera (từ chế độ khác) → hiện hướng dẫn dùng camera.</summary>
        public event Action CameraChosen;

        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            _refreshers.Clear();
            // Lớp phủ: nền xanh tối mờ phủ kín (bấm ra ngoài bảng → đóng) + bảng trắng co giãn theo màn hình
            _root = UIFactory.CreateRect(parent, "Settings");
            UIFactory.Stretch(_root);
            UIFactory.AddBackdrop(_root, UITheme.OverlayColor, Hide);

            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            _panel = panel.rectTransform;
            UIFactory.Fraction(_panel, new Vector2(0.08f, 0.04f), new Vector2(0.92f, 0.96f));
            UIHitTest.Register(_panel);   // nền bảng nhận raycast → bấm trong bảng không đóng
            var pt = _panel;

            float closeSize = Mathf.Max(110f, UIMetrics.MinTouch);
            var gear = UIFactory.CreateImage(pt, "TitleIcon", KidPalette.Purple, IconFactory.Get("gear"));
            if (UIFactory.IsNew(gear)) gear.preserveAspect = true;
            UIFactory.Place(gear.rectTransform, new Vector2(0.5f, 1f), new Vector2(-190f, -40f), new Vector2(84, 84));
            var title = KidUI.Title(pt, "TitleText", "Cài đặt", 70);
            UIFactory.TopStretch(title.rectTransform, -26, 100, closeSize + 40f);

            var close = KidUI.RoundButton(pt, "CloseButton", "close", KidPalette.TryAgain, closeSize, Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-28, -22), Vector2.one * closeSize);

            // Các dòng trong vùng cuộn (VerticalLayoutGroup) → màn thấp (điện thoại) vẫn xem hết
            var scroll = ScrollArea.Create(pt, "RowScroll");
            UIFactory.Stretch(scroll.Viewport, new Vector2(50, 40), new Vector2(-50, -150));
            scroll.ConfigureList(18f, new RectOffset(0, 0, 10, 10));
            _content = scroll.Content;

            var gs = GameSettings.Current;
            AddToggleRow("Sound", "sound_on", KidPalette.Blue, "Âm thanh", () => GameSettings.Current.soundOn, v => GameSettings.Current.soundOn = v);
            AddToggleRow("Music", "music_on", KidPalette.Pink, "Nhạc nền", () => GameSettings.Current.musicOn, v => GameSettings.Current.musicOn = v);
            AddToggleRow("Vibration", "vibrate", KidPalette.Orange, "Rung", () => GameSettings.Current.vibrationOn, v => GameSettings.Current.vibrationOn = v);
            AddToggleRow("ReduceMotion", "motion", KidPalette.Green, "Giảm chuyển động", () => GameSettings.Current.reduceMotion, v => GameSettings.Current.reduceMotion = v);
            AddChoiceRow("InputMode", "hand", KidPalette.Purple, "Điều khiển",
                new[] { HandInput.ModeName(InputMode.Auto), "Camera", HandInput.ModeName(InputMode.Pointer) },
                () => (int)GameSettings.Current.inputMode,
                i =>
                {
                    bool toCamera = (InputMode)i == InputMode.Camera && GameSettings.Current.inputMode != InputMode.Camera;
                    GameSettings.Current.inputMode = (InputMode)i;
                    GameSettings.Current.Save();
                    if (toCamera) CameraChosen?.Invoke();   // GameScene: hiện hướng dẫn dùng camera
                });
            AddChoiceRow("Difficulty", "star", KidPalette.Yellow, "Độ khó", new[] { "Dễ", "Vừa", "Khó" },
                () => (int)GameSettings.Current.difficulty,
                i => { GameSettings.Current.difficulty = (Difficulty)i; GameSettings.Current.Save(); });
            AddChoiceRow("BotDifficulty", "duel", KidPalette.Pink, "Độ khó bot", new[] { "Dễ", "Vừa", "Khó" },
                () => GameSettings.Current.botDifficulty == "easy" ? 0 : GameSettings.Current.botDifficulty == "hard" ? 2 : 1,
                i => { GameSettings.Current.botDifficulty = i == 0 ? "easy" : i == 2 ? "hard" : "normal"; GameSettings.Current.Save(); });
            AddToggleRow("AiGuess", "ai", KidPalette.Blue, "AI đoán khi vẽ", () => GameSettings.Current.aiGuess, v => GameSettings.Current.aiGuess = v);
            AddActionRow("Progress", "trash", KidPalette.TryAgain, "Tiến độ",
                ("ResetProgress", "Xóa tiến độ", () => ConfirmDialog.Show("Xóa toàn bộ sao và màn đã mở?\nKhông thể hoàn tác!",
                    () => Levels.ProgressData.ResetAll())));
            AddActionRow("TeachSamples", "teach", KidPalette.Green, "Dạy mẫu chữ",
                ("OpenTeach", "Mở", () => { Hide(); OpenTeachClicked?.Invoke(); }),
                ("DeleteSamples", "Xóa mẫu", () => ConfirmDialog.Show("Xóa tất cả mẫu chữ/hình đã dạy?",
                    () => Recognition.CustomTemplateStore.Remove(null))));
            // Địa chỉ máy chủ: chỉ bản Development / Editor (bản Release đọc Resources/ServerConfig.json)
            AddTextRow("DuelServer", "gear", KidPalette.Locked, "Máy chủ (bản thử)",
                () => { var c = Account.ServerConfig.Current; return $"{c.host}:{c.port}"; },
                v =>
                {
                    var parts = v.Trim().Split(':');
                    if (parts.Length >= 1 && parts[0].Length > 0) GameSettings.Current.serverHost = parts[0];
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int port)) GameSettings.Current.serverPort = port;
                    GameSettings.Current.Save();
                });
            var serverRow = _content.Find("Row_DuelServer");
            if (serverRow != null) serverRow.gameObject.SetActive(Account.ServerConfig.AllowOverride);
            _root.gameObject.SetActive(false);
        }

        // Mỗi dòng là một nhóm "Row_<Id>" (phủ ngang Content) chứa Icon + LabelText + điều khiển → dễ tìm trong Hierarchy.

        float RowHeight => Mathf.Max(110f, UIMetrics.MinTouch);

        /// <summary>Dòng công tắc Bật/Tắt (công tắc lớn bên phải).</summary>
        public void AddToggleRow(string id, string icon, Color color, string label, Func<bool> get, Action<bool> set)
        {
            float h = RowHeight;
            var row = AddRow(id, icon, color, label, h);
            var sw = KidToggle.Create(row, id + "Toggle", new Vector2(h * 1.7f, h * 0.78f));
            UIFactory.Element(sw, h * 1.7f, h * 0.78f);
            sw.Changed += v => { set(v); GameSettings.Current.Save(); RefreshAll(); };
            _refreshers.Add(() => sw.Set(get()));
            sw.Set(get());
        }


        /// <summary>Thêm một dòng lựa chọn (các nút loại trừ nhau, nút đang chọn màu xanh lá). id: tên tiếng Anh cho Hierarchy.</summary>
        public void AddChoiceRow(string id, string icon, Color color, string label, string[] options, Func<int> get, Action<int> set)
        {
            float h = RowHeight;
            var row = AddRow(id, icon, color, label, h);
            var buttons = new List<DwellButton>();
            float w = Mathf.Max(200f, UIMetrics.MinTouch * 1.6f);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var b = UIFactory.CreateButton(row, "Option" + i, options[i], new Vector2(w, h), null, 34);
                b.SetOnClick(() => { set(idx); RefreshAll(); });
                UIFactory.Element(b, w, h);
                buttons.Add(b);
            }
            _refreshers.Add(() =>
            {
                int cur = get();
                for (int i = 0; i < buttons.Count; i++) buttons[i].Selected = i == cur;
            });
            RefreshAll();
        }

        /// <summary>Phiên bản cũ (không biểu tượng).</summary>
        public void AddChoiceRow(string id, string label, string[] options, Func<int> get, Action<int> set)
            => AddChoiceRow(id, "star", KidPalette.Blue, label, options, get, set);

        /// <summary>Thêm một dòng có các nút hành động.</summary>
        public void AddActionRow(string id, string icon, Color color, string label, params (string id, string text, Action action)[] actions)
        {
            float h = RowHeight;
            var row = AddRow(id, icon, color, label, h);
            float w = Mathf.Max(260f, UIMetrics.MinTouch * 2f);
            for (int i = 0; i < actions.Length; i++)
            {
                var a = actions[i];
                var b = UIFactory.CreateButton(row, a.id + "Button", a.text, new Vector2(w, h), a.action, 34);
                if (UIFactory.IsNew(b) && i == 0) b.NormalColor = color;
                UIFactory.Element(b, w, h);
            }
        }

        /// <summary>Thêm một dòng nhập chữ (ví dụ địa chỉ máy chủ ở bản Dev): ô InputField, xong (Enter / bỏ chọn) thì lưu.</summary>
        public void AddTextRow(string id, string icon, Color color, string label, Func<string> get, Action<string> set)
        {
            float h = RowHeight;
            var row = AddRow(id, icon, color, label, h);
            var input = FormWidgets.CreateInput(row, "ValueInput", "", InputField.ContentType.Standard, 64, h);
            UIFactory.Element(input, 640f, h);
            input.text = get();
            input.onEndEdit.RemoveAllListeners();
            input.onEndEdit.AddListener(v => { set(v); input.text = get(); });
            _refreshers.Add(() => { if (!input.isFocused) input.text = get(); });
        }

        /// <summary>Nhóm dòng (HorizontalLayoutGroup, cao h): biểu tượng tròn màu, nhãn, rồi điều khiển.</summary>
        RectTransform AddRow(string id, string icon, Color color, string label, float h)
        {
            var row = UIFactory.CreateRect(_content, "Row_" + id);
            UIFactory.Row(row, 22f, TextAnchor.MiddleLeft);
            UIFactory.Element(row, -1, h);
            var badge = UIFactory.CreateImage(row, "Icon", color, KidArt.Get("CandyCircle"));
            if (UIFactory.IsNew(badge)) badge.preserveAspect = true;
            UIFactory.Element(badge, h * 0.86f, h * 0.86f);
            var glyph = UIFactory.CreateImage(badge.transform, "Glyph", Color.white, IconFactory.Get(icon));
            if (UIFactory.IsNew(glyph))
            {
                glyph.preserveAspect = true;
                UIFactory.Anchors(glyph.rectTransform, new Vector2(0.22f, 0.26f), new Vector2(0.78f, 0.8f), Vector2.zero, Vector2.zero);
                glyph.color = KidPalette.NeedsDarkText(color) ? KidPalette.Ink : Color.white;
                UIFactory.Untheme(glyph);
            }
            var t = UIFactory.CreateText(row, "LabelText", label, 40, UITheme.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.Element(t.rectTransform, 430f, h);
            return row;
        }

        void RefreshAll()
        {
            foreach (var r in _refreshers) r();
        }

        public void Show()
        {
            RefreshAll();
            _root.gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _content.GetComponentInParent<ScrollArea>()?.ScrollToTop();
            UITween.PopIn(_panel, 0f, UITween.Appear);
        }

        public void Hide()
        {
            if (!Visible) return;
            GameSettings.Current.Save();   // lưu lại khi đóng (mỗi lựa chọn cũng đã lưu ngay)
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
