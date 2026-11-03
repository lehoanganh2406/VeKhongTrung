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

        public void Init(MainMenuUI menu, FreeDrawMode free, ChallengeManager challenge)
        {
            _menu = menu;
            _free = free;
            _challenge = challenge;
        }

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
            if (InputCompat.KeyDown(KeyCode.Escape) && CurrentScreen != GameScreen.MainMenu) ShowMainMenu();
        }
    }
}
