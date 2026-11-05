using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Quản lý các nét vẽ theo input:
    /// - Bắt đầu nét khi cử chỉ = Draw và con trỏ không nằm trên giao diện.
    /// - Thêm điểm khi con trỏ di chuyển xa hơn GameConfig.MinPointDistance so với điểm cuối
    ///   (lọc bớt điểm thừa khi tay gần như đứng yên).
    /// - Kết thúc nét khi cử chỉ đổi khác Draw hoặc mất bàn tay.
    /// </summary>
    public class DrawingManager : MonoBehaviour
    {
        bool _inputEnabled;
        /// <summary>Bật/tắt vẽ theo input. Khi vừa bật phải thả cử chỉ Draw trước (tránh cú bấm nút bị vẽ luôn).</summary>
        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                if (value && !_inputEnabled) _waitRelease = true;
                _inputEnabled = value;
            }
        }
        public Color CurrentColor = Color.white;
        public float CurrentWidth = 0.12f;
        public int SortingOrder = 10;

        /// <summary>Bật vẽ mà không cần thả cử chỉ trước (dùng khi hết đếm ngược).</summary>
        public void EnableInputImmediately()
        {
            _inputEnabled = true;
            _waitRelease = false;
        }

        public event Action<Stroke> StrokeStarted;
        public event Action<Stroke> StrokePointAdded;
        public event Action<Stroke> StrokeEnded;
        public event Action Cleared;
        public event Action<Stroke> StrokeRemoved;

        public Transform Root => _root;

        /// <summary>Tăng mỗi khi nội dung bức vẽ thay đổi (để AI biết khi nào cần đoán lại).</summary>
        public int Version { get; private set; }

        void LateUpdate()
        {
            // Đếm điểm rẻ: chỉ so tổng số điểm + số nét
            int sig = _strokes.Count * 100003;
            foreach (var s in _strokes) sig += s.Count;
            if (sig != _lastSignature) { _lastSignature = sig; Version++; }
        }

        int _lastSignature;

        readonly List<Stroke> _strokes = new List<Stroke>();
        Stroke _current;
        bool _waitRelease;   // phải thả cử chỉ Draw rồi mới được bắt đầu nét mới
        Transform _root;

        public IReadOnlyList<Stroke> Strokes => _strokes;
        public Stroke CurrentStroke => _current;
        public bool IsDrawing => _current != null;

        void Awake()
        {
            _root = new GameObject("Strokes").transform;
            _root.SetParent(transform, false);
        }

        void Update()
        {
            var input = HandInput.Instance;
            if (input == null) return;
            if (!InputEnabled)
            {
                if (_current != null) EndStroke();
                return;
            }

            bool drawGesture = input.Gesture == GestureType.Draw && input.PointerVisible;
            Vector2 pos = input.WorldPosition;
            if (!drawGesture) _waitRelease = false;

            if (_current == null)
            {
                if (!drawGesture || _waitRelease) return;
                if (UIHitTest.IsBlocked(input.ScreenPosition))
                {
                    // Bắt đầu "vẽ" trên giao diện → bỏ qua tới khi thả cử chỉ
                    _waitRelease = true;
                    return;
                }
                BeginStroke(pos);
                return;
            }

            if (!drawGesture)
            {
                EndStroke();
                return;
            }
            if (UIHitTest.IsBlocked(input.ScreenPosition))
            {
                EndStroke(true);
                return;
            }
            if ((pos - _current.Last).sqrMagnitude > GameConfig.MinPointDistance * GameConfig.MinPointDistance)
            {
                _current.AddPoint(pos);
                StrokePointAdded?.Invoke(_current);
            }
        }

        public Stroke BeginStroke(Vector2 pos)
        {
            _current = new Stroke(_root, CurrentColor, CurrentWidth, SortingOrder, $"Stroke_{_strokes.Count}");
            _current.AddPoint(pos);
            _strokes.Add(_current);
            StrokeStarted?.Invoke(_current);
            return _current;
        }

        /// <summary>Kết thúc nét đang vẽ. requireRelease = true: phải thả cử chỉ mới vẽ nét mới.</summary>
        public void EndStroke(bool requireRelease = false)
        {
            if (_current == null) return;
            var s = _current;
            _current = null;
            s.EndTime = Time.time;
            if (requireRelease) _waitRelease = true;
            StrokeEnded?.Invoke(s);
        }

        /// <summary>Hoàn tác: hủy nét đang vẽ, hoặc xóa nét cuối cùng.</summary>
        public void Undo()
        {
            Stroke s = _current;
            if (s != null) _current = null;
            else if (_strokes.Count > 0) s = _strokes[_strokes.Count - 1];
            if (s == null) return;
            _strokes.Remove(s);
            StrokeRemoved?.Invoke(s);
            s.Destroy();
        }

        /// <summary>Thêm một nét hoàn chỉnh (ví dụ nét chuẩn sau khi nắn).</summary>
        public Stroke AddStroke(IList<Vector2> pts, Color color, float width)
        {
            var s = new Stroke(_root, color, width, SortingOrder, $"Stroke_{_strokes.Count}");
            s.SetPoints(pts);
            s.EndTime = Time.time;
            _strokes.Add(s);
            return s;
        }

        /// <summary>Nét tạm (không nằm trong danh sách, không hoàn tác được) — dùng cho hiệu ứng.</summary>
        public Stroke CreateDetachedStroke(IList<Vector2> pts, Color color, float width)
        {
            var s = new Stroke(_root, color, width, SortingOrder, "TempStroke");
            s.SetPoints(pts);
            return s;
        }

        /// <summary>Xóa một nét cụ thể (không phải nét đang vẽ).</summary>
        public void RemoveStroke(Stroke s)
        {
            if (s == null || s == _current) return;
            if (_strokes.Remove(s))
            {
                StrokeRemoved?.Invoke(s);
                s.Destroy();
            }
        }

        public void ClearAll()
        {
            _current = null;
            foreach (var s in _strokes) s.Destroy();
            _strokes.Clear();
            Cleared?.Invoke();
        }

        public void SetAllVisible(bool visible)
        {
            foreach (var s in _strokes) s.SetVisible(visible);
        }
    }
}
