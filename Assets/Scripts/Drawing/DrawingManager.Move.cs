using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// DI CHUYỂN / PHÓNG TO (chỉ bật ở Tự do: AllowMove).
    /// - NHÃN DÁN: dán xong nhãn được CHỌN (khung tím + chấm tím ở góc). Kéo thân nhãn = di chuyển; kéo chấm góc = phóng to /
    ///   thu nhỏ (giữ tỉ lệ, tâm đứng yên); HAI NGÓN trên nhãn = phóng to + xoay + dời theo hai ngón; cuộn chuột trên nhãn =
    ///   phóng to (desktop). Nhãn chưa chọn: nhấn giữ để nhấc (như nét), hoặc ở chế độ dán chạm vào là kéo luôn.
    /// - NÉT VẼ: NHẤN GIỮ YÊN (LongPressTime) trên một nét → "nhấc" cả HÌNH chứa nét đó (các nét dính nhau, MoveGroupGap)
    ///   rồi kéo đi; thả = đặt xuống. Nét tạm sinh ra lúc nhấn bị hủy (không tính là nét vẽ).
    /// - THÙNG RÁC (góc dưới phải tờ giấy, chỉ hiện khi đang chọn / kéo): kéo nhãn hoặc hình vào → thùng phóng to đỏ lên, thả =
    ///   XÓA; đang chọn nhãn mà chạm thùng rác = xóa nhãn đó. Riêng ở CHẾ ĐỘ DÁN (nhãn đang "cầm" theo con trỏ) chạm thùng
    ///   rác = THÔI DÁN (thoát chế độ dán + bỏ chọn), KHÔNG xóa nhãn vừa dán. Xóa nhãn = ẩn + DeleteOp; xóa hình = EraseOp (như tẩy cả nét) →
    ///   Hoàn tác đưa lại đúng chỗ cũ (vị trí TRƯỚC khi kéo vào thùng).
    /// - CHẠM 2 LẦN (DoubleTapTime / DoubleTapRadius) vào nhãn hoặc hình → CHỌN nó (khung tím + chấm góc), ngón thứ hai vẫn đang chạm thì
    ///   kéo luôn. Đang chọn: kéo = di chuyển, kéo chấm góc = phóng to / thu nhỏ, HAI NGÓN Ở BẤT KỲ ĐÂU = phóng to + xoay + dời thứ đang chọn
    ///   (như các app vẽ), lăn chuột trong khung = phóng to; chạm ra ngoài = bỏ chọn (không vẽ chấm). Chấm nhỏ của lần chạm đầu bị xóa.
    ///   Hình (nhiều nét dính nhau) đổi cỡ / xoay = biến đổi điểm + độ dày nét từ ẢNH CHỤP lúc bắt đầu → MoveOp lưu ảnh chụp để Hoàn tác.
    /// - Mỗi lần kéo / đổi cỡ = MỘT MoveOp (Stamp = ++_serial) → Hoàn tác theo đúng thứ tự với nét / tô / tẩy / dán.
    ///   Màu đã TÔ nằm trên lớp ảnh (FillLayer) nên không đi theo nét khi kéo.
    /// </summary>
    public partial class DrawingManager
    {
        /// <summary>Cho phép nhấn giữ kéo nét / nhãn, chọn và đổi cỡ nhãn (Tự do). Tắt ở các chế độ chấm điểm / thi đấu.</summary>
        public bool AllowMove
        {
            get => _allowMove;
            set
            {
                if (value == _allowMove) return;
                _allowMove = value;
                if (!value) { CancelDrag(); EndPinch(); Deselect(); }
            }
        }
        bool _allowMove;

        /// <summary>Vừa nhấc một nét / nhãn lên để kéo (âm thanh, rung).</summary>
        public event Action PickedUp;
        /// <summary>Vừa bỏ một nhãn / hình vào thùng rác.</summary>
        public event Action ItemDeleted;
        /// <summary>Đang dán mà chạm thùng rác → thôi dán (FreeDrawMode tắt chế độ dán, báo cho bé).</summary>
        public event Action StampCancelled;
        /// <summary>Vừa CHỌN một nhãn / hình bằng chạm 2 lần (FreeDrawMode nhắc cách kéo, phóng to).</summary>
        public event Action Selected;
        /// <summary>Vừa đổi lớp thứ đang chọn: true = lên trên cùng, false = xuống dưới cùng.</summary>
        public event Action<bool> LayerChanged;

        /// <summary>Đổi lớp (Lên trên cùng / Xuống dưới cùng): lưu lớp CŨ của mọi nét (theo Serial) + nhãn để Hoàn tác.</summary>
        class LayerOp
        {
            public int Stamp;
            public Dictionary<int, int> StrokeLayers = new Dictionary<int, int>();
            public Dictionary<StickerOp, int> StickerLayers = new Dictionary<StickerOp, int>();
            public int PrevLayer;
        }

        readonly List<LayerOp> _layerOps = new List<LayerOp>();
        SpriteRenderer _frontBtn, _backBtn;

        class DeleteOp
        {
            public int Stamp;
            public StickerOp Sticker;
        }

        readonly List<DeleteOp> _stickerDeletes = new List<DeleteOp>();
        SpriteRenderer _trashBg, _trashIcon;
        bool _overTrash;
        /// <summary>Thứ đang kéo nằm trên thùng rác (thả = xóa).</summary>
        public bool OverTrash => _overTrash;
        /// <summary>Thùng rác đang hiện (đang chọn nhãn / đang kéo).</summary>
        public bool TrashVisible => AllowMove && (IsDragging || _pinching || HasSelection || _stamper);

        /// <summary>Điểm `w` (world) nằm trên thùng rác đang hiện (bóng nhãn ẩn đi khi rê lên thùng).</summary>
        public bool IsOverTrash(Vector2 w) => TrashVisible && TrashHit(w);

        /// <summary>
        /// Chạm thùng rác: đang dán → THÔI DÁN (giữ mọi nhãn đã dán); không thì xóa nhãn đang chọn. Trả true nếu có xử lý.
        /// </summary>
        public bool TapTrash()
        {
            if (!AllowMove) return false;
            if (_stamper)
            {
                Deselect();
                StampCancelled?.Invoke();
                if (_stamper) Stamper = false;   // không ai nghe sự kiện (test) → tự tắt
                UpdateSelectionFrame();
                return true;
            }
            return DeleteSelected();
        }

        /// <summary>Tâm thùng rác: góc dưới phải tờ giấy, lùi vào trong.</summary>
        public Vector2 TrashPosition
        {
            get
            {
                var r = Paper;
                float m = GameConfig.TrashSize * 0.5f + 0.3f;
                return new Vector2(r.xMax - m, r.yMin + m);
            }
        }

        bool TrashHit(Vector2 w) => Vector2.Distance(w, TrashPosition) <= GameConfig.TrashSize * 0.65f;

        struct StickerPose
        {
            public Vector3 Pos;
            public float Scale, Angle;
        }

        class MoveOp
        {
            public int Stamp;
            public List<int> StrokeSerials;   // nét được kéo (tra theo Serial: Hoàn tác tẩy dựng lại nét cũ với Serial cũ)
            public Vector2 Delta;
            public StickerOp Sticker;
            public StickerPose Before, After;
            public List<List<Vector2>> BeforePts;   // nét: ảnh chụp điểm + độ dày TRƯỚC khi đổi cỡ / xoay (null = chỉ dời Delta)
            public List<float> BeforeW;
            public float Time;                // để gộp các nấc cuộn chuột liên tiếp thành một thao tác
        }

        readonly List<MoveOp> _moveOps = new List<MoveOp>();

        enum DragKind { None, Move, Resize }

        DragKind _drag;
        int _dragSlot = -1;                   // -1 = kéo bằng code (test)
        Vector2 _dragLast, _dragDelta;
        List<Stroke> _dragStrokes;
        StickerOp _dragSticker;
        StickerPose _dragBefore;
        Rect _dragBounds;                     // khung của thứ đang kéo lúc bắt đầu (giữ tâm trong giấy)
        float _resizeStartDist, _resizeStartScale;

        float _dragScale = 1f;                // đổi cỡ HÌNH bằng chấm góc

        StickerOp _selected;
        List<Stroke> _selStrokes;             // HÌNH đang chọn (các nét dính nhau)
        bool HasStickerSelection => _selected != null && _selected.Go != null;
        bool HasStrokeSelection
        {
            get
            {
                if (_selStrokes == null) return false;
                foreach (var s in _selStrokes) if (s != null && s.IsAlive && _strokes.Contains(s)) return true;
                return false;
            }
        }
        public bool HasSelection => HasStickerSelection || HasStrokeSelection;
        public GameObject SelectedSticker => HasStickerSelection ? _selected.Go : null;
        /// <summary>Số nét của HÌNH đang chọn (0 = không chọn hình).</summary>
        public int SelectedStrokeCount => HasStrokeSelection ? LiveSel().Count : 0;
        public bool IsDragging => _drag != DragKind.None;

        // chạm 2 lần
        float _tapTime = -10f;
        Vector2 _tapPos;
        Stroke _tapDot;                       // chấm nhỏ lần chạm đầu vẽ ra (xóa khi thành chạm 2 lần)
        readonly bool[] _pendingDeselect = new bool[HandInput.MaxHands];

        // ảnh chụp hình lúc bắt đầu đổi cỡ / pinch
        List<List<Vector2>> _snapPts;
        List<float> _snapW;
        Rect _snapBounds;
        Vector2 _snapCenter;

        // nhấn giữ: mỗi khe tay
        readonly float[] _pressTime = new float[HandInput.MaxHands];
        readonly Vector2[] _pressPos = new Vector2[HandInput.MaxHands];
        readonly bool[] _pressArmed = new bool[HandInput.MaxHands];

        // hai ngón
        bool _pinching;
        StickerOp _pinchSticker;
        List<Stroke> _pinchStrokes;
        float _pinchStartDist, _pinchStartAngle, _pinchStartScale, _pinchStartRot;
        Vector2 _pinchStartMid;
        Vector3 _pinchStartPos;
        StickerPose _pinchBefore;

        Stroke _frame;
        SpriteRenderer _handle;

        // ------------------------------------------------------------------ chọn nhãn

        public void Deselect()
        {
            _selected = null;
            _selStrokes = null;
            UpdateSelectionFrame();
        }

        void Select(StickerOp op)
        {
            _selected = op;
            _selStrokes = null;
            UpdateSelectionFrame();
        }

        void SelectStrokes(List<Stroke> group)
        {
            _selected = null;
            _selStrokes = group;
            UpdateSelectionFrame();
        }

        /// <summary>Các nét còn sống của hình đang chọn.</summary>
        List<Stroke> LiveSel()
        {
            var list = new List<Stroke>();
            if (_selStrokes != null)
                foreach (var s in _selStrokes) if (s != null && s.IsAlive && _strokes.Contains(s)) list.Add(s);
            return list;
        }

        /// <summary>Chọn nhãn vừa dán (gọi sau PlaceSticker).</summary>
        public void SelectLastSticker()
        {
            if (AllowMove && _stickers.Count > 0) Select(_stickers[_stickers.Count - 1]);
        }

        // ------------------------------------------------------------------ chạm trúng

        /// <summary>Nhãn trên cùng chứa điểm `w` (tính cả xoay / phóng to), thêm lề `pad` (world).</summary>
        StickerOp StickerAt(Vector2 w, float pad = 0.06f)
        {
            for (int i = _stickers.Count - 1; i >= 0; i--)
            {
                var op = _stickers[i];
                if (op.Go == null || op.Deleted || !op.Go.activeInHierarchy) continue;
                var sr = op.Go.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                var b = sr.sprite.bounds;
                Vector2 local = op.Go.transform.InverseTransformPoint(w);
                float padLocal = pad / Mathf.Max(0.001f, Mathf.Abs(op.Go.transform.lossyScale.x));
                if (Mathf.Abs(local.x - b.center.x) <= b.extents.x + padLocal && Mathf.Abs(local.y - b.center.y) <= b.extents.y + padLocal)
                    return op;
            }
            return null;
        }

        /// <summary>Nét trên cùng (mới nhất) có điểm `w` nằm trong nửa độ dày + PickTolerance.</summary>
        Stroke StrokeAt(Vector2 w, Stroke exclude = null)
        {
            for (int i = _strokes.Count - 1; i >= 0; i--)
            {
                var s = _strokes[i];
                if (s == null || s == exclude || !s.IsAlive || IsActive(s) || s.Count == 0) continue;
                if (DistanceToStroke(w, s) <= s.Width * 0.5f + GameConfig.PickTolerance) return s;
            }
            return null;
        }

        static float DistanceToStroke(Vector2 p, Stroke s)
        {
            var pts = s.Points;
            if (pts.Count == 1) return Vector2.Distance(p, pts[0]);
            float best = float.MaxValue;
            for (int i = 1; i < pts.Count; i++) best = Mathf.Min(best, StrokeMath.DistancePointSegment(p, pts[i - 1], pts[i]));
            return best;
        }

        static Rect StrokeBounds(Stroke s, float pad)
        {
            var pts = s.Points;
            Vector2 min = pts[0], max = pts[0];
            for (int i = 1; i < pts.Count; i++) { min = Vector2.Min(min, pts[i]); max = Vector2.Max(max, pts[i]); }
            min -= Vector2.one * pad;
            max += Vector2.one * pad;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Hai nét dính nhau: khoảng cách gần nhất giữa hai đường ≤ nửa độ dày hai nét + MoveGroupGap.</summary>
        static bool Touching(Stroke a, Stroke b)
        {
            float tol = (a.Width + b.Width) * 0.5f + GameConfig.MoveGroupGap;
            if (!StrokeBounds(a, tol).Overlaps(StrokeBounds(b, 0f))) return false;
            // Điểm trên nét dày đặc (MinPointDistance) → so điểm của nét này với các đoạn của nét kia, cả hai chiều
            foreach (var p in a.Points) if (DistanceToStroke(p, b) <= tol) return true;
            foreach (var p in b.Points) if (DistanceToStroke(p, a) <= tol) return true;
            return false;
        }

        /// <summary>Cả HÌNH chứa nét `seed`: loang qua các nét dính nhau (BFS).</summary>
        List<Stroke> ConnectedGroup(Stroke seed)
        {
            var group = new List<Stroke> { seed };
            for (int k = 0; k < group.Count; k++)
                foreach (var t in _strokes)
                    if (t != null && t.IsAlive && t.Count > 0 && !IsActive(t) && !group.Contains(t) && Touching(group[k], t))
                        group.Add(t);
            return group;
        }

        bool HandleHit(Vector2 w) =>
            HasSelection && Vector2.Distance(w, HandlePosition()) <= GameConfig.StickerHandleSize * 0.75f;

        /// <summary>Khung bao (không lề) của một nhóm nét.</summary>
        static Rect GroupBounds(List<Stroke> group)
        {
            Rect b = StrokeBounds(group[0], 0f);
            for (int i = 1; i < group.Count; i++)
            {
                var r = StrokeBounds(group[i], 0f);
                b = Rect.MinMaxRect(Mathf.Min(b.xMin, r.xMin), Mathf.Min(b.yMin, r.yMin), Mathf.Max(b.xMax, r.xMax), Mathf.Max(b.yMax, r.yMax));
            }
            return b;
        }

        /// <summary>Khung chọn của HÌNH: khung bao + nửa độ dày nét lớn nhất + lề.</summary>
        Rect SelectionRect()
        {
            var g = LiveSel();
            var b = GroupBounds(g);
            float w = 0f;
            foreach (var s in g) w = Mathf.Max(w, s.Width);
            float pad = w * 0.5f + 0.12f;
            return Rect.MinMaxRect(b.xMin - pad, b.yMin - pad, b.xMax + pad, b.yMax + pad);
        }

        bool SelectionHit(Vector2 w) => HasStrokeSelection && SelectionRect().Contains(w);

        // ------------------------------------------------------------------ biến đổi HÌNH (đổi cỡ / xoay)

        void TakeSnapshot(List<Stroke> group)
        {
            _snapPts = new List<List<Vector2>>(group.Count);
            _snapW = new List<float>(group.Count);
            foreach (var s in group)
            {
                _snapPts.Add(new List<Vector2>(s.Points));
                _snapW.Add(s.Width);
            }
            _snapBounds = GroupBounds(group);
            _snapCenter = _snapBounds.center;
        }

        /// <summary>Điểm mới = c1 + Xoay(góc)·(p − c0)·tỉ lệ, tính từ ảnh chụp (không cộng dồn sai số); độ dày nét nhân theo tỉ lệ.</summary>
        void ApplyStrokeTransform(List<Stroke> group, Vector2 c0, Vector2 c1, float scale, float angleDeg)
        {
            float r = angleDeg * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            var buf = new List<Vector2>();
            for (int i = 0; i < group.Count && i < _snapPts.Count; i++)
            {
                if (!group[i].IsAlive) continue;
                buf.Clear();
                foreach (var p in _snapPts[i])
                {
                    Vector2 d = (p - c0) * scale;
                    buf.Add(c1 + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos));
                }
                group[i].SetPoints(buf);
                group[i].SetWidth(_snapW[i] * scale);
            }
        }

        void RestoreSnapshot(List<Stroke> group)
        {
            for (int i = 0; i < group.Count && i < _snapPts.Count; i++)
            {
                if (!group[i].IsAlive) continue;
                group[i].SetPoints(_snapPts[i]);
                group[i].SetWidth(_snapW[i]);
            }
        }

        /// <summary>Hình đã khác ảnh chụp (đáng ghi một thao tác hoàn tác).</summary>
        bool ChangedFromSnapshot(List<Stroke> group)
        {
            for (int i = 0; i < group.Count && i < _snapPts.Count; i++)
            {
                var s = group[i];
                if (!s.IsAlive || s.Count == 0 || _snapPts[i].Count == 0) continue;
                if ((s.Points[0] - _snapPts[i][0]).sqrMagnitude > 1e-8f || (s.Last - _snapPts[i][_snapPts[i].Count - 1]).sqrMagnitude > 1e-8f
                    || Mathf.Abs(s.Width - _snapW[i]) > 1e-6f) return true;
            }
            return false;
        }

        /// <summary>Ghi một MoveOp hình (ảnh chụp trước khi biến đổi).</summary>
        void RecordStrokeTransform(List<Stroke> group)
        {
            if (!ChangedFromSnapshot(group)) return;
            var serials = new List<int>();
            foreach (var s in group) serials.Add(s.Serial);
            _moveOps.Add(new MoveOp { Stamp = ++_serial, StrokeSerials = serials, BeforePts = _snapPts, BeforeW = _snapW, Time = Time.time });
            Version++;
        }

        /// <summary>Kẹp tỉ lệ để cạnh dài của hình nằm trong [ShapeMinSize, cạnh dài tờ giấy].</summary>
        float ClampShapeScale(Rect bounds, float scale)
        {
            float longest = Mathf.Max(0.001f, Mathf.Max(bounds.width, bounds.height));
            var paper = Paper;
            float max = Mathf.Max(longest, Mathf.Max(paper.width, paper.height));
            return Mathf.Clamp(scale, Mathf.Min(1f, GameConfig.ShapeMinSize / longest), max / longest);
        }

        // ------------------------------------------------------------------ tư thế nhãn

        static StickerPose PoseOf(StickerOp op) => new StickerPose
        {
            Pos = op.Go.transform.position, Scale = op.Go.transform.localScale.x, Angle = op.Go.transform.eulerAngles.z,
        };

        static void ApplyPose(StickerOp op, StickerPose p)
        {
            if (op?.Go == null) return;
            op.Go.transform.position = p.Pos;
            op.Go.transform.localScale = Vector3.one * p.Scale;
            op.Go.transform.rotation = Quaternion.Euler(0f, 0f, p.Angle);
        }

        /// <summary>Kẹp tỉ lệ để cạnh dài của nhãn nằm trong [StickerMinSize, StickerMaxSize].</summary>
        static float ClampStickerScale(StickerOp op, float scale)
        {
            var sr = op.Go.GetComponent<SpriteRenderer>();
            float longest = sr != null && sr.sprite != null ? Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y) : 1f;
            longest = Mathf.Max(0.001f, longest);
            return Mathf.Clamp(scale, GameConfig.StickerMinSize / longest, GameConfig.StickerMaxSize / longest);
        }

        Rect Paper => PlayArea.Instance != null ? PlayArea.Instance.ContentRect : new Rect(-1000f, -1000f, 2000f, 2000f);

        static Vector2 ClampInto(Rect r, Vector2 p) => new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));

        // ------------------------------------------------------------------ kéo (một ngón / chuột / cử chỉ)

        /// <summary>
        /// Bắt đầu kéo NGAY (không cần giữ) nếu chạm trúng chấm đổi cỡ hoặc thân nhãn ĐANG CHỌN. Gọi lúc vừa chạm xuống.
        /// </summary>
        bool TryBeginDirectDrag(int slot, Vector2 pos)
        {
            if (!AllowMove || !HasSelection) return false;
            if (TrashHit(pos))
            {
                TapTrash();
                _waitRelease[slot] = true;
                return true;
            }
            if (LayerButtonHit(_frontBtn, pos) || LayerButtonHit(_backBtn, pos))
            {
                if (LayerButtonHit(_frontBtn, pos)) BringSelectedToFront();
                else SendSelectedToBack();
                _waitRelease[slot] = true;
                return true;
            }
            if (HandleHit(pos))
            {
                if (HasStickerSelection) BeginStickerDrag(slot, pos, _selected, DragKind.Resize);
                else BeginStrokeResize(slot, pos);
                return true;
            }
            if (HasStickerSelection && StickerAt(pos) == _selected)
            {
                BeginStickerDrag(slot, pos, _selected, DragKind.Move);
                return true;
            }
            if (SelectionHit(pos))
            {
                BeginStrokeDrag(slot, pos, LiveSel(), true);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ chạm 2 lần = chọn

        /// <summary>Ghi lần chạm xuống (để nhận chạm 2 lần). `dot` = nét chấm lần chạm này vẽ ra (null nếu không vẽ).</summary>
        void NoteTap(Vector2 pos, Stroke dot)
        {
            _tapTime = Time.time;
            _tapPos = pos;
            _tapDot = dot;
        }

        /// <summary>
        /// Lần chạm này là lần thứ HAI (gần lần trước cả thời gian lẫn chỗ) và trúng một nhãn / hình → xóa chấm của lần đầu,
        /// CHỌN thứ đó và bắt đầu kéo (ngón vẫn đang chạm). Trả true nếu đã chọn.
        /// </summary>
        bool TryDoubleTap(int slot, Vector2 pos)
        {
            if (Time.time - _tapTime > GameConfig.DoubleTapTime) return false;
            if ((pos - _tapPos).sqrMagnitude > GameConfig.DoubleTapRadius * GameConfig.DoubleTapRadius) return false;
            var dot = _tapDot;
            // Lần đầu phải là một CHẠM (chấm nhỏ đã thả ra), không phải một nét vẽ thật
            if (dot != null && dot.IsAlive && (IsActive(dot) || dot.Length > GameConfig.LongPressRadius)) return false;
            var sticker = StickerAt(pos);
            var hit = sticker == null ? StrokeAt(pos, dot) : null;
            if (sticker == null && hit == null) return false;
            _tapTime = -10f;
            _tapDot = null;
            if (dot != null && dot.IsAlive) RemoveStroke(dot);
            if (sticker != null) BeginStickerDrag(slot, pos, sticker, DragKind.Move);
            else
            {
                var group = ConnectedGroup(hit);
                SelectStrokes(group);
                BeginStrokeDrag(slot, pos, group, true);
            }
            Selected?.Invoke();
            return true;
        }

        /// <summary>Thả ngón: lần chạm ra ngoài thứ đang chọn → giờ mới bỏ chọn (kịp đặt ngón thứ hai để pinch).</summary>
        void ReleasePendingDeselect(int slot)
        {
            if (!_pendingDeselect[slot]) return;
            _pendingDeselect[slot] = false;
            Deselect();
        }

        /// <summary>
        /// Vừa chạm xuống ở chế độ vẽ (Tự do), không trúng thứ đang chọn: chạm 2 lần → chọn; đang chọn thứ khác → chỉ bỏ chọn
        /// (không vẽ). Trả true nếu lần chạm đã được dùng (không bắt đầu nét).
        /// </summary>
        bool HandleMovePress(int slot, Vector2 pos)
        {
            if (TryDoubleTap(slot, pos)) return true;
            if (HasSelection)
            {
                _pendingDeselect[slot] = true;
                _waitRelease[slot] = true;
                NoteTap(pos, null);
                return true;
            }
            ArmLongPress(slot, pos);
            return false;
        }

        void BeginStickerDrag(int slot, Vector2 pos, StickerOp op, DragKind kind)
        {
            Select(op);
            _drag = kind;
            _dragSlot = slot;
            _dragLast = pos;
            _dragDelta = Vector2.zero;
            _dragSticker = op;
            _dragStrokes = null;
            _dragBefore = PoseOf(op);
            _dragBounds = new Rect((Vector2)op.Go.transform.position, Vector2.zero);
            Vector2 c = op.Go.transform.position;
            _resizeStartDist = Mathf.Max(0.05f, Vector2.Distance(pos, c));
            _resizeStartScale = op.Go.transform.localScale.x;
        }

        void BeginStrokeDrag(int slot, Vector2 pos, List<Stroke> group, bool keepSelection = false)
        {
            if (!keepSelection) Deselect();
            _drag = DragKind.Move;
            _dragSlot = slot;
            _dragLast = pos;
            _dragDelta = Vector2.zero;
            _dragSticker = null;
            _dragStrokes = group;
            _dragBounds = GroupBounds(group);
        }

        /// <summary>Kéo chấm góc của HÌNH đang chọn: đổi cỡ quanh tâm hình.</summary>
        void BeginStrokeResize(int slot, Vector2 pos)
        {
            var group = LiveSel();
            _drag = DragKind.Resize;
            _dragSlot = slot;
            _dragLast = pos;
            _dragDelta = Vector2.zero;
            _dragSticker = null;
            _dragStrokes = group;
            TakeSnapshot(group);
            _dragBounds = _snapBounds;
            _dragScale = 1f;
            _resizeStartDist = Mathf.Max(0.05f, Vector2.Distance(pos, _snapCenter));
        }

        /// <summary>Nhấc thứ nằm dưới `pos` (nhãn trước, rồi tới hình gồm các nét dính nhau). Trả false nếu không trúng gì.</summary>
        bool BeginPickDrag(int slot, Vector2 pos)
        {
            var st = StickerAt(pos);
            if (st != null)
            {
                BeginStickerDrag(slot, pos, st, DragKind.Move);
                PickedUp?.Invoke();
                return true;
            }
            var s = StrokeAt(pos);
            if (s == null) return false;
            var group = ConnectedGroup(s);
            SelectStrokes(group);   // thả ra vẫn chọn → phóng to / xoay / bỏ thùng rác tiếp
            BeginStrokeDrag(slot, pos, group, true);
            PickedUp?.Invoke();
            return true;
        }

        void DragStep(Vector2 pos)
        {
            if (_drag == DragKind.Resize && _dragSticker?.Go != null)
            {
                Vector2 c = _dragSticker.Go.transform.position;
                float scale = _resizeStartScale * Vector2.Distance(pos, c) / _resizeStartDist;
                _dragSticker.Go.transform.localScale = Vector3.one * ClampStickerScale(_dragSticker, scale);
            }
            else if (_drag == DragKind.Resize && _dragStrokes != null)
            {
                _dragScale = ClampShapeScale(_snapBounds, Vector2.Distance(pos, _snapCenter) / _resizeStartDist);
                ApplyStrokeTransform(_dragStrokes, _snapCenter, _snapCenter, _dragScale, 0f);
            }
            else if (_drag == DragKind.Move)
            {
                // Giữ TÂM của thứ đang kéo trong vùng giấy
                Vector2 startCenter = _dragBounds.center;
                Vector2 want = _dragDelta + (pos - _dragLast);
                Vector2 delta = ClampInto(Paper, startCenter + want) - startCenter;
                Vector2 step = delta - _dragDelta;
                if (step != Vector2.zero)
                {
                    if (_dragSticker?.Go != null) _dragSticker.Go.transform.position += (Vector3)step;
                    else if (_dragStrokes != null) foreach (var s in _dragStrokes) if (s.IsAlive) s.Translate(step);
                    _dragDelta = delta;
                }
            }
            _dragLast = pos;
            bool over = _drag == DragKind.Move && TrashHit(pos);
            if (over != _overTrash)
            {
                _overTrash = over;
                SetDraggedFaded(over);
                if (over) Haptics.Tap();
            }
            UpdateSelectionFrame();
        }

        /// <summary>Nhãn đang kéo mờ đi khi nằm trên thùng rác (sắp bị xóa).</summary>
        void SetDraggedFaded(bool faded)
        {
            var sr = _dragSticker?.Go != null ? _dragSticker.Go.GetComponent<SpriteRenderer>() : null;
            if (sr == null) return;
            var c = sr.color;
            c.a = faded ? 0.45f : 1f;
            sr.color = c;
        }

        /// <summary>Thả: ghi một MoveOp nếu thực sự có thay đổi (chạm nhẹ chỉ để chọn nhãn thì không ghi).</summary>
        void EndDrag()
        {
            if (_drag == DragKind.None) return;
            if (_overTrash)
            {
                DropInTrash();
                return;
            }
            if (_dragSticker?.Go != null)
            {
                var after = PoseOf(_dragSticker);
                if ((after.Pos - _dragBefore.Pos).sqrMagnitude > 1e-6f || Mathf.Abs(after.Scale - _dragBefore.Scale) > 1e-5f)
                    _moveOps.Add(new MoveOp { Stamp = ++_serial, Sticker = _dragSticker, Before = _dragBefore, After = after, Time = Time.time });
            }
            else if (_drag == DragKind.Resize && _dragStrokes != null) RecordStrokeTransform(_dragStrokes);
            else if (_dragStrokes != null && _dragDelta.sqrMagnitude > 1e-6f)
            {
                var serials = new List<int>();
                foreach (var s in _dragStrokes) serials.Add(s.Serial);
                _moveOps.Add(new MoveOp { Stamp = ++_serial, StrokeSerials = serials, Delta = _dragDelta, Time = Time.time });
            }
            if (_dragSlot >= 0) _waitRelease[_dragSlot] = true;
            _drag = DragKind.None;
            _dragSlot = -1;
            _dragStrokes = null;
            _dragSticker = null;
            Version++;
            UpdateSelectionFrame();
        }

        /// <summary>Bỏ lượt kéo đang dở và trả về chỗ cũ (đổi chế độ / xóa hết giữa chừng).</summary>
        void CancelDrag()
        {
            if (_drag == DragKind.None) return;
            if (_overTrash) SetDraggedFaded(false);
            _overTrash = false;
            if (_dragSticker?.Go != null) ApplyPose(_dragSticker, _dragBefore);
            else if (_drag == DragKind.Resize && _dragStrokes != null) RestoreSnapshot(_dragStrokes);
            else if (_dragStrokes != null) foreach (var s in _dragStrokes) if (s.IsAlive) s.Translate(-_dragDelta);
            _drag = DragKind.None;
            _dragSlot = -1;
            _dragStrokes = null;
            _dragSticker = null;
            UpdateSelectionFrame();
        }

        /// <summary>Cập nhật lượt kéo theo khe tay đang kéo. Trả true khi đang kéo (bỏ qua vẽ / tô / dán của khung hình này).</summary>
        bool UpdateDrag(HandInput input)
        {
            if (_drag == DragKind.None) return false;
            if (_dragSlot < 0) return true;   // kéo bằng code
            var hand = input.Hands[_dragSlot];
            if (!hand.Drawing || hand.Fresh)
            {
                EndDrag();
                return true;
            }
            DragStep(hand.WorldPosition);
            return true;
        }

        // ------------------------------------------------------------------ nhấn giữ trên nét đang bắt đầu

        /// <summary>Vừa chạm xuống ở chế độ vẽ: ghi mốc để nhận nhấn giữ (chỉ khi dưới ngón có nét / nhãn để nhấc).</summary>
        void ArmLongPress(int slot, Vector2 pos)
        {
            _pressArmed[slot] = AllowMove && (StickerAt(pos) != null || StrokeAt(pos) != null);
            _pressTime[slot] = Time.time;
            _pressPos[slot] = pos;
        }

        /// <summary>Đang vẽ nét ở khe `slot`: giữ yên đủ lâu trên nét / nhãn → hủy nét tạm, nhấc thứ bên dưới. Trả true khi đã nhấc.</summary>
        bool CheckLongPress(int slot, Vector2 pos)
        {
            if (!_pressArmed[slot]) return false;
            if ((pos - _pressPos[slot]).sqrMagnitude > GameConfig.LongPressRadius * GameConfig.LongPressRadius)
            {
                _pressArmed[slot] = false;   // đã di chuyển → đang vẽ thật
                return false;
            }
            if (Time.time - _pressTime[slot] < GameConfig.LongPressTime) return false;
            _pressArmed[slot] = false;
            CancelStroke(slot);
            return BeginPickDrag(slot, _pressPos[slot]);
        }

        /// <summary>Hủy nét đang vẽ của khe (không phát StrokeEnded, không vào lịch sử).</summary>
        void CancelStroke(int slot)
        {
            var s = _active[slot];
            if (s == null) return;
            _active[slot] = null;
            _strokes.Remove(s);
            StrokeRemoved?.Invoke(s);
            s.Destroy();
        }

        // ------------------------------------------------------------------ hai ngón / cuộn chuột

        Camera ViewCam => PlayArea.Instance != null && PlayArea.Instance.Cam != null ? PlayArea.Instance.Cam : Camera.main;

        Vector2 ScreenToWorld(Vector2 screen)
        {
            var cam = ViewCam;
            return cam != null ? (Vector2)cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z)) : screen;
        }

        /// <summary>
        /// Hai ngón chạm: đang CHỌN nhãn / hình → biến đổi thứ đó (ngón ở đâu cũng được); chưa chọn → nhãn hoặc hình dưới một ngón
        /// (hoặc điểm giữa) được chọn rồi phóng to / xoay / dời theo hai ngón.
        /// Nét đang vẽ dở bởi ngón đầu: ngắn thì hủy, dài thì kết thúc bình thường. Trả true khi đang pinch.
        /// </summary>
        bool UpdatePinch()
        {
            if (!AllowMove || InputCompat.TouchCount < 2)
            {
                EndPinch();
                return false;
            }
            Vector2 sa = InputCompat.TouchPosition(0), sb = InputCompat.TouchPosition(1);
            Vector2 a = ScreenToWorld(sa), b = ScreenToWorld(sb), mid = (a + b) * 0.5f;
            if (!_pinching)
            {
                if (UIHitTest.IsBlocked((sa + sb) * 0.5f)) return false;
                StickerOp target = null;
                List<Stroke> group = null;
                if (HasStickerSelection) target = _selected;
                else if (HasStrokeSelection) group = LiveSel();
                else
                {
                    target = StickerAt(a) ?? StickerAt(b) ?? StickerAt(mid);
                    if (target == null)
                    {
                        var hit = StrokeAt(a) ?? StrokeAt(b) ?? StrokeAt(mid);
                        if (hit != null) group = ConnectedGroup(hit);
                    }
                }
                if (target == null && group == null) return false;
                for (int slot = 0; slot < Slots; slot++)
                {
                    var s = _active[slot];
                    if (s == null) continue;
                    if (s.Length < GameConfig.LongPressRadius * 3f) CancelStroke(slot);
                    else EndStroke(slot);
                }
                EndErase();
                CancelDrag();
                for (int i = 0; i < _pendingDeselect.Length; i++) _pendingDeselect[i] = false;
                _pinching = true;
                _pinchStartDist = Mathf.Max(0.05f, Vector2.Distance(a, b));
                _pinchStartAngle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                _pinchStartMid = mid;
                if (target != null)
                {
                    Select(target);
                    _pinchSticker = target;
                    _pinchStrokes = null;
                    _pinchBefore = PoseOf(target);
                    _pinchStartScale = target.Go.transform.localScale.x;
                    _pinchStartRot = target.Go.transform.eulerAngles.z;
                    _pinchStartPos = target.Go.transform.position;
                }
                else
                {
                    SelectStrokes(group);
                    _pinchSticker = null;
                    _pinchStrokes = group;
                    TakeSnapshot(group);
                }
                PickedUp?.Invoke();
            }
            if (_pinchStrokes != null)
            {
                if (!_pinchStrokes.Exists(s => s.IsAlive))
                {
                    EndPinch();
                    return false;
                }
                float f = ClampShapeScale(_snapBounds, Vector2.Distance(a, b) / _pinchStartDist);
                float turn = Mathf.DeltaAngle(_pinchStartAngle, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                Vector2 c1 = ClampInto(Paper, _snapCenter + (mid - _pinchStartMid));
                ApplyStrokeTransform(_pinchStrokes, _snapCenter, c1, f, turn);
                _waitRelease[0] = _waitRelease[1] = true;
                UpdateSelectionFrame();
                return true;
            }
            if (_pinchSticker?.Go == null)
            {
                EndPinch();
                return false;
            }
            float scale = ClampStickerScale(_pinchSticker, _pinchStartScale * Vector2.Distance(a, b) / _pinchStartDist);
            float angle = _pinchStartRot + Mathf.DeltaAngle(_pinchStartAngle, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            Vector2 pos = ClampInto(Paper, (Vector2)_pinchStartPos + (mid - _pinchStartMid));
            ApplyPose(_pinchSticker, new StickerPose { Pos = new Vector3(pos.x, pos.y, _pinchStartPos.z), Scale = scale, Angle = angle });
            _waitRelease[0] = _waitRelease[1] = true;   // nhấc hết ngón rồi mới vẽ tiếp
            UpdateSelectionFrame();
            return true;
        }

        void EndPinch()
        {
            if (!_pinching) return;
            _pinching = false;
            if (_pinchStrokes != null)
            {
                RecordStrokeTransform(_pinchStrokes);
                _pinchStrokes = null;
            }
            else if (_pinchSticker?.Go != null)
            {
                var after = PoseOf(_pinchSticker);
                _moveOps.Add(new MoveOp { Stamp = ++_serial, Sticker = _pinchSticker, Before = _pinchBefore, After = after, Time = Time.time });
                Version++;
            }
            _pinchSticker = null;
        }

        /// <summary>Cuộn chuột trên nhãn (desktop / Editor): phóng to / thu nhỏ; các nấc liên tiếp gộp thành một thao tác.</summary>
        void UpdateWheel(HandInput input)
        {
            if (!AllowMove) return;
            float wheel = InputCompat.ScrollDelta;
            if (Mathf.Abs(wheel) < 0.01f) return;
            Vector2 p = input.WorldPosition;
            if (UIHitTest.IsBlocked(input.ScreenPosition)) return;
            var target = StickerAt(p);
            if (target == null)
            {
                if (SelectionHit(p)) WheelStrokes(wheel);
                return;
            }
            Select(target);
            var before = PoseOf(target);
            target.Go.transform.localScale = Vector3.one * ClampStickerScale(target, before.Scale * (1f + 0.1f * Mathf.Sign(wheel)));
            var after = PoseOf(target);
            var last = _moveOps.Count > 0 ? _moveOps[_moveOps.Count - 1] : null;
            if (last != null && last.Sticker == target && Time.time - last.Time < 0.8f && last.Stamp == _serial)
            {
                last.After = after;
                last.Time = Time.time;
            }
            else _moveOps.Add(new MoveOp { Stamp = ++_serial, Sticker = target, Before = before, After = after, Time = Time.time });
            Version++;
            UpdateSelectionFrame();
        }

        /// <summary>Lăn chuột trong khung HÌNH đang chọn: phóng to / thu nhỏ quanh tâm; các nấc liên tiếp gộp một thao tác.</summary>
        void WheelStrokes(float wheel)
        {
            var group = LiveSel();
            TakeSnapshot(group);
            var before = _snapPts;
            var beforeW = _snapW;
            float f = ClampShapeScale(_snapBounds, 1f + 0.1f * Mathf.Sign(wheel));
            ApplyStrokeTransform(group, _snapCenter, _snapCenter, f, 0f);
            if (!ChangedFromSnapshot(group)) return;
            var last = LastMoveOp;
            bool merge = last != null && last.BeforePts != null && last.Stamp == _serial && Time.time - last.Time < 0.8f
                         && last.StrokeSerials.Count == group.Count && group.TrueForAll(s => last.StrokeSerials.Contains(s.Serial));
            if (merge) last.Time = Time.time;
            else
            {
                var serials = new List<int>();
                foreach (var s in group) serials.Add(s.Serial);
                _moveOps.Add(new MoveOp { Stamp = ++_serial, StrokeSerials = serials, BeforePts = before, BeforeW = beforeW, Time = Time.time });
            }
            Version++;
            UpdateSelectionFrame();
        }

        // ------------------------------------------------------------------ khung chọn

        Vector2 HandlePosition()
        {
            if (!HasStickerSelection)
            {
                var r = SelectionRect();
                return new Vector2(r.xMax, r.yMin);   // góc dưới phải khung hình
            }
            var sr = _selected.Go.GetComponent<SpriteRenderer>();
            var b = sr != null && sr.sprite != null ? sr.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            return _selected.Go.transform.TransformPoint(new Vector3(b.max.x, b.min.y, 0f));   // góc dưới phải
        }

        void UpdateSelectionFrame()
        {
            if (_selStrokes != null && !HasStrokeSelection) _selStrokes = null;   // hình đã bị tẩy / hoàn tác mất
            UpdateTrash();
            bool show = AllowMove && (HasStrokeSelection || (HasStickerSelection && _selected.Go.activeInHierarchy));
            if (!show)
            {
                if (_frame != null) _frame.SetVisible(false);
                if (_handle != null) _handle.enabled = false;
                ShowLayerButtons(false, default);
                return;
            }
            if (_frame == null || !_frame.IsAlive)
            {
                _frame = new Stroke(transform, KidPalette.Purple, 0.05f, OverlayOrder, "StickerFrame");
                _frame.SetLoop(true);
            }
            if (_handle == null)
            {
                _handle = new GameObject("StickerHandle").AddComponent<SpriteRenderer>();
                _handle.transform.SetParent(transform, false);
                _handle.sprite = KidArt.Get("CandyCircle");
                _handle.color = KidPalette.Purple;
                _handle.sortingOrder = OverlayOrder + 1;
            }
            List<Vector2> corners;
            if (HasStickerSelection)
            {
                var sr = _selected.Go.GetComponent<SpriteRenderer>();
                var bb = sr != null && sr.sprite != null ? sr.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
                var t = _selected.Go.transform;
                float pad = 0.08f / Mathf.Max(0.001f, Mathf.Abs(t.lossyScale.x));
                corners = new List<Vector2>
                {
                    t.TransformPoint(new Vector3(bb.min.x - pad, bb.min.y - pad, 0f)),
                    t.TransformPoint(new Vector3(bb.max.x + pad, bb.min.y - pad, 0f)),
                    t.TransformPoint(new Vector3(bb.max.x + pad, bb.max.y + pad, 0f)),
                    t.TransformPoint(new Vector3(bb.min.x - pad, bb.max.y + pad, 0f)),
                };
            }
            else
            {
                var r = SelectionRect();
                corners = new List<Vector2>
                {
                    new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax),
                };
            }
            _frame.SetPoints(corners);
            _frame.SetVisible(true);
            _handle.enabled = true;
            _handle.transform.position = HandlePosition();
            Vector2 cmin = corners[0], cmax = corners[0];
            foreach (var p in corners) { cmin = Vector2.Min(cmin, p); cmax = Vector2.Max(cmax, p); }
            ShowLayerButtons(!IsDragging && !_pinching, Rect.MinMaxRect(cmin.x, cmin.y, cmax.x, cmax.y));
            if (_handle.sprite != null)
                _handle.transform.localScale = Vector3.one * (GameConfig.StickerHandleSize / Mathf.Max(0.01f, _handle.sprite.bounds.size.x));
        }

        // ------------------------------------------------------------------ hoàn tác

        MoveOp LastMoveOp => _moveOps.Count > 0 ? _moveOps[_moveOps.Count - 1] : null;

        void UndoMove(MoveOp op)
        {
            _moveOps.Remove(op);
            if (op.Sticker != null) ApplyPose(op.Sticker, op.Before);
            else if (op.StrokeSerials != null)
                foreach (var s in _strokes)
                {
                    int k = s.IsAlive ? op.StrokeSerials.IndexOf(s.Serial) : -1;
                    if (k < 0) continue;
                    if (op.BeforePts != null)
                    {
                        s.SetPoints(op.BeforePts[k]);
                        s.SetWidth(op.BeforeW[k]);
                    }
                    else s.Translate(-op.Delta);
                }
            UpdateSelectionFrame();
        }

        void ClearMoves()
        {
            CancelDrag();
            _pinching = false;
            _pinchSticker = null;
            _pinchStrokes = null;
            _tapDot = null;
            _tapTime = -10f;
            for (int i = 0; i < _pendingDeselect.Length; i++) _pendingDeselect[i] = false;
            _moveOps.Clear();
            _stickerDeletes.Clear();
            _layerOps.Clear();
            Deselect();
        }

        // ------------------------------------------------------------------ thùng rác

        void UpdateTrash()
        {
            bool show = TrashVisible;
            if (!show)
            {
                if (_trashBg != null) _trashBg.enabled = _trashIcon.enabled = false;
                return;
            }
            if (_trashBg == null)
            {
                _trashBg = new GameObject("Trash").AddComponent<SpriteRenderer>();
                _trashBg.transform.SetParent(transform, false);
                _trashBg.sprite = KidArt.Get("CandyCircle");
                _trashBg.sortingOrder = OverlayOrder + 2;
                _trashIcon = new GameObject("Icon").AddComponent<SpriteRenderer>();
                _trashIcon.transform.SetParent(_trashBg.transform, false);
                _trashIcon.sprite = IconFactory.Get("trash");
                _trashIcon.sortingOrder = OverlayOrder + 3;
            }
            _trashBg.enabled = _trashIcon.enabled = true;
            // Bình thường: nền trắng, thùng đỏ; có thứ đang nằm trên: nền đỏ, thùng trắng, to hơn
            _trashBg.color = _overTrash ? KidPalette.TryAgain : new Color(1f, 1f, 1f, 0.95f);
            _trashIcon.color = _overTrash ? Color.white : KidPalette.TryAgain;
            float size = GameConfig.TrashSize * (_overTrash ? 1.3f : 1f);
            _trashBg.transform.position = TrashPosition;
            if (_trashBg.sprite != null)
                _trashBg.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, _trashBg.sprite.bounds.size.x));
            if (_trashIcon.sprite != null && _trashBg.sprite != null)
                _trashIcon.transform.localScale = Vector3.one * (_trashBg.sprite.bounds.size.x * 0.55f / Mathf.Max(0.01f, _trashIcon.sprite.bounds.size.x));
        }

        /// <summary>Thả thứ đang kéo vào thùng rác: trả về chỗ cũ trước (để Hoàn tác đúng chỗ) rồi xóa.</summary>
        void DropInTrash()
        {
            var sticker = _dragSticker;
            var strokes = _dragStrokes;
            if (sticker?.Go != null)
            {
                SetDraggedFaded(false);
                ApplyPose(sticker, _dragBefore);
            }
            else if (strokes != null) foreach (var s in strokes) if (s.IsAlive) s.Translate(-_dragDelta);
            if (_dragSlot >= 0) _waitRelease[_dragSlot] = true;
            _drag = DragKind.None;
            _dragSlot = -1;
            _dragStrokes = null;
            _dragSticker = null;
            _overTrash = false;
            if (sticker?.Go != null) DeleteSticker(sticker);
            else if (strokes != null) DeleteStrokes(strokes);
            UpdateSelectionFrame();
        }

        void DeleteSticker(StickerOp op)
        {
            if (op?.Go == null || op.Deleted) return;
            op.Deleted = true;
            op.Go.SetActive(false);
            _stickerDeletes.Add(new DeleteOp { Stamp = ++_serial, Sticker = op });
            if (_selected == op) Deselect();
            Version++;
            ItemDeleted?.Invoke();
        }

        /// <summary>Xóa cả hình = một EraseOp xóa nguyên các nét (Hoàn tác dựng lại đúng chỗ, đúng thứ tự, đúng Serial).</summary>
        void DeleteStrokes(List<Stroke> group)
        {
            var op = new EraseOp();
            foreach (var s in group)
            {
                int idx = _strokes.IndexOf(s);
                if (idx < 0 || !s.IsAlive) continue;
                op.Removed.Add(new Snapshot
                {
                    Points = new List<Vector2>(s.Points), Color = s.Color, Width = s.Width, EndTime = s.EndTime,
                    Serial = s.Serial, Index = idx, RecognizedAs = s.RecognizedAs, Layer = s.Layer,
                });
            }
            if (op.Removed.Count == 0) return;
            foreach (var s in group)
            {
                if (!_strokes.Remove(s)) continue;
                StrokeRemoved?.Invoke(s);
                s.Destroy();
            }
            op.Stamp = ++_serial;
            _eraseOps.Add(op);
            Version++;
            ItemDeleted?.Invoke();
        }

        void UndoStickerDelete(DeleteOp op)
        {
            _stickerDeletes.Remove(op);
            if (op.Sticker?.Go == null) return;
            op.Sticker.Deleted = false;
            op.Sticker.Go.SetActive(true);
        }

        /// <summary>Xóa nhãn đang chọn (chạm thùng rác khi đang chọn) — hoàn tác được.</summary>
        public bool DeleteSelected()
        {
            if (!HasSelection) return false;
            if (HasStickerSelection) DeleteSticker(_selected);
            else
            {
                var group = LiveSel();
                Deselect();
                DeleteStrokes(group);
            }
            UpdateSelectionFrame();
            return true;
        }

        // ------------------------------------------------------------------ lớp: lên trên cùng / xuống dưới cùng

        float LayerButtonSize => GameConfig.StickerHandleSize * 1.5f;

        bool LayerButtonHit(SpriteRenderer b, Vector2 w) =>
            b != null && b.enabled && Vector2.Distance(w, b.transform.position) <= LayerButtonSize * 0.6f;

        /// <summary>Vị trí nút Lên trên cùng / Xuống dưới cùng (world) — test bấm thử.</summary>
        public Vector2 FrontButtonPosition => _frontBtn != null ? (Vector2)_frontBtn.transform.position : Vector2.zero;
        public Vector2 BackButtonPosition => _backBtn != null ? (Vector2)_backBtn.transform.position : Vector2.zero;

        SpriteRenderer MakeLayerButton(string name, string icon, Color color)
        {
            var bg = new GameObject(name).AddComponent<SpriteRenderer>();
            bg.transform.SetParent(transform, false);
            bg.sprite = KidArt.Get("CandyCircle");
            bg.color = color;
            bg.sortingOrder = OverlayOrder + 1;
            var ic = new GameObject("Icon").AddComponent<SpriteRenderer>();
            ic.transform.SetParent(bg.transform, false);
            ic.sprite = IconFactory.Get(icon);
            ic.color = Color.white;
            ic.sortingOrder = OverlayOrder + 2;
            if (bg.sprite != null && ic.sprite != null)
                ic.transform.localScale = Vector3.one * (bg.sprite.bounds.size.x * 0.6f / Mathf.Max(0.01f, ic.sprite.bounds.size.x));
            return bg;
        }

        /// <summary>Hai nút tròn cạnh góc trên phải khung chọn (khung sát mép phải tờ giấy → sang bên trái).</summary>
        void ShowLayerButtons(bool show, Rect frame)
        {
            if (!show)
            {
                SetLayerButton(_frontBtn, false, default);
                SetLayerButton(_backBtn, false, default);
                return;
            }
            if (_frontBtn == null) _frontBtn = MakeLayerButton("ToFrontButton", "to_front", KidPalette.Purple);
            if (_backBtn == null) _backBtn = MakeLayerButton("ToBackButton", "to_back", KidPalette.Blue);
            float sz = LayerButtonSize, gap = sz * 0.2f;
            var paper = Paper;
            float x = frame.xMax + gap + sz * 0.5f;
            if (x + sz * 0.5f > paper.xMax) x = frame.xMin - gap - sz * 0.5f;
            float top = Mathf.Min(frame.yMax - sz * 0.5f, paper.yMax - sz * 0.5f);
            SetLayerButton(_frontBtn, true, new Vector2(x, top));
            SetLayerButton(_backBtn, true, new Vector2(x, top - sz - gap));
        }

        void SetLayerButton(SpriteRenderer b, bool on, Vector2 pos)
        {
            if (b == null) return;
            b.enabled = on;
            var ic = b.transform.childCount > 0 ? b.transform.GetChild(0).GetComponent<SpriteRenderer>() : null;
            if (ic != null) ic.enabled = on;
            if (!on) return;
            b.transform.position = new Vector3(pos.x, pos.y, 0f);
            if (b.sprite != null) b.transform.localScale = Vector3.one * (LayerButtonSize / Mathf.Max(0.01f, b.sprite.bounds.size.x));
        }

        void SetStrokeLayer(Stroke s, int layer) => s.SetLayer(layer, OrderOf(layer));

        void SetStickerLayer(StickerOp op, int layer)
        {
            op.Layer = layer;
            var sr = op.Go != null ? op.Go.GetComponent<SpriteRenderer>() : null;
            if (sr != null) sr.sortingOrder = OrderOf(layer);
        }

        LayerOp CaptureLayers()
        {
            var op = new LayerOp { PrevLayer = _layer };
            foreach (var s in _strokes) if (s.IsAlive) op.StrokeLayers[s.Serial] = s.Layer;
            foreach (var st in _stickers) op.StickerLayers[st] = st.Layer;
            return op;
        }

        void PushLayerOp(LayerOp op, bool toFront)
        {
            op.Stamp = ++_serial;
            _layerOps.Add(op);
            Version++;
            UpdateSelectionFrame();
            LayerChanged?.Invoke(toFront);
        }

        /// <summary>Đưa thứ đang chọn LÊN TRÊN CÙNG (trên mọi nét / nhãn hiện có; nét vẽ sau vẫn nằm trên nó). Hoàn tác được.</summary>
        public bool BringSelectedToFront()
        {
            if (!HasSelection) return false;
            var op = CaptureLayers();
            int layer = NextLayer();
            if (HasStickerSelection) SetStickerLayer(_selected, layer);
            else foreach (var s in LiveSel()) SetStrokeLayer(s, layer);
            NextLayer();
            PushLayerOp(op, true);
            return true;
        }

        /// <summary>Đưa thứ đang chọn XUỐNG DƯỚI CÙNG (mọi thứ khác lùi lên một lớp; màu tô vẫn ở dưới hết). Hoàn tác được.</summary>
        public bool SendSelectedToBack()
        {
            if (!HasSelection) return false;
            var op = CaptureLayers();
            var sel = HasStickerSelection ? null : LiveSel();
            foreach (var s in _strokes)
                if (s.IsAlive && (sel == null || !sel.Contains(s))) SetStrokeLayer(s, Mathf.Min(s.Layer + 1, MaxLayer));
            foreach (var st in _stickers)
                if (st != _selected || sel != null) SetStickerLayer(st, Mathf.Min(st.Layer + 1, MaxLayer));
            if (sel == null) SetStickerLayer(_selected, 0);
            else foreach (var s in sel) SetStrokeLayer(s, 0);
            NextLayer();
            PushLayerOp(op, false);
            return true;
        }

        void UndoLayer(LayerOp op)
        {
            _layerOps.Remove(op);
            foreach (var s in _strokes)
                if (s.IsAlive && op.StrokeLayers.TryGetValue(s.Serial, out int l)) SetStrokeLayer(s, l);
            foreach (var kv in op.StickerLayers) SetStickerLayer(kv.Key, kv.Value);
            _layer = op.PrevLayer;
            UpdateSelectionFrame();
        }

        LayerOp LastLayerOp => _layerOps.Count > 0 ? _layerOps[_layerOps.Count - 1] : null;

        // ------------------------------------------------------------------ API cho test / điều khiển bằng code

        /// <summary>Nhấc thứ nằm tại `world` (như nhấn giữ) — test / code.</summary>
        public bool PickUpAt(Vector2 world) => AllowMove && BeginPickDrag(-1, world);

        /// <summary>Kéo thứ đang nhấc tới `world` — test / code.</summary>
        public void DragTo(Vector2 world)
        {
            if (_drag != DragKind.None) DragStep(world);
        }

        /// <summary>Thả thứ đang nhấc — test / code.</summary>
        public void Drop() => EndDrag();

        /// <summary>Phóng to / thu nhỏ nhãn đang chọn theo hệ số (như kéo chấm góc / hai ngón) — một thao tác hoàn tác được.</summary>
        public void ScaleSelected(float factor)
        {
            if (!HasSelection) return;
            if (!HasStickerSelection)
            {
                var group = LiveSel();
                TakeSnapshot(group);
                ApplyStrokeTransform(group, _snapCenter, _snapCenter, ClampShapeScale(_snapBounds, factor), 0f);
                RecordStrokeTransform(group);
                UpdateSelectionFrame();
                return;
            }
            var before = PoseOf(_selected);
            _selected.Go.transform.localScale = Vector3.one * ClampStickerScale(_selected, before.Scale * factor);
            _moveOps.Add(new MoveOp { Stamp = ++_serial, Sticker = _selected, Before = before, After = PoseOf(_selected), Time = Time.time });
            Version++;
            UpdateSelectionFrame();
        }

        /// <summary>Xoay thứ đang chọn `degrees` độ quanh tâm (như hai ngón xoay) — một thao tác hoàn tác được. Test / code.</summary>
        public void RotateSelected(float degrees)
        {
            if (!HasSelection) return;
            if (!HasStickerSelection)
            {
                var group = LiveSel();
                TakeSnapshot(group);
                ApplyStrokeTransform(group, _snapCenter, _snapCenter, 1f, degrees);
                RecordStrokeTransform(group);
            }
            else
            {
                var before = PoseOf(_selected);
                var after = before;
                after.Angle += degrees;
                ApplyPose(_selected, after);
                _moveOps.Add(new MoveOp { Stamp = ++_serial, Sticker = _selected, Before = before, After = after, Time = Time.time });
                Version++;
            }
            UpdateSelectionFrame();
        }

        /// <summary>Chọn nhãn / hình tại `world` (như chạm 2 lần, không kéo). Test / code.</summary>
        public bool SelectAt(Vector2 world)
        {
            if (!AllowMove) return false;
            var st = StickerAt(world);
            if (st != null) { Select(st); return true; }
            var s = StrokeAt(world);
            if (s == null) return false;
            SelectStrokes(ConnectedGroup(s));
            return true;
        }

        /// <summary>Giả lập một lần chạm (xuống + thả) ở chế độ vẽ tại `world`, theo đúng luồng UpdateSlot — test chạm 2 lần.</summary>
        public void SimulateTap(Vector2 world)
        {
            const int slot = 0;
            _waitRelease[slot] = false;
            if (!TryBeginDirectDrag(slot, world) && !(AllowMove && HandleMovePress(slot, world)))
            {
                var dot = BeginStroke(slot, world);
                if (AllowMove) NoteTap(world, dot);
            }
            // thả
            if (_drag != DragKind.None) EndDrag();
            else if (_active[slot] != null) EndStroke(slot);
            _pressArmed[slot] = false;
            _waitRelease[slot] = false;
            ReleasePendingDeselect(slot);
        }
    }
}
