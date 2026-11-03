using UnityEngine;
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
        ToastUI _toast;

        public void Init(MainMenuUI menu, FreeDrawMode free, ToastUI toast)
        {
            _menu = menu;
            _free = free;
            _toast = toast;
        }

        public void ShowMainMenu()
        {
            if (_free.Active) _free.Exit();
            _menu.SetVisible(true);
            CurrentScreen = GameScreen.MainMenu;
        }

        public void StartFreeDraw()
        {
            _menu.SetVisible(false);
            _free.Enter();
            CurrentScreen = GameScreen.FreeDraw;
        }

        public void StartChallenge()
        {
            _toast.Show("Chế độ Vẽ theo mẫu sẽ có ở Phase 4", 2f);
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
