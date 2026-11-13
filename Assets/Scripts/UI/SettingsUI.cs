using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Màn Cài đặt (phủ toàn màn hình). Mỗi dòng: nhãn + nhóm nút lựa chọn.
    /// Mọi dòng được dựng sẵn trong Build (có trong prefab SettingsScreen để chỉnh trong Editor);
    /// dòng cần đối tượng khác (mở bảng Dạy mẫu) báo qua sự kiện. Phần khác vẫn thêm dòng được qua AddChoiceRow / AddActionRow.
    /// Thay đổi được lưu ngay vào GameSettings (settings.json).
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        [SerializeField] RectTransform _root, _content;
        float _y;
        readonly List<Action> _refreshers = new List<Action>();
        public event Action Closed;
        /// <summary>Nút "Mở bảng Dạy mẫu".</summary>
        public event Action OpenTeachClicked;

        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            _refreshers.Clear();
            // Lớp phủ: nền tối phủ kín (bấm ra ngoài bảng → đóng) + bảng co giãn theo màn hình
            _root = UIFactory.CreateRect(parent, "Settings");
            UIFactory.Stretch(_root);
            UIFactory.AddBackdrop(_root, new Color(0f, 0f, 0f, 0.72f), Hide);

            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", new Color(0.06f, 0.08f, 0.15f, 1f));
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.96f));
            UIHitTest.Register(panel.rectTransform);   // nền bảng nhận raycast → bấm trong bảng không đóng
            var pt = panel.rectTransform;

            float closeSize = Mathf.Max(100f, UIMetrics.MinTouch);
            var title = UIFactory.CreateText(pt, "TitleText", "CÀI ĐẶT", 64, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.TopStretch(title.rectTransform, -24, 90, closeSize + 40f);

            var close = UIFactory.CreateIconButton(pt, "CloseButton", "close", "", Vector2.one * closeSize, Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-20, -20), close.Rect.sizeDelta);

            // Các dòng trong vùng cuộn (VerticalLayoutGroup) → màn thấp (điện thoại) vẫn xem hết
            var scroll = ScrollArea.Create(pt, "RowScroll");
            UIFactory.Stretch(scroll.Viewport, new Vector2(40, 30), new Vector2(-40, -140));
            scroll.ConfigureList(26f, new RectOffset(0, 0, 10, 10));
            _content = scroll.Content;
            _y = 0f;

            AddChoiceRow("InputMode", "Điều khiển",
                new[] { HandInput.ModeName(InputMode.Auto), HandInput.ModeName(InputMode.Camera), HandInput.ModeName(InputMode.Pointer) },
                () => (int)GameSettings.Current.inputMode,
                i => { GameSettings.Current.inputMode = (InputMode)i; GameSettings.Current.Save(); });
            AddChoiceRow("Sound", "Âm thanh", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.soundOn ? 0 : 1,
                i => { GameSettings.Current.soundOn = i == 0; GameSettings.Current.Save(); });
            AddChoiceRow("Vibration", "Rung", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.vibrationOn ? 0 : 1,
                i => { GameSettings.Current.vibrationOn = i == 0; GameSettings.Current.Save(); });
            AddChoiceRow("Difficulty", "Độ khó", new[] { "Dễ", "Vừa", "Khó" },
                () => (int)GameSettings.Current.difficulty,
                i => { GameSettings.Current.difficulty = (Difficulty)i; GameSettings.Current.Save(); });
            AddActionRow("Progress", "Tiến độ",
                ("ResetProgress", "Xóa tiến độ", () => ConfirmDialog.Show("Xóa toàn bộ sao và màn đã mở?\nKhông thể hoàn tác!",
                    () => Levels.ProgressData.ResetAll())));
            AddActionRow("TeachSamples", "Dạy mẫu chữ",
                ("OpenTeach", "Mở bảng Dạy mẫu", () => { Hide(); OpenTeachClicked?.Invoke(); }),
                ("DeleteSamples", "Xóa mẫu đã dạy", () => ConfirmDialog.Show("Xóa tất cả mẫu chữ/hình đã dạy?",
                    () => Recognition.CustomTemplateStore.Remove(null))));
            AddChoiceRow("AiGuess", "AI đoán khi vẽ tự do", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.aiGuess ? 0 : 1,
                i => { GameSettings.Current.aiGuess = i == 0; GameSettings.Current.Save(); });
            // Địa chỉ máy chủ: chỉ bản Development / Editor (bản Release đọc Resources/ServerConfig.json)
            AddTextRow("DuelServer", "Máy chủ (bản thử)",
                () => $"{GameSettings.Current.serverHost}:{GameSettings.Current.serverPort}",
                v =>
                {
                    var parts = v.Trim().Split(':');
                    if (parts.Length >= 1 && parts[0].Length > 0) GameSettings.Current.serverHost = parts[0];
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int port)) GameSettings.Current.serverPort = port;
                    GameSettings.Current.Save();
                });
            var serverRow = _content.Find("Row_DuelServer");
            if (serverRow != null) serverRow.gameObject.SetActive(Account.ServerConfig.AllowOverride);
            AddChoiceRow("BotDifficulty", "Độ khó bot", new[] { "Dễ", "Vừa", "Khó" },
                () => GameSettings.Current.botDifficulty == "easy" ? 0 : GameSettings.Current.botDifficulty == "hard" ? 2 : 1,
                i => { GameSettings.Current.botDifficulty = i == 0 ? "easy" : i == 2 ? "hard" : "normal"; GameSettings.Current.Save(); });
            _root.gameObject.SetActive(false);
        }

        // Mỗi dòng là một nhóm "Row_<Id>" (phủ ngang Content) chứa LabelText + các nút → dễ tìm trong Hierarchy.

        /// <summary>Thêm một dòng lựa chọn (các nút loại trừ nhau). id: tên tiếng Anh cho Hierarchy.</summary>
        public void AddChoiceRow(string id, string label, string[] options, Func<int> get, Action<int> set)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            var row = AddRow(id, label, h);
            var buttons = new List<DwellButton>();
            float w = Mathf.Max(260f, UIMetrics.MinTouch * 2f);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var b = UIFactory.CreateButton(row, "Option" + i, options[i], new Vector2(w, h), null, 30);
                b.SetOnClick(() => { set(idx); RefreshAll(); });
                PlaceInRow(b.Rect, 420f + i * (w + 16f), h, w);
                buttons.Add(b);
            }
            _refreshers.Add(() =>
            {
                int cur = get();
                for (int i = 0; i < buttons.Count; i++) buttons[i].Selected = i == cur;
            });
            _y -= h + 26f;
            RefreshAll();
        }

        /// <summary>Phiên bản cũ (id lấy từ nhãn).</summary>
        public void AddChoiceRow(string label, string[] options, Func<int> get, Action<int> set)
            => AddChoiceRow(UIFactory.SafeName(label), label, options, get, set);

        /// <summary>Thêm một dòng có các nút hành động.</summary>
        public void AddActionRow(string id, string label, params (string id, string text, Action action)[] actions)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            var row = AddRow(id, label, h);
            float w = Mathf.Max(320f, UIMetrics.MinTouch * 2f);
            for (int i = 0; i < actions.Length; i++)
            {
                var a = actions[i];
                var b = UIFactory.CreateButton(row, a.id + "Button", a.text, new Vector2(w, h), a.action, 30);
                PlaceInRow(b.Rect, 420f + i * (w + 16f), h, w);
            }
            _y -= h + 26f;
        }

        /// <summary>Thêm một dòng nhập chữ (ví dụ địa chỉ máy chủ): ô hiển thị giá trị + nút "Sửa".</summary>
        public void AddTextRow(string id, string label, Func<string> get, Action<string> set)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            var row = AddRow(id, label, h);
            var box = UIFactory.CreateRoundedPanel(row, "ValueBox", new Color(1f, 1f, 1f, 0.1f));
            PlaceInRow(box.rectTransform, 420f, h, 560f);
            var text = UIFactory.CreateText(box.transform, "ValueText", get(), 32, Color.white, TextAnchor.MiddleLeft);
            UIFactory.Stretch(text.rectTransform, new Vector2(16, 0), Vector2.zero);
            var entry = UIFactory.GetOrAdd<TextEntry>(_root.gameObject);
            var b = UIFactory.CreateButton(row, "EditButton", "Sửa", new Vector2(200, h), () =>
                entry.Begin(text, get(), 64, v => { set(v); text.text = get(); }), 30);
            PlaceInRow(b.Rect, 1000f, h, 200f);
            _refreshers.Add(() => { if (!entry.Active) text.text = get(); });
            _y -= h + 26f;
        }

        /// <summary>Nhóm dòng (HorizontalLayoutGroup, cao h): nhãn bên trái rồi các nút.</summary>
        RectTransform AddRow(string id, string label, float h)
        {
            var row = UIFactory.CreateRect(_content, "Row_" + id);
            UIFactory.Row(row, 16f, TextAnchor.MiddleLeft);
            UIFactory.Element(row, -1, h);
            var t = UIFactory.CreateText(row, "LabelText", label, 36, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            PlaceInRow(t.rectTransform, 0f, h, 400f);
            return row;
        }

        /// <summary>Kích thước mong muốn của phần tử trong dòng (LayoutElement; x giữ để tương thích).</summary>
        void PlaceInRow(RectTransform rt, float x, float h, float w)
        {
            UIFactory.Element(rt, w, h);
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
