using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Chế độ Tự do:
    /// - Nối thanh công cụ với DrawingManager; xòe tay giữ 1s = xóa hết.
    /// - GOM NHÓM NÉT: các nét vẽ liên tiếp kể từ lần nắn/xóa gần nhất, cách nhau không quá
    ///   GameConfig.StrokeGroupTimeout giây, thuộc cùng một nhóm (một chữ có thể nhiều nét: A, E, đ, ô...).
    /// - Đang vẽ mà giữ yên (HoldDetector) → cắt phần rung, nhận dạng CẢ NHÓM bằng RecognitionPipeline,
    ///   nắn thành nét chuẩn (đúng vị trí, kích thước khung bao) + nhãn "Chữ A" trong 1.5 giây.
    /// - Nhóm hết hạn (không vẽ thêm) cũng được nhận dạng (không nắn) để thống kê / bảng kiểm thử F1.
    /// - Chế độ Dạy mẫu: tắt nắn hình, giữ nguyên các nét để lưu làm mẫu.
    /// - HAI TAY (nút "2 tay", GameSettings.twoHands): camera thấy hai bàn tay → mỗi tay vẽ một nét cùng lúc
    ///   (DrawingManager.MultiHand). Giữ yên để nắn áp dụng cho nét bắt đầu gần nhất; nét của tay kia đang vẽ dở
    ///   không bị nắn theo mà chuyển sang nhóm sau.
    /// </summary>
    public class FreeDrawMode : MonoBehaviour
    {
        /// <summary>(kết quả, true nếu do giữ yên để nắn)</summary>
        public event Action<RecognitionResult, bool> GroupRecognized;
        /// <summary>Phát ra khi bấm Lưu ảnh (để thêm vào Bộ sưu tập 3D).</summary>
        public event Action<List<List<Vector2>>> DrawingSaved;

        DrawingManager _drawing;
        ToolbarUI _toolbar;
        ToastUI _toast, _shapeLabel;
        ShapeBeautifier _beautifier;
        Camera _cam;
        Action _onMenu;

        readonly HoldDetector _hold = new HoldDetector(GameConfig.HoldRadius, GameConfig.HoldDuration);
        readonly List<Stroke> _group = new List<Stroke>();
        float _lastStrokeEnd;
        bool _endingByHold;

        float _palmTimer;
        bool _palmConsumed;   // đã xóa trong lần xòe tay này → chờ hạ tay

        public bool Active { get; private set; }
        /// <summary>Đang dạy mẫu: không nắn, không tự kết thúc nhóm.</summary>
        public bool TeachMode { get; set; }
        public DrawingManager Drawing => _drawing;
        public ToolbarUI Toolbar => _toolbar;
        public ToastUI Toast => _toast;
        public IReadOnlyList<Stroke> CurrentGroup => _group;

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

            _drawing.StrokeStarted += OnStrokeStarted;
            _drawing.StrokeEnded += OnStrokeEnded;
            _drawing.StrokeRemoved += s => _group.Remove(s);
            _drawing.Cleared += () => _group.Clear();

            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _drawing.CurrentWidth = GameConfig.BrushWidths[GameConfig.DefaultWidthIndex];
            _toolbar.SetSelectedColor(GameConfig.DefaultColorIndex);
            _toolbar.SetSelectedWidth(GameConfig.DefaultWidthIndex);
            _toolbar.SetSelectedHold(GameConfig.HoldDuration);
            _toolbar.SetVisible(false);
        }

        DwellButton _autoBtn, _kindBtn, _aiBtn, _twoHandsBtn;

        /// <summary>
        /// Thêm các nút nhận dạng: bật/tắt "Tự nhận dạng" (giữ yên để nắn), chọn loại nhận dạng
        /// (Hình / Chữ / Cả hai), mở bảng "Dạy mẫu". Cuối cùng thêm nút "Menu".
        /// </summary>
        public void FinishToolbar(Action onTeach, Action onToggleAi = null)
        {
            _autoBtn = _toolbar.AddButton("AutoRecognize", "magic", "Tự nhận", () =>
            {
                var st = GameSettings.Current;
                st.autoRecognize = !st.autoRecognize;
                st.Save();
                _toast.Show(st.autoRecognize ? "Đã BẬT tự nhận dạng: giữ yên cuối nét để nắn" : "Đã TẮT tự nhận dạng", 1.5f);
            });
            _kindBtn = _toolbar.AddButton("RecognizeKind", "both", "Cả hai", () =>
            {
                var st = GameSettings.Current;
                st.recognizeKind = (RecognizeKind)(((int)st.recognizeKind + 1) % 3);
                st.Save();
                _toast.Show("Nhận dạng: " + KindName(st.recognizeKind), 1.5f);
            });
            if (onTeach != null) _toolbar.AddButton("Teach", "teach", "Dạy mẫu", onTeach);
            if (onToggleAi != null) _aiBtn = _toolbar.AddButton("AiGuess", "ai", "AI đoán", onToggleAi);
            _twoHandsBtn = _toolbar.AddButton("TwoHands", "hand", "2 tay", () =>
            {
                var st = GameSettings.Current;
                st.twoHands = !st.twoHands;
                st.Save();
                ApplyTwoHands();
                _toast.Show(st.twoHands ? "Đã BẬT vẽ hai tay: giơ cả hai ngón trỏ trước camera" : "Đã TẮT vẽ hai tay", 2f);
            });
            _toolbar.AddMenuButton();
            GameSettings.Changed += RefreshRecognitionButtons;
            RefreshRecognitionButtons();
        }

        void OnDestroy() => GameSettings.Changed -= RefreshRecognitionButtons;

        public static string KindName(RecognizeKind k) =>
            k == RecognizeKind.Shapes ? "Hình" : k == RecognizeKind.Letters ? "Chữ" : "Cả hai";

        void RefreshRecognitionButtons()
        {
            if (_autoBtn == null) return;
            var st = GameSettings.Current;
            _autoBtn.Selected = st.autoRecognize;
            if (_aiBtn != null) _aiBtn.Selected = st.aiGuess;
            if (_twoHandsBtn != null) _twoHandsBtn.Selected = st.twoHands;
            UIFactory.SetIcon(_kindBtn, st.recognizeKind == RecognizeKind.Shapes ? "shape"
                : st.recognizeKind == RecognizeKind.Letters ? "letter" : "both");
            _kindBtn.SetLabel(KindName(st.recognizeKind));
        }

        public void Enter()
        {
            Active = true;
            _drawing.ClearAll();
            _drawing.CurrentColor = GameConfig.Palette[GameConfig.DefaultColorIndex];
            _toolbar.SetSelectedColor(GameConfig.DefaultColorIndex);
            _drawing.InputEnabled = true;
            ApplyTwoHands();
            _toolbar.SetVisible(true);
            _toast.Show(Application.isMobilePlatform
                ? $"Chạm để vẽ — viết chữ hoặc vẽ hình rồi giữ yên {GameConfig.HoldDuration:0.#}s để nắn"
                : $"Giơ ngón trỏ để vẽ — viết chữ hoặc vẽ hình rồi giữ yên {GameConfig.HoldDuration:0.#}s để nắn", 3f);
        }

        public void Exit()
        {
            Active = false;
            TeachMode = false;
            _drawing.InputEnabled = false;
            _drawing.MultiHand = false;
            HandInput.WantTwoHands = false;
            _drawing.ClearAll();
            _toolbar.SetVisible(false);
        }

        /// <summary>Bật/tắt vẽ hai tay theo cài đặt (nguồn camera chỉ tìm tay thứ hai khi bật).</summary>
        void ApplyTwoHands()
        {
            bool on = Active && GameSettings.Current.twoHands;
            _drawing.MultiHand = on;
            HandInput.WantTwoHands = on;
        }

        void Update()
        {
            if (!Active) return;
            UpdatePalmClear();
            UpdateHold();
            UpdateGroupTimeout();
        }

        // ------------------------------------------------------------------ gom nhóm nét

        void OnStrokeStarted(Stroke s)
        {
            _hold.Reset();
            if (!Active) return;
            // Nét mới đến quá muộn → nhóm cũ đã xong
            if (!TeachMode && _group.Count > 0 && Time.time - _lastStrokeEnd > GameConfig.StrokeGroupTimeout)
                FinalizeGroup();
            _group.Add(s);
        }

        void OnStrokeEnded(Stroke s)
        {
            if (!Active || _endingByHold) return;
            _lastStrokeEnd = Time.time;
        }

        void UpdateGroupTimeout()
        {
            if (TeachMode || _drawing.IsDrawing || _group.Count == 0) return;
            if (Time.time - _lastStrokeEnd > GameConfig.StrokeGroupTimeout) FinalizeGroup();
        }

        /// <summary>Nhóm kết thúc mà không giữ yên: chỉ nhận dạng (để thống kê / kiểm thử), không nắn.</summary>
        void FinalizeGroup()
        {
            var result = RecognizeGroup();
            _group.Clear();
            if (result != null) GroupRecognized?.Invoke(result, false);
        }

        RecognitionResult RecognizeGroup()
        {
            var strokes = CollectPoints(_group);
            if (strokes.Count == 0) return null;
            return RecognitionPipeline.Shared.Recognize(strokes, GameSettings.Current.recognizeKind);
        }

        /// <summary>Bỏ nhóm hiện tại (ví dụ sau khi lưu mẫu) mà không nhận dạng.</summary>
        public void DiscardGroup() => _group.Clear();

        // ------------------------------------------------------------------ giữ yên để nắn

        void UpdateHold()
        {
            var input = HandInput.Instance;
            var stroke = _drawing.CurrentStroke;
            // Tay đang vẽ nét gần nhất (hai tay: có thể không phải tay chính)
            var hand = input != null && stroke != null ? input.Hands[_drawing.CurrentStrokeSlot] : null;
            if (TeachMode || !GameSettings.Current.autoRecognize || hand == null || !hand.Drawing)
            {
                _hold.Reset();
                return;
            }
            _hold.Radius = GameConfig.HoldRadius;
            _hold.Duration = GameConfig.HoldDuration;
            bool fired = _hold.Update(hand.WorldPosition, stroke.Count, Time.deltaTime);

            // Chỉ nắn khi nhóm đủ dài (tránh vừa đặt tay xuống đã bị nắn)
            float length = 0f;
            foreach (var s in _group) length += s.Length;
            if (length < GameConfig.HoldMinStrokeLength) return;

            if (_hold.Elapsed > GameConfig.HoldShowDelay)
                CursorView.ReportProgress(_hold.Progress, new Color(0.6f, 1f, 0.5f));
            if (fired) BeautifyGroup();
        }

        void BeautifyGroup()
        {
            var stroke = _drawing.CurrentStroke;
            int slot = _drawing.CurrentStrokeSlot;
            // Cắt bỏ các điểm rung từ lúc bắt đầu giữ yên
            stroke.TrimTo(_hold.HoldStartIndex + 1);
            _endingByHold = true;
            _drawing.EndStroke(slot, requireRelease: true);   // phải thả ngón tay mới vẽ nét mới
            _endingByHold = false;
            _hold.Reset();

            // Nét tay kia đang vẽ dở → không nắn, để sang nhóm sau
            var pending = _group.FindAll(_drawing.IsActive);
            _group.RemoveAll(_drawing.IsActive);
            var result = RecognizeGroup();
            var members = new List<Stroke>(_group);
            _group.Clear();
            _group.AddRange(pending);
            if (result == null) return;

            Rect bounds = RecognitionPipeline.BoundsOf(result.IsRecognized ? result.Canonical : CollectPoints(members));
            Vector2 labelPos = _cam.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.yMax + 0.5f, 0f));
            if (result.IsRecognized)
            {
                var created = _beautifier.MorphGroup(_drawing, members, result.Canonical);
                foreach (var s in created) s.RecognizedAs = result.Id;
                _shapeLabel.ShowAtScreen(result.Display + " ✓", labelPos, GameConfig.ShapeLabelDuration, new Color(0.6f, 1f, 0.6f));
            }
            else
            {
                _shapeLabel.ShowAtScreen("Chưa nhận ra, thử lại nhé!", labelPos, GameConfig.ShapeLabelDuration, new Color(1f, 0.8f, 0.5f));
            }
            GroupRecognized?.Invoke(result, true);
        }

        public static List<List<Vector2>> CollectPoints(IEnumerable<Stroke> strokes)
        {
            var r = new List<List<Vector2>>();
            foreach (var s in strokes) if (s != null && s.IsAlive && s.Count > 0) r.Add(s.Points);
            return r;
        }

        // ------------------------------------------------------------------ xóa bằng xòe tay, lưu ảnh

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

        public void ClearAll()
        {
            _drawing.ClearAll();
            SoundFX.Instance?.Clear();
            _toast.Show("Đã xóa hết", 1.2f);
        }

        void SavePng()
        {
            string path = PngExporter.SaveCameraView(_cam);
            if (path != null) SoundFX.Instance?.Save();
            if (path != null) DrawingSaved?.Invoke(CollectPoints(_drawing.Strokes));
            // Điện thoại: đường dẫn dài và người dùng không mở được thư mục → chỉ báo tên file + kích thước
            if (path != null && Application.isMobilePlatform)
                _toast.Show($"Đã lưu tranh ({Screen.width}×{Screen.height}) vào bộ nhớ ứng dụng:\n{System.IO.Path.GetFileName(path)}",
                    4f, new Color(0.6f, 1f, 0.7f));
            else if (path != null) _toast.Show($"Đã lưu ảnh {Screen.width}×{Screen.height}:\n" + path, 5f, new Color(0.6f, 1f, 0.7f));
            else _toast.Show("Lưu ảnh thất bại (xem Console)", 3f, new Color(1f, 0.5f, 0.5f));
        }
    }
}
