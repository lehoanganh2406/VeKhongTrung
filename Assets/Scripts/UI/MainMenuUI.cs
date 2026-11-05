using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Menu chính: lưới thẻ chế độ chơi (biểu tượng + tên, nhiều màu), nút Cài đặt và bật/tắt âm thanh.
    /// Các chế độ được thêm bằng AddEntry() (GameBootstrap); lưới tự chọn 2–4 cột theo bề ngang màn hình.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        RectTransform _root, _grid;
        DwellButton _soundBtn;
        readonly List<DwellButton> _entries = new List<DwellButton>();
        Vector2 _lastSize;

        public void Build(Transform parent, Action onSettings)
        {
            _root = UIFactory.CreateRect(parent, "MainMenu");
            UIFactory.Stretch(_root);

            var title = UIFactory.CreateText(_root, "Title", "VẼ BẰNG CỬ CHỈ TAY", 88, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1500, 120));
            UIFactory.AddShadow(title);
            var sub = UIFactory.CreateText(_root, "Subtitle",
                Application.isMobilePlatform ? "Chạm và vẽ bằng ngón tay — AI sẽ đoán bé vẽ gì!"
                                             : "Vẽ bằng ngón tay trên không trung hoặc bằng chuột — AI sẽ đoán bé vẽ gì!",
                30, UITheme.TextDim);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(1600, 50));

            var icon = UIMetrics.AtLeast(new Vector2(110, 110));
            var gear = UIFactory.CreateIconButton(_root, "Settings", "gear", "", icon, onSettings);
            UIFactory.Place(gear.Rect, new Vector2(1f, 1f), new Vector2(-24, -24), icon);
            _soundBtn = UIFactory.CreateIconButton(_root, "Sound", "sound_on", "", icon, ToggleSound);
            UIFactory.Place(_soundBtn.Rect, new Vector2(1f, 1f), new Vector2(-48 - icon.x, -24), icon);
            RefreshSound();
            GameSettings.Changed += RefreshSound;

            _grid = UIFactory.CreateRect(_root, "Grid");
            _grid.anchorMin = new Vector2(0f, 0f);
            _grid.anchorMax = new Vector2(1f, 1f);
            _grid.offsetMin = new Vector2(40, 30);
            _grid.offsetMax = new Vector2(-40, -210);
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        /// <summary>Thêm một thẻ chế độ chơi.</summary>
        public DwellButton AddEntry(string label, string icon, Color color, Action onClick)
        {
            var b = UIFactory.CreateIconButton(_grid, "Mode_" + label, icon, label, new Vector2(300, 220), onClick);
            b.NormalColor = color;
            b.HoverColor = Color.Lerp(color, Color.white, 0.3f);
            b.Label.fontSize = 34;
            b.Label.resizeTextMaxSize = 34;
            _entries.Add(b);
            _lastSize = Vector2.zero;
            return b;
        }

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
            if (_grid == null) return;
            var size = _grid.rect.size;
            if (size == _lastSize || size.x < 10 || _entries.Count == 0) return;
            _lastSize = size;
            int n = _entries.Count;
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
                var rt = _entries[i].Rect;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2((size.x - rowW) / 2f + c * (w + gap), -(size.y - totalH) / 2f - r * (h + gap));
                rt.sizeDelta = new Vector2(w, h);
            }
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
