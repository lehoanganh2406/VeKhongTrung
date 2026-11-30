using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Drawing;
using VeCuChiTay.Inputs;
using VeCuChiTay.Levels;
using VeCuChiTay.Play;
using VeCuChiTay.UI;

namespace VeCuChiTay.Core
{
    public enum GameScreen
    {
        MainMenu,
        FreeDraw,
        ThemeSelect,
        LevelSelect,
        Challenge,
        /// <summary>Chế độ đăng ký thêm (AI đoán hình, Thách đấu, Bộ sưu tập 3D, AR...).</summary>
        Extra,
    }

    /// <summary>
    /// Điều phối chuyển màn hình:
    ///   Menu chính → Tự do
    ///   Menu chính → Chọn chủ đề → Chọn màn → Chơi → Kết quả (→ Làm lại / Màn tiếp / Chọn màn)
    /// Phím ESC (nút Back trên Android) lùi về màn trước.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public GameScreen CurrentScreen { get; private set; }

        MainMenuUI _menu;
        FreeDrawMode _free;
        KidPlayController _challenge;
        SettingsUI _settings;
        ThemeSelectUI _themes;
        LevelSelectUI _levels;

        public void Init(MainMenuUI menu, FreeDrawMode free, KidPlayController challenge, SettingsUI settings,
            ThemeSelectUI themes, LevelSelectUI levels)
        {
            _menu = menu;
            _free = free;
            _challenge = challenge;
            _settings = settings;
            _themes = themes;
            _levels = levels;
            _themes.ThemePicked += ShowLevelSelect;
            _themes.BackClicked += ShowMainMenu;
            _levels.BackClicked += ShowThemeSelect;
            _levels.LevelPicked += StartLevel;
            _challenge.QuizExit = ShowMainMenu;
            _challenge.QuizRestart = () => StartQuiz();
        }

        public void ShowSettings() => _settings.Show();

        // ------------------------------------------------------------------ chế độ đăng ký thêm

        class ExtraMode
        {
            public Func<bool> Enter;
            public Action Exit;
            public Func<bool> IsActive;
        }

        readonly Dictionary<string, ExtraMode> _extra = new Dictionary<string, ExtraMode>();
        public string CurrentExtra { get; private set; }

        /// <summary>
        /// Đăng ký một chế độ chơi. enter() trả về false nếu không vào được (ví dụ chưa có model) → ở lại menu.
        /// </summary>
        public void RegisterMode(string id, Func<bool> enter, Action exit, Func<bool> isActive)
        {
            _extra[id] = new ExtraMode { Enter = enter, Exit = exit, IsActive = isActive };
        }

        public void StartMode(string id)
        {
            if (!_extra.TryGetValue(id, out var m)) return;
            HideAll();
            if (!m.Enter())
            {
                ShowMainMenu();
                return;
            }
            CurrentExtra = id;
            CurrentScreen = GameScreen.Extra;
        }

        /// <summary>Trả true khi ESC/Back không được xử lý ở đây (màn tài khoản đang mở).</summary>
        public Func<bool> BlockBack;

        /// <summary>Lớp phủ (sổ sticker...) — đóng trước khi ESC lùi màn.</summary>
        public StickerBookUI StickerBook { get; set; }

        void HideAll()
        {
            if (_free.Active) _free.Exit();
            if (_challenge.Current != KidPlayController.State.Inactive) _challenge.Exit();
            _menu.SetVisible(false);
            _themes.Hide();
            _levels.Hide();
            if (StickerBook != null) StickerBook.Hide();
            foreach (var m in _extra.Values) if (m.IsActive()) m.Exit();
            CurrentExtra = null;
        }

        public void ShowMainMenu()
        {
            HideAll();
            _menu.SetVisible(true);
            CurrentScreen = GameScreen.MainMenu;
        }

        public void StartFreeDraw()
        {
            HideAll();
            _free.Enter();
            CurrentScreen = GameScreen.FreeDraw;
        }

        /// <summary>Nút "Vẽ theo mẫu" ở menu → chọn chủ đề.</summary>
        public void StartChallenge() => ShowThemeSelect();

        public void ShowThemeSelect()
        {
            HideAll();
            _themes.Show();
            CurrentScreen = GameScreen.ThemeSelect;
        }

        public void ShowLevelSelect(ThemeDefinition theme)
        {
            HideAll();
            _levels.Show(theme);
            CurrentScreen = GameScreen.LevelSelect;
        }

        /// <summary>Quay lại danh sách màn của chủ đề đang chơi.</summary>
        public void BackToLevels()
        {
            if (_levels.Theme != null) ShowLevelSelect(_levels.Theme);
            else ShowThemeSelect();
        }

        public void StartLevel(LevelDefinition level)
        {
            HideAll();
            _challenge.StartLevel(level);
            CurrentScreen = GameScreen.Challenge;
        }

        /// <summary>
        /// "Kiểm tra": 5 màn ngẫu nhiên trong các màn ĐÃ QUA (≥ 1 sao, trộn chủ đề). Chưa qua màn nào → ở lại menu + nhắc.
        /// Trả false nếu chưa có màn nào để kiểm tra.
        /// </summary>
        public bool StartQuiz()
        {
            var picks = KidPlayController.PickQuizLevels(LevelRepository.Themes, ProgressData.GetStars, GameConfig.QuizQuestions, new System.Random());
            if (picks.Count == 0)
            {
                ToastHub.Show("Bé hãy chơi \"Bé tập vẽ\" qua vài màn trước, rồi vào Kiểm tra để ôn lại nhé!", 3f);
                return false;
            }
            HideAll();
            _challenge.StartQuiz(picks);
            CurrentScreen = GameScreen.Challenge;
            return true;
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            // ESC (hoặc nút Back trên Android)
            if (!InputCompat.KeyDown(KeyCode.Escape)) return;
            if (BlockBack != null && BlockBack()) return;   // màn tài khoản / hộp thoại đang mở tự xử lý
            if (_settings.Visible) { _settings.Hide(); return; }
            if (StickerBook != null && StickerBook.Visible) { StickerBook.Hide(); return; }
            switch (CurrentScreen)
            {
                case GameScreen.Challenge:
                    if (_challenge.InQuiz) ShowMainMenu();
                    else BackToLevels();
                    break;
                case GameScreen.LevelSelect: ShowThemeSelect(); break;
                case GameScreen.Extra:
                case GameScreen.ThemeSelect:
                case GameScreen.FreeDraw: ShowMainMenu(); break;
            }
        }
    }
}
