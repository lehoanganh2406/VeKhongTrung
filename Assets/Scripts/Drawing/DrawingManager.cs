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
    /// - HAI TAY (MultiHand, chế độ Tự do): mỗi khe tay của HandInput có nét đang vẽ riêng → hai tay vẽ cùng lúc.
    ///   Tắt MultiHand (các chế độ khác) → chỉ tay chính vẽ, như trước.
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
                if (value && !_inputEnabled) _waitRelease[0] = _waitRelease[1] = true;
                _inputEnabled = value;
            }
        }
        public Color CurrentColor = Color.white;
        public float CurrentWidth = 0.12f;
        public int SortingOrder = 10;
        /// <summary>Cho phép mỗi bàn tay vẽ một nét cùng lúc (Tự do). Tắt → chỉ tay chính.</summary>
        public bool MultiHand;

        /// <summary>Bật vẽ mà không cần thả cử chỉ trước (dùng khi hết đếm ngược).</summary>
        public void EnableInputImmediately()
        {
            _inputEnabled = true;
            _waitRelease[0] = _waitRelease[1] = false;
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

        const int Slots = HandInput.MaxHands;
        readonly List<Stroke> _strokes = new List<Stroke>();
        readonly Stroke[] _active = new Stroke[Slots];      // nét đang vẽ của từng khe tay
        readonly bool[] _waitRelease = new bool[Slots];     // phải thả cử chỉ Draw rồi mới được bắt đầu nét mới
        int _lastSlot;                                      // khe bắt đầu nét gần nhất
        Transform _root;

        public IReadOnlyList<Stroke> Strokes => _strokes;
        /// <summary>Nét đang vẽ bắt đầu gần nhất (một tay: nét đang vẽ duy nhất).</summary>
        public Stroke CurrentStroke => _active[_lastSlot] ?? _active[1 - _lastSlot];
        /// <summary>Khe tay của CurrentStroke.</summary>
        public int CurrentStrokeSlot => _active[_lastSlot] != null ? _lastSlot : 1 - _lastSlot;
        public bool IsDrawing => _active[0] != null || _active[1] != null;
        public bool IsActive(Stroke s) => s != null && (_active[0] == s || _active[1] == s);
        public Stroke ActiveStroke(int slot) => _active[slot];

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
                if (IsDrawing) EndStroke();
                return;
            }
            bool multi = MultiHand && input.TwoHandsActive;
            for (int slot = 0; slot < Slots; slot++)
            {
                var hand = input.Hands[slot];
                bool allowed = multi || slot == input.PrimarySlot;
                UpdateSlot(slot, allowed && hand.Drawing, hand.Fresh, hand.WorldPosition, hand.ScreenPosition);
            }
        }

        void UpdateSlot(int slot, bool drawGesture, bool freshHand, Vector2 pos, Vector2 screen)
        {
            if (!drawGesture) _waitRelease[slot] = false;
            // Khe vừa nhận một bàn tay khác → không nối nét của tay cũ sang tay mới
            if (freshHand && _active[slot] != null) EndStroke(slot);

            var current = _active[slot];
            if (current == null)
            {
                if (!drawGesture || _waitRelease[slot]) return;
                if (UIHitTest.IsBlocked(screen))
                {
                    // Bắt đầu "vẽ" trên giao diện → bỏ qua tới khi thả cử chỉ
                    _waitRelease[slot] = true;
                    return;
                }
                BeginStroke(slot, pos);
                return;
            }

            if (!drawGesture)
            {
                EndStroke(slot);
                return;
            }
            if (UIHitTest.IsBlocked(screen))
            {
                EndStroke(slot, true);
                return;
            }
            if ((pos - current.Last).sqrMagnitude > GameConfig.MinPointDistance * GameConfig.MinPointDistance)
            {
                current.AddPoint(pos);
                StrokePointAdded?.Invoke(current);
            }
        }

        /// <summary>Bắt đầu nét cho tay chính.</summary>
        public Stroke BeginStroke(Vector2 pos) => BeginStroke(HandInput.Instance != null ? HandInput.Instance.PrimarySlot : 0, pos);

        public Stroke BeginStroke(int slot, Vector2 pos)
        {
            if (_active[slot] != null) EndStroke(slot);
            var s = new Stroke(_root, CurrentColor, CurrentWidth, SortingOrder, $"Stroke_{_strokes.Count}");
            s.AddPoint(pos);
            _strokes.Add(s);
            _active[slot] = s;
            _lastSlot = slot;
            StrokeStarted?.Invoke(s);
            return s;
        }

        /// <summary>Kết thúc MỌI nét đang vẽ. requireRelease = true: phải thả cử chỉ mới vẽ nét mới.</summary>
        public void EndStroke(bool requireRelease = false)
        {
            for (int slot = 0; slot < Slots; slot++) EndStroke(slot, requireRelease);
        }

        /// <summary>Kết thúc nét đang vẽ của một tay.</summary>
        public void EndStroke(int slot, bool requireRelease = false)
        {
            var s = _active[slot];
            if (s == null) return;
            if (requireRelease) _waitRelease[slot] = true;
            _active[slot] = null;
            s.EndTime = Time.time;
            StrokeEnded?.Invoke(s);
        }

        /// <summary>Hoàn tác: hủy nét đang vẽ, hoặc xóa nét cuối cùng.</summary>
        public void Undo()
        {
            Stroke s = CurrentStroke;
            if (s != null) _active[CurrentStrokeSlot] = null;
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
            if (s == null || IsActive(s)) return;
            if (_strokes.Remove(s))
            {
                StrokeRemoved?.Invoke(s);
                s.Destroy();
            }
        }

        public void ClearAll()
        {
            _active[0] = _active[1] = null;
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
