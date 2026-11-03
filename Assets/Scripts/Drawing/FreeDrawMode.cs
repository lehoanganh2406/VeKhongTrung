using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Chế độ Tự do: nối thanh công cụ với DrawingManager, xử lý "xòe tay giữ 1s = xóa hết".
    /// </summary>
    public class FreeDrawMode : MonoBehaviour
    {
        DrawingManager _drawing;
        ToolbarUI _toolbar;
        ToastUI _toast;
        Camera _cam;
        System.Action _onMenu;

        float _palmTimer;
        bool _palmConsumed;   // đã xóa trong lần xòe tay này → chờ hạ tay

        public bool Active { get; private set; }
        public DrawingManager Drawing => _drawing;

        public void Init(DrawingManager drawing, ToolbarUI toolbar, ToastUI toast, Camera cam, System.Action onMenu)
        {
            _drawing = drawing;
            _toolbar = toolbar;
            _toast = toast;
            _cam = cam;
            _onMenu = onMenu;

            _toolbar.ColorSelected += i => _drawing.CurrentColor = GameConfig.Palette[i];
            _toolbar.WidthSelected += i => _drawing.CurrentWidth = GameConfig.BrushWidths[i];
            _toolbar.HoldSelected += s =>
            {
                GameConfig.HoldDuration = s;
                _toast.Show($"Giữ yên {s:0.#} giây để nắn hình", 1.5f);
            };
            _toolbar.UndoClicked += () => _drawing.Undo();
            _toolbar.ClearClicked += ClearAll;
            _toolbar.SaveClicked += SavePng;
            _toolbar.MenuClicked += () => _onMenu?.Invoke();

            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _drawing.CurrentWidth = GameConfig.BrushWidths[GameConfig.DefaultWidthIndex];
            _toolbar.SetSelectedColor(GameConfig.DefaultColorIndex);
            _toolbar.SetSelectedWidth(GameConfig.DefaultWidthIndex);
            _toolbar.SetSelectedHold(GameConfig.HoldDuration);
            _toolbar.SetVisible(false);
        }

        public void Enter()
        {
            Active = true;
            _drawing.ClearAll();
            _drawing.InputEnabled = true;
            _toolbar.SetVisible(true);
            _toast.Show("Chế độ Tự do — giơ ngón trỏ để vẽ", 2f);
        }

        public void Exit()
        {
            Active = false;
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            _toolbar.SetVisible(false);
        }

        void Update()
        {
            if (!Active) return;
            UpdatePalmClear();
        }

        /// <summary>Xòe tay (palm) liên tục GameConfig.PalmClearHold giây → xóa hết.</summary>
        void UpdatePalmClear()
        {
            var input = HandInput.Instance;
            bool palm = input != null && input.Gesture == GestureType.Palm;
            if (!palm)
            {
                _palmTimer = 0f;
                _palmConsumed = false;
                return;
            }
            if (_palmConsumed) return;
            _palmTimer += Time.deltaTime;
            CursorView.ReportProgress(_palmTimer / GameConfig.PalmClearHold, new Color(1f, 0.85f, 0.2f));
            if (_palmTimer >= GameConfig.PalmClearHold)
            {
                _palmConsumed = true;
                ClearAll();
            }
        }

        void ClearAll()
        {
            _drawing.ClearAll();
            _toast.Show("Đã xóa hết", 1.2f);
        }

        void SavePng()
        {
            string path = PngExporter.SaveCameraView(_cam);
            if (path != null) _toast.Show("Đã lưu ảnh:\n" + path, 5f, new Color(0.6f, 1f, 0.7f));
            else _toast.Show("Lưu ảnh thất bại (xem Console)", 3f, new Color(1f, 0.5f, 0.5f));
        }
    }
}
