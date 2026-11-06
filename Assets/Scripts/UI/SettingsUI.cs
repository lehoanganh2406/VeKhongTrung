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
            _root = UIFactory.CreateRect(parent, "Settings");
            UIFactory.Stretch(_root);
            UIFactory.AddBackground(_root.gameObject, new Color(0.06f, 0.08f, 0.15f, 0.94f));

            var title = UIFactory.CreateText(_root, "Title", "CÀI ĐẶT", 64, UITheme.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(900, 90));

            var close = UIFactory.CreateIconButton(_root, "Close", "close", "", UIMetrics.AtLeast(new Vector2(100, 100)), Hide);
            UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-24, -24), close.Rect.sizeDelta);

            _content = UIFactory.CreateRect(_root, "Content");
            UIFactory.Layout(_content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0, -140), new Vector2(1500, 900));
            _y = 0f;

            AddChoiceRow("Điều khiển",
                new[] { HandInput.ModeName(InputMode.Auto), HandInput.ModeName(InputMode.Camera), HandInput.ModeName(InputMode.Pointer) },
                () => (int)GameSettings.Current.inputMode,
                i => { GameSettings.Current.inputMode = (InputMode)i; GameSettings.Current.Save(); });
            AddChoiceRow("Âm thanh", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.soundOn ? 0 : 1,
                i => { GameSettings.Current.soundOn = i == 0; GameSettings.Current.Save(); });
            AddChoiceRow("Độ khó", new[] { "Dễ", "Vừa", "Khó" },
                () => (int)GameSettings.Current.difficulty,
                i => { GameSettings.Current.difficulty = (Difficulty)i; GameSettings.Current.Save(); });
            AddActionRow("Tiến độ",
                ("Xóa tiến độ", () => ConfirmDialog.Show("Xóa toàn bộ sao và màn đã mở?\nKhông thể hoàn tác!",
                    () => Levels.ProgressData.ResetAll())));
            AddActionRow("Dạy mẫu chữ",
                ("Mở bảng Dạy mẫu", () => { Hide(); OpenTeachClicked?.Invoke(); }),
                ("Xóa mẫu đã dạy", () => ConfirmDialog.Show("Xóa tất cả mẫu chữ/hình đã dạy?",
                    () => Recognition.CustomTemplateStore.Remove(null))));
            AddChoiceRow("AI đoán khi vẽ tự do", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.aiGuess ? 0 : 1,
                i => { GameSettings.Current.aiGuess = i == 0; GameSettings.Current.Save(); });
            AddTextRow("Máy chủ Thách đấu",
                () => $"{GameSettings.Current.serverHost}:{GameSettings.Current.serverPort}",
                v =>
                {
                    var parts = v.Trim().Split(':');
                    if (parts.Length >= 1 && parts[0].Length > 0) GameSettings.Current.serverHost = parts[0];
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int port)) GameSettings.Current.serverPort = port;
                    GameSettings.Current.Save();
                });
            AddChoiceRow("Độ khó bot", new[] { "Dễ", "Vừa", "Khó" },
                () => GameSettings.Current.botDifficulty == "easy" ? 0 : GameSettings.Current.botDifficulty == "hard" ? 2 : 1,
                i => { GameSettings.Current.botDifficulty = i == 0 ? "easy" : i == 2 ? "hard" : "normal"; GameSettings.Current.Save(); });
            _root.gameObject.SetActive(false);
        }

        /// <summary>Thêm một dòng lựa chọn (các nút loại trừ nhau).</summary>
        public void AddChoiceRow(string label, string[] options, Func<int> get, Action<int> set)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            AddRowLabel(label, h);
            var buttons = new List<DwellButton>();
            float w = Mathf.Max(260f, UIMetrics.MinTouch * 2f);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var b = UIFactory.CreateButton(_content, label + i, options[i], new Vector2(w, h), null, 30);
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

        /// <summary>Thêm một dòng có các nút hành động.</summary>
        public void AddActionRow(string label, params (string text, Action action)[] actions)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            AddRowLabel(label, h);
            float w = Mathf.Max(320f, UIMetrics.MinTouch * 2f);
            for (int i = 0; i < actions.Length; i++)
            {
                var a = actions[i];
                var b = UIFactory.CreateButton(_content, label + i, a.text, new Vector2(w, h), a.action, 30);
                PlaceInRow(b.Rect, 420f + i * (w + 16f), h, w);
            }
            _y -= h + 26f;
        }

        /// <summary>Thêm một dòng nhập chữ (ví dụ địa chỉ máy chủ): ô hiển thị giá trị + nút "Sửa".</summary>
        public void AddTextRow(string label, Func<string> get, Action<string> set)
        {
            float h = Mathf.Max(90f, UIMetrics.MinTouch);
            AddRowLabel(label, h);
            var box = UIFactory.CreateRoundedPanel(_content, label + "Box", new Color(1f, 1f, 1f, 0.1f));
            PlaceInRow(box.rectTransform, 420f, h, 560f);
            var text = UIFactory.CreateText(box.transform, "Value", get(), 32, Color.white, TextAnchor.MiddleLeft);
            UIFactory.Stretch(text.rectTransform, new Vector2(16, 0), Vector2.zero);
            var entry = UIFactory.GetOrAdd<TextEntry>(_root.gameObject);
            var b = UIFactory.CreateButton(_content, label + "Edit", "Sửa", new Vector2(200, h), () =>
                entry.Begin(text, get(), 64, v => { set(v); text.text = get(); }), 30);
            PlaceInRow(b.Rect, 1000f, h, 200f);
            _refreshers.Add(() => { if (!entry.Active) text.text = get(); });
            _y -= h + 26f;
        }

        void AddRowLabel(string label, float h)
        {
            var t = UIFactory.CreateText(_content, "L_" + label, label, 36, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            PlaceInRow(t.rectTransform, 0f, h, 400f);
        }

        void PlaceInRow(RectTransform rt, float x, float h, float w)
        {
            if (!UIFactory.IsNew(rt)) return;   // dòng có sẵn trong scene → giữ vị trí đã chỉnh
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, _y);
            rt.sizeDelta = new Vector2(w, h);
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
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
