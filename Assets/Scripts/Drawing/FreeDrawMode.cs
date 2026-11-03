using System;
using UnityEngine;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Chế độ Tự do:
    /// - Nối thanh công cụ với DrawingManager.
    /// - Xòe tay giữ GameConfig.PalmClearHold giây = xóa hết.
    /// - Đang vẽ mà giữ yên (HoldDetector) → cắt phần rung, nhận dạng và nắn nét thành hình chuẩn.
    /// - Mỗi nét kết thúc đều được nhận dạng và phát sự kiện StrokeRecognized (cho bảng kiểm thử/ghi log).
    /// </summary>
    public class FreeDrawMode : MonoBehaviour
    {
        /// <summary>(kết quả, true nếu do giữ yên để nắn hình)</summary>
        public event Action<ShapeResult, bool> StrokeRecognized;

        DrawingManager _drawing;
        ToolbarUI _toolbar;
        ToastUI _toast, _shapeLabel;
        ShapeBeautifier _beautifier;
        Camera _cam;
        Action _onMenu;

        readonly ShapeRecognizer _recognizer = new ShapeRecognizer();
        readonly HoldDetector _hold = new HoldDetector(GameConfig.HoldRadius, GameConfig.HoldDuration);
        bool _endingByHold;

        float _palmTimer;
        bool _palmConsumed;   // đã xóa trong lần xòe tay này → chờ hạ tay

        public bool Active { get; private set; }
        public DrawingManager Drawing => _drawing;
        public ShapeRecognizer Recognizer => _recognizer;

        public void Init(DrawingManager drawing, ToolbarUI toolbar, ToastUI toast, ToastUI shapeLabel,
            ShapeBeautifier beautifier, Camera cam, Action onMenu)
        {
            _drawing = drawing;
            _toolbar = toolbar;
            _toast = toast;
            _shapeLabel = shapeLabel;
            _beautifier = beautifier;
            _cam = cam;
            _onMenu = onMenu;

            _toolbar.ColorSelected += i => _drawing.CurrentColor = GameConfig.Palette[i];
            _toolbar.WidthSelected += i => _drawing.CurrentWidth = GameConfig.BrushWidths[i];
            _toolbar.HoldSelected += s =>
            {
                GameConfig.HoldDuration = s;
                GameSettings.Current.holdDuration = s;
                GameSettings.Current.Save();
                _toast.Show($"Giữ yên {s:0.#} giây để nắn hình", 1.5f);
            };
            _toolbar.UndoClicked += () => _drawing.Undo();
            _toolbar.ClearClicked += ClearAll;
            _toolbar.SaveClicked += SavePng;
            _toolbar.MenuClicked += () => _onMenu?.Invoke();

            _drawing.StrokeStarted += _ => _hold.Reset();
            _drawing.StrokeEnded += OnStrokeEnded;

            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _drawing.CurrentWidth = GameConfig.BrushWidths[GameConfig.DefaultWidthIndex];
            _toolbar.AddMenuButton();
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
            _toast.Show($"Chế độ Tự do — giơ ngón trỏ để vẽ, giữ yên {GameConfig.HoldDuration:0.#}s cuối nét để nắn hình", 3f);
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
            UpdateHold();
        }

        // ------------------------------------------------------------------
        // Giữ yên để nắn hình
        // ------------------------------------------------------------------

        void UpdateHold()
        {
            var input = HandInput.Instance;
            var stroke = _drawing.CurrentStroke;
            if (input == null || stroke == null || input.Gesture != GestureType.Draw)
            {
                _hold.Reset();
                return;
            }
            _hold.Radius = GameConfig.HoldRadius;
            _hold.Duration = GameConfig.HoldDuration;
            bool fired = _hold.Update(input.WorldPosition, stroke.Count, Time.deltaTime);

            // Chỉ nắn khi nét đủ dài (tránh vừa đặt tay xuống đã bị nắn)
            float length = StrokeMath.PathLength(stroke.Points);
            if (length < GameConfig.HoldMinStrokeLength) return;

            if (_hold.Elapsed > GameConfig.HoldShowDelay)
                CursorView.ReportProgress(_hold.Progress, new Color(0.6f, 1f, 0.5f));
            if (fired) BeautifyCurrentStroke();
        }

        void BeautifyCurrentStroke()
        {
            var stroke = _drawing.CurrentStroke;
            // Cắt bỏ các điểm rung từ lúc bắt đầu giữ yên
            stroke.TrimTo(_hold.HoldStartIndex + 1);
            var result = _recognizer.Recognize(stroke.Points);

            _endingByHold = true;
            _drawing.EndStroke(requireRelease: true);   // phải thả ngón trỏ mới vẽ nét mới
            _endingByHold = false;
            _hold.Reset();

            Vector2 labelPos = _cam.WorldToScreenPoint(StrokeMath.Centroid(result.CleanPoints));
            if (result.IsRecognized)
            {
                stroke.RecognizedAs = result.Type.ToString();
                _beautifier.Morph(stroke, result);
                _shapeLabel.ShowAtScreen(result.DisplayName + " ✓", labelPos, GameConfig.ShapeLabelDuration,
                    new Color(0.6f, 1f, 0.6f));
            }
            else
            {
                _shapeLabel.ShowAtScreen("Không nhận ra hình", labelPos, GameConfig.ShapeLabelDuration,
                    new Color(1f, 0.8f, 0.5f));
            }
            StrokeRecognized?.Invoke(result, true);
        }

        void OnStrokeEnded(Stroke stroke)
        {
            if (!Active || _endingByHold) return;
            // Nét kết thúc bình thường: chỉ nhận dạng để thống kê, không nắn
            var result = _recognizer.Recognize(stroke.Points);
            StrokeRecognized?.Invoke(result, false);
        }

        // ------------------------------------------------------------------
        // Xóa bằng xòe tay, lưu ảnh
        // ------------------------------------------------------------------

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
            SoundFX.Instance?.Clear();
            _toast.Show("Đã xóa hết", 1.2f);
        }

        void SavePng()
        {
            string path = PngExporter.SaveCameraView(_cam);
            if (path != null) SoundFX.Instance?.Save();
            if (path != null) _toast.Show("Đã lưu ảnh:\n" + path, 5f, new Color(0.6f, 1f, 0.7f));
            else _toast.Show("Lưu ảnh thất bại (xem Console)", 3f, new Color(1f, 0.5f, 0.5f));
        }
    }
}
