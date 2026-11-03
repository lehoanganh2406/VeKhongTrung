using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Màn hình menu chính: "Tự do", "Vẽ theo mẫu", "Thoát" + nút Cài đặt, bật/tắt âm thanh.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        RectTransform _root;
        DwellButton _soundBtn;

        public void Build(Transform parent, Action onFree, Action onChallenge, Action onSettings, Action onQuit)
        {
            _root = UIFactory.CreateRect(parent, "MainMenu");
            UIFactory.Stretch(_root);

            var title = UIFactory.CreateText(_root, "Title", "VẼ BẰNG CỬ CHỈ TAY", 96, UITheme.Accent,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -90), new Vector2(1600, 130));
            UIFactory.AddShadow(title);
            var sub = UIFactory.CreateText(_root, "Subtitle",
                Application.isMobilePlatform ? "Chạm và vẽ bằng ngón tay — giữ yên cuối nét để nắn thành hình đẹp"
                                             : "Giơ ngón trỏ để vẽ trên không trung — giữ con trỏ trên nút 1 giây để chọn",
                32, UITheme.TextDim);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -205), new Vector2(1600, 50));

            var size = UIMetrics.AtLeast(new Vector2(560, 120));
            AddButton("BtnFree", "Tự do", new Vector2(0, 130), size, onFree, UITheme.Bright[4]);
            AddButton("BtnChallenge", "Vẽ theo mẫu", new Vector2(0, -20), size, onChallenge, UITheme.Bright[3]);
            // iOS không cho ứng dụng tự thoát
            if (Application.platform != RuntimePlatform.IPhonePlayer)
                AddButton("BtnQuit", "Thoát", new Vector2(0, -170), size, onQuit, UITheme.Bright[0]);

            var icon = UIMetrics.AtLeast(new Vector2(110, 110));
            var gear = UIFactory.CreateIconButton(_root, "Settings", "gear", "", icon, onSettings);
            UIFactory.Place(gear.Rect, new Vector2(1f, 1f), new Vector2(-24, -24), icon);
            _soundBtn = UIFactory.CreateIconButton(_root, "Sound", "sound_on", "", icon, ToggleSound);
            UIFactory.Place(_soundBtn.Rect, new Vector2(1f, 1f), new Vector2(-48 - icon.x, -24), icon);
            RefreshSound();
            GameSettings.Changed += RefreshSound;

            var help = UIFactory.CreateText(_root, "Help",
                "Ngón trỏ: VẼ   •   Trỏ + giữa: DI CHUYỂN   •   Xòe tay giữ 1s: XÓA HẾT   •   Nắm tay: dừng\n" +
                "Không có camera? Dùng chuột hoặc chạm: giữ để vẽ, bấm để chọn nút.",
                26, UITheme.TextDim);
            UIFactory.Place(help.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(1700, 100));
        }

        void OnDestroy() => GameSettings.Changed -= RefreshSound;

        void ToggleSound()
        {
            GameSettings.Current.soundOn = !GameSettings.Current.soundOn;
            GameSettings.Current.Save();
        }

        void RefreshSound()
        {
            if (_soundBtn != null) UIFactory.SetIcon(_soundBtn, GameSettings.Current.soundOn ? "sound_on" : "sound_off");
        }

        void AddButton(string name, string label, Vector2 pos, Vector2 size, Action onClick, Color color)
        {
            var b = UIFactory.CreateButton(_root, name, label, size, onClick, 48);
            b.NormalColor = color;
            b.HoverColor = Color.Lerp(color, Color.white, 0.3f);
            UIFactory.Place(b.Rect, new Vector2(0.5f, 0.5f), pos, size);
        }

        public void SetVisible(bool v) => _root.gameObject.SetActive(v);
    }
}
