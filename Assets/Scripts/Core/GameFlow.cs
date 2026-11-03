using UnityEngine;
using VeCuChiTay.Challenge;
using VeCuChiTay.Drawing;
using VeCuChiTay.Inputs;
using VeCuChiTay.UI;

namespace VeCuChiTay.Core
{
    public enum GameScreen
    {
        MainMenu,
        FreeDraw,
        Challenge,
    }

    /// <summary>
    /// Điều phối chuyển màn hình: Menu chính ↔ Tự do ↔ Vẽ theo mẫu. Phím ESC quay về menu.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public GameScreen CurrentScreen { get; private set; }

        MainMenuUI _menu;
        FreeDrawMode _free;
        ChallengeManager _challenge;
        SettingsUI _settings;

        public void Init(MainMenuUI menu, FreeDrawMode free, ChallengeManager challenge, SettingsUI settings)
        {
            _menu = menu;
            _free = free;
            _challenge = challenge;
            _settings = settings;
        }

        public void ShowSettings() => _settings.Show();

        void ExitModes()
        {
            if (_free.Active) _free.Exit();
            if (_challenge.Current != ChallengeManager.State.Inactive) _challenge.Exit();
        }

        public void ShowMainMenu()
        {
            ExitModes();
            _menu.SetVisible(true);
            CurrentScreen = GameScreen.MainMenu;
        }

        public void StartFreeDraw()
        {
            ExitModes();
            _menu.SetVisible(false);
            _free.Enter();
            CurrentScreen = GameScreen.FreeDraw;
        }

        public void StartChallenge()
        {
            ExitModes();
            _menu.SetVisible(false);
            _challenge.EnterSelect();
            CurrentScreen = GameScreen.Challenge;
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
            if (_settings.Visible) _settings.Hide();
            else if (CurrentScreen != GameScreen.MainMenu) ShowMainMenu();
        }
    }
}
