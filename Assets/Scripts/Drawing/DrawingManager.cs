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
    /// - CỤC TẨY (Eraser, chế độ Tự do): cử chỉ vẽ không tạo nét mà quét đầu tẩy tròn (EraserRadius + nửa độ dày nét)
    ///   theo đường ngón tay → StrokeEraser cắt các nét bị chạm thành khúc. Mỗi lần chạm-kéo-thả = MỘT thao tác tẩy
    ///   (EraseOp: nét gốc bị xóa + khúc mới) → Hoàn tác khôi phục nguyên trạng. Thứ tự hoàn tác theo Serial: nét tạo
    ///   sau lần tẩy thì bị hoàn tác trước.
    /// - TÔ MÀU (Filler, chế độ Tự do): chạm vào một vùng → FloodFill loang trong vùng bị các nét bao quanh (khe hở nhỏ tự
    ///   bịt) → tô màu FillColor (bảng màu tô riêng) lên FillLayer (dưới nét vẽ). Cục tẩy xóa cả màu tô. Hoàn tác được (FillOp).
    /// </summary>
    public partial class DrawingManager : MonoBehaviour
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
        /// <summary>Bán kính đầu tẩy (đơn vị world).</summary>
        public float EraserRadius = 0.3f;

        /// <summary>
        /// Đặt cỡ cục tẩy theo chỉ số GameConfig.EraserRadii (kẹp vào khoảng hợp lệ), lưu GameSettings.eraserSize khi đổi (cỡ dùng
        /// chung Tự do / Thách đấu / Kiểm tra). Trả về chỉ số đã kẹp để giao diện đánh dấu ô đang chọn.
        /// </summary>
        public int SetEraserSize(int idx, bool save = true)
        {
            idx = Mathf.Clamp(idx, 0, GameConfig.EraserRadii.Length - 1);
            EraserRadius = GameConfig.EraserRadii[idx];
            if (save && GameSettings.Current.eraserSize != idx)
            {
                GameSettings.Current.eraserSize = idx;
                GameSettings.Current.Save();
            }
            return idx;
        }

        // ------------------------------------------------------------------ nhãn dán (sticker)

        bool _stamper;
        /// <summary>Chế độ DÁN NHÃN (Tự do): mỗi lần chạm lên giấy = dán StampSprite tại đó (không vẽ nét).</summary>
        public bool Stamper
        {
            get => _stamper;
            set
            {
                if (value == _stamper) return;
                EndStroke(true);
                EndErase();
                _stamper = value;
                UpdateSelectionFrame();   // thùng rác hiện / ẩn theo chế độ dán
            }
        }
        /// <summary>Hình nhãn đang chọn (sprite trắng, tô StampColor) + cạnh nhãn (world).</summary>
        public Sprite StampSprite;
        public Color StampColor = Color.white;
        public float StampSize = 1.8f;
        /// <summary>Dán xong (true) / chạm ngoài giấy hoặc chưa chọn nhãn (false).</summary>
        public event Action<bool> Stamped;

        class StickerOp
        {
            public int Stamp;
            public GameObject Go;
            public bool Deleted;   // bỏ vào thùng rác (ẩn, giữ lại để Hoàn tác)
            public int Layer;
        }

        // ---------------- Lớp vẽ: thứ tạo sau nằm trên ----------------
        /// <summary>Số lớp tối đa (sorting order nét / nhãn = SortingOrder + lớp); lớp phủ (khung chọn, thùng rác…) nằm trên hết.</summary>
        public const int MaxLayer = 900;
        /// <summary>Sorting order của các lớp phủ (khung chọn, chấm góc, bóng nhãn, vòng tẩy, thùng rác) — luôn trên nét / nhãn.</summary>
        public int OverlayOrder => SortingOrder + MaxLayer + 10;
        int _layer;   // lớp của nét vẽ MỚI; mỗi lần dán nhãn tăng 2 (nhãn ở giữa, nét sau ở trên)
        int OrderOf(int layer) => SortingOrder + Mathf.Clamp(layer, 0, MaxLayer);
        int NextLayer() => _layer = Mathf.Min(_layer + 1, MaxLayer);
        readonly List<StickerOp> _stickers = new List<StickerOp>();
        /// <summary>Số nhãn đang dán trên giấy.</summary>
        public int StickerCount => _stickers.FindAll(x => !x.Deleted).Count;

        /// <summary>Tỉ lệ để CẠNH DÀI của sprite bằng StampSize (world) — dùng chung cho nhãn dán và bóng mờ theo con trỏ.</summary>
        public float StampScale(Sprite s) =>
            s == null ? 1f : StampSize / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y));

        /// <summary>
        /// Dán nhãn tại `world`: CHỈ hình nhãn (không đế), cạnh dài = StampSize, nằm TRÊN nét vẽ; chỉ trong vùng giấy. Ghi vào
        /// lịch sử (Stamp = ++_serial) để Hoàn tác theo đúng thứ tự với nét / tô / tẩy.
        /// </summary>
        public bool PlaceSticker(Vector2 world)
        {
            if (StampSprite == null) return false;
            if (PlayArea.Instance != null && !PlayArea.Instance.ContentRect.Contains(world)) return false;
            var go = new GameObject("Sticker");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(world.x, world.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = StampSprite;
            sr.color = StampColor;
            // Lớp: nhãn nằm TRÊN mọi thứ có trước; nét vẽ SAU nhãn lại nằm trên nhãn (_layer tăng tiếp)
            int layer = NextLayer();
            sr.sortingOrder = OrderOf(layer);
            go.transform.localScale = Vector3.one * StampScale(StampSprite);
            _stickers.Add(new StickerOp { Stamp = ++_serial, Go = go, Layer = layer });
            NextLayer();
            Version++;
            return true;
        }

        void UpdateStampSlot(int slot, bool gesture, Vector2 screen, Vector2 pos)
        {
            if (!gesture) { _waitRelease[slot] = false; return; }
            if (_waitRelease[slot]) return;
            _waitRelease[slot] = true;
            if (UIHitTest.IsBlocked(screen)) return;
            // Chạm thùng rác khi đang dán = thôi dán (không xóa nhãn vừa dán)
            if (AllowMove && TrashHit(pos))
            {
                TapTrash();
                return;
            }
            // Chạm nhãn có sẵn (hoặc chấm đổi cỡ) → chọn và kéo nó, không dán thêm
            if (TryBeginDirectDrag(slot, pos)) return;
            if (AllowMove)
            {
                var hit = StickerAt(pos);
                if (hit != null)
                {
                    BeginStickerDrag(slot, pos, hit, DragKind.Move);
                    return;
                }
            }
            bool ok = PlaceSticker(pos);
            if (ok && AllowMove)
            {
                // Nhãn vừa dán được chọn; ngón vẫn đang chạm → kéo tiếp để đặt cho vừa ý
                SelectLastSticker();
                BeginStickerDrag(slot, pos, _selected, DragKind.Move);
            }
            Stamped?.Invoke(ok);
        }

        /// <summary>Khe hở tối đa (world) giữa các nét vẫn coi là khép kín khi tô màu = 2 × giá trị này.</summary>
        public float FillGapClose = GameConfig.FillGapClose;

        bool _filler;
        /// <summary>Chế độ tô màu: chạm vào vùng kín để tô (không vẽ nét).</summary>
        public bool Filler
        {
            get => _filler;
            set
            {
                if (value == _filler) return;
                EndStroke(true);
                EndErase();
                if (value) Deselect();
                _filler = value;
            }
        }

        /// <summary>Kết quả mỗi lần chạm tô: true = đã tô, false = chạm trúng nét / ngoài giấy.</summary>
        public event Action<bool> Filled;
        /// <summary>"Không màu": tô = XÓA màu đã tô của cả vùng (trả về giấy/ảnh nền), không dùng CurrentColor.</summary>
        public bool FillErase;
        /// <summary>Màu TÔ (riêng với màu bút CurrentColor) — chọn trong bảng màu tô.</summary>
        public Color FillColor = new Color(1f, 0.76f, 0.1f);

        class FillOp
        {
            public int Stamp;
            public FillLayer.Change Change;
        }

        readonly List<FillOp> _fillOps = new List<FillOp>();
        FillLayer _fill;
        public bool HasFill => _fill != null && !_fill.IsEmpty;

        bool _eraser;
        /// <summary>Chế độ cục tẩy: kéo để xóa phần nét dưới đầu tẩy.</summary>
        public bool Eraser
        {
            get => _eraser;
            set
            {
                if (value == _eraser) return;
                EndStroke(true);
                EndErase();
                if (value) Deselect();
                _eraser = value;
            }
        }

        /// <summary>Một lần tẩy (chạm → kéo → thả): nét gốc đã xóa (để khôi phục) + các khúc mới tạo.</summary>
        class EraseOp
        {
            public int Stamp;
            public readonly List<Snapshot> Removed = new List<Snapshot>();
            public readonly List<Stroke> Added = new List<Stroke>();
            public readonly FillLayer.Change Fill = new FillLayer.Change();
        }

        struct Snapshot
        {
            public List<Vector2> Points;
            public Color Color;
            public float Width, EndTime;
            public int Serial, Index, Layer;
            public string RecognizedAs;
        }

        readonly List<EraseOp> _eraseOps = new List<EraseOp>();
        EraseOp _erase;                                       // lần tẩy đang diễn ra
        readonly Vector2?[] _eraseLast = new Vector2?[HandInput.MaxHands];
        int _serial;
        public bool IsErasing => _erase != null;
        /// <summary>Phát ra khi một lần tẩy kết thúc (đã có thay đổi).</summary>
        public event Action Erased;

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
            _fill?.Apply();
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
            _fill = new FillLayer(transform, SortingOrder - 1);
        }

        void Update()
        {
            var input = HandInput.Instance;
            if (input == null) return;
            if (!InputEnabled)
            {
                if (IsDrawing) EndStroke();
                EndErase();
                EndDrag();
                EndPinch();
                return;
            }
            if (AllowMove)
            {
                // Hai ngón trên nhãn / đang kéo nét hoặc nhãn → không vẽ, tô, dán trong khung hình này
                if (_selStrokes != null) UpdateSelectionFrame();   // hoàn tác / tẩy có thể dựng lại hoặc xóa nét của hình đang chọn
                if (UpdatePinch()) return;
                if (UpdateDrag(input)) return;
                UpdateWheel(input);
            }
            bool multi = MultiHand && input.TwoHandsActive;
            for (int slot = 0; slot < Slots; slot++)
            {
                var hand = input.Hands[slot];
                bool allowed = multi || slot == input.PrimarySlot;
                if (_stamper) UpdateStampSlot(slot, allowed && hand.Drawing, hand.ScreenPosition, hand.WorldPosition);
                else if (_filler) UpdateFillSlot(slot, allowed && hand.Drawing, hand.ScreenPosition, hand.WorldPosition);
                else if (_eraser) UpdateEraserSlot(slot, allowed && hand.Drawing, hand.Fresh, hand.WorldPosition, hand.ScreenPosition);
                else UpdateSlot(slot, allowed && hand.Drawing, hand.Fresh, hand.WorldPosition, hand.ScreenPosition);
            }
        }

        void UpdateSlot(int slot, bool drawGesture, bool freshHand, Vector2 pos, Vector2 screen)
        {
            if (!drawGesture)
            {
                _waitRelease[slot] = false;
                ReleasePendingDeselect(slot);
            }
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
                // Tự do: chạm trúng thứ đang chọn / chấm đổi cỡ → kéo ngay; chạm 2 lần vào nhãn / hình → chọn; đang chọn mà chạm
                // ra ngoài → bỏ chọn (không vẽ); còn lại vẽ, nhưng giữ yên trên nét / nhãn → nhấc lên
                if (TryBeginDirectDrag(slot, pos)) return;
                if (AllowMove && HandleMovePress(slot, pos)) return;
                var dot = BeginStroke(slot, pos);
                if (AllowMove) NoteTap(pos, dot);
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
            if (AllowMove && CheckLongPress(slot, pos)) return;
            if ((pos - current.Last).sqrMagnitude > GameConfig.MinPointDistance * GameConfig.MinPointDistance)
            {
                current.AddPoint(pos);
                StrokePointAdded?.Invoke(current);
            }
        }

        // ------------------------------------------------------------------ tô màu

        /// <summary>Chạm (bắt đầu cử chỉ vẽ) = tô một lần; phải thả ra mới tô tiếp.</summary>
        void UpdateFillSlot(int slot, bool gesture, Vector2 screen, Vector2 pos)
        {
            if (!gesture) { _waitRelease[slot] = false; return; }
            if (_waitRelease[slot]) return;
            _waitRelease[slot] = true;
            if (UIHitTest.IsBlocked(screen)) return;
            Filled?.Invoke(FillAt(pos));
        }

        /// <summary>
        /// Tô vùng chứa điểm `world` bằng FillColor ("Không màu" → xóa màu tô). Rào chắn = mọi nét (bán kính nửa độ dày + FillGapClose); chỉ tô trong
        /// vùng giấy (PlayArea.ContentRect). Trả false nếu chạm trúng nét mà quanh đó không có chỗ trống / ngoài giấy.
        /// </summary>
        public bool FillAt(Vector2 world)
        {
            var cam = PlayArea.Instance != null && PlayArea.Instance.Cam != null ? PlayArea.Instance.Cam : Camera.main;
            if (cam == null) return false;
            float hh = cam.orthographicSize, hw = hh * cam.aspect;
            Vector2 c = cam.transform.position;
            _fill.EnsureGrid(new Rect(c.x - hw, c.y - hh, hw * 2f, hh * 2f));
            var g = _fill.Grid;
            int n = g.W * g.H;
            var barrier = new bool[n];
            float maxR = 0f;
            foreach (var s in _strokes)
            {
                if (s == null || s.Count == 0) continue;
                float r = s.Width * 0.5f + FillGapClose;
                maxR = Mathf.Max(maxR, r);
                FloodFill.StampStroke(barrier, g, s.Points, r);
            }
            // Vùng giấy
            Rect paper = PlayArea.Instance != null ? PlayArea.Instance.ContentRect : g.Area;
            var inside = new bool[n];
            for (int y = 0; y < g.H; y++)
                for (int x = 0; x < g.W; x++)
                    inside[y * g.W + x] = paper.Contains(g.CenterOf(x, y));
            var cell = g.CellOf(world);
            if (!inside[cell.y * g.W + cell.x]) return false;
            if (barrier[cell.y * g.W + cell.x])
            {
                var free = FloodFill.NearestFree(barrier, inside, g.W, g.H, cell.x, cell.y, Mathf.CeilToInt(maxR / g.Cell) + 2);
                if (free == null) return false;
                cell = free.Value;
            }
            int grow = Mathf.CeilToInt(maxR / g.Cell);
            var region = FloodFill.Region(barrier, inside, g.W, g.H, cell.x, cell.y, grow);
            if (region == null || region.Count == 0) return false;
            var ch = _fill.Paint(region, FillErase ? Color.clear : FillColor);
            if (!ch.Empty) _fillOps.Add(new FillOp { Stamp = ++_serial, Change = ch });
            Version++;
            return true;
        }

        // ------------------------------------------------------------------ cục tẩy

        void UpdateEraserSlot(int slot, bool gesture, bool freshHand, Vector2 pos, Vector2 screen)
        {
            if (freshHand) _eraseLast[slot] = null;
            if (!gesture)
            {
                _waitRelease[slot] = false;
                _eraseLast[slot] = null;
                if (_eraseLast[0] == null && _eraseLast[1] == null) EndErase();
                return;
            }
            if (_waitRelease[slot]) return;
            if (UIHitTest.IsBlocked(screen))
            {
                // Chạm vào giao diện → không tẩy tới khi thả
                _eraseLast[slot] = null;
                _waitRelease[slot] = true;
                return;
            }
            EraseSegment(_eraseLast[slot] ?? pos, pos);
            _eraseLast[slot] = pos;
        }

        /// <summary>Quét đầu tẩy theo đoạn a→b (world). Nét bị chạm được thay bằng các khúc còn lại (giữ thứ tự vẽ).</summary>
        public void EraseSegment(Vector2 a, Vector2 b)
        {
            if (_fill != null && !_fill.IsEmpty)
            {
                _erase ??= new EraseOp();
                _fill.EraseCapsule(a, b, EraserRadius, _erase.Fill);
            }
            for (int i = _strokes.Count - 1; i >= 0; i--)
            {
                var s = _strokes[i];
                if (IsActive(s)) continue;
                var pieces = StrokeEraser.Erase(s.Points, a, b, EraserRadius + s.Width * 0.5f);
                if (pieces == null) continue;
                _erase ??= new EraseOp();
                // Khúc vừa tạo trong CÙNG lần tẩy bị tẩy tiếp → chỉ bỏ khỏi danh sách "mới", không cần khôi phục
                if (!_erase.Added.Remove(s))
                    _erase.Removed.Add(new Snapshot
                    {
                        Points = new List<Vector2>(s.Points), Color = s.Color, Width = s.Width, EndTime = s.EndTime,
                        Serial = s.Serial, Index = i, RecognizedAs = s.RecognizedAs, Layer = s.Layer,
                    });
                _strokes.RemoveAt(i);
                StrokeRemoved?.Invoke(s);
                s.Destroy();
                int at = i;
                foreach (var piece in pieces)
                {
                    var n = NewStroke(s.Color, s.Width);
                    n.SetLayer(s.Layer, OrderOf(s.Layer));   // khúc còn lại giữ lớp của nét gốc
                    n.SetPoints(piece);
                    n.EndTime = s.EndTime;
                    _strokes.Insert(at++, n);
                    _erase.Added.Add(n);
                }
            }
        }

        /// <summary>Kết thúc lần tẩy đang diễn ra → lưu để Hoàn tác.</summary>
        public void EndErase()
        {
            _eraseLast[0] = _eraseLast[1] = null;
            var op = _erase;
            _erase = null;
            if (op == null || op.Removed.Count == 0 && op.Added.Count == 0 && op.Fill.Empty) return;
            op.Stamp = ++_serial;
            _eraseOps.Add(op);
            Erased?.Invoke();
        }

        void UndoErase(EraseOp op)
        {
            _fill?.Revert(op.Fill);
            foreach (var s in op.Added)
            {
                if (s == null || !_strokes.Remove(s)) continue;
                StrokeRemoved?.Invoke(s);
                s.Destroy();
            }
            op.Removed.Sort((x, y) => x.Index.CompareTo(y.Index));
            foreach (var snap in op.Removed)
            {
                var s = new Stroke(_root, snap.Color, snap.Width, SortingOrder, $"Stroke_{_strokes.Count}")
                {
                    Serial = snap.Serial, EndTime = snap.EndTime, RecognizedAs = snap.RecognizedAs,
                };
                s.SetLayer(snap.Layer, OrderOf(snap.Layer));
                s.SetPoints(snap.Points);
                _strokes.Insert(Mathf.Clamp(snap.Index, 0, _strokes.Count), s);
            }
        }

        Stroke NewStroke(Color color, float width)
        {
            var s = new Stroke(_root, color, width, OrderOf(_layer), $"Stroke_{_strokes.Count}") { Serial = ++_serial };
            s.SetLayer(_layer, OrderOf(_layer));
            return s;
        }

        /// <summary>Bắt đầu nét cho tay chính.</summary>
        public Stroke BeginStroke(Vector2 pos) => BeginStroke(HandInput.Instance != null ? HandInput.Instance.PrimarySlot : 0, pos);

        public Stroke BeginStroke(int slot, Vector2 pos)
        {
            if (_active[slot] != null) EndStroke(slot);
            var s = NewStroke(CurrentColor, CurrentWidth);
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

        /// <summary>Hoàn tác: hủy nét đang vẽ, hoặc lần tẩy gần nhất (nếu không có nét nào tạo sau nó), hoặc xóa nét cuối.</summary>
        public void Undo()
        {
            EndErase();
            EndDrag();
            EndPinch();
            Stroke s = CurrentStroke;
            if (s == null && (_eraseOps.Count > 0 || _fillOps.Count > 0 || _stickers.Count > 0 || _moveOps.Count > 0
                              || _stickerDeletes.Count > 0 || _layerOps.Count > 0))
            {
                // Thao tác tẩy / tô / dán nhãn / kéo gần nhất — chỉ hoàn tác nếu không có nét nào tạo SAU nó
                var op = _eraseOps.Count > 0 ? _eraseOps[_eraseOps.Count - 1] : null;
                var fop = _fillOps.Count > 0 ? _fillOps[_fillOps.Count - 1] : null;
                var sop = _stickers.Count > 0 ? _stickers[_stickers.Count - 1] : null;
                var mop = LastMoveOp;
                var dop = _stickerDeletes.Count > 0 ? _stickerDeletes[_stickerDeletes.Count - 1] : null;
                var lop = LastLayerOp;
                int stamp = Mathf.Max(op != null ? op.Stamp : -1, fop != null ? fop.Stamp : -1, sop != null ? sop.Stamp : -1,
                    mop != null ? mop.Stamp : -1, dop != null ? dop.Stamp : -1);
                stamp = Mathf.Max(stamp, lop != null ? lop.Stamp : -1);
                if (!_strokes.Exists(x => x.Serial > stamp))
                {
                    if (lop != null && lop.Stamp == stamp) UndoLayer(lop);
                    else if (dop != null && dop.Stamp == stamp) UndoStickerDelete(dop);
                    else if (mop != null && mop.Stamp == stamp) UndoMove(mop);
                    else if (sop != null && sop.Stamp == stamp)
                    {
                        _stickers.RemoveAt(_stickers.Count - 1);
                        if (_selected == sop) Deselect();
                        if (sop.Go != null) Destroy(sop.Go);
                    }
                    else if (fop != null && fop.Stamp == stamp)
                    {
                        _fillOps.RemoveAt(_fillOps.Count - 1);
                        _fill.Revert(fop.Change);
                    }
                    else
                    {
                        _eraseOps.RemoveAt(_eraseOps.Count - 1);
                        UndoErase(op);
                    }
                    Version++;
                    return;
                }
            }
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
            var s = NewStroke(color, width);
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
            _erase = null;
            _eraseOps.Clear();
            _eraseLast[0] = _eraseLast[1] = null;
            _fillOps.Clear();
            _fill?.Clear();
            ClearMoves();
            foreach (var st in _stickers) if (st.Go != null) Destroy(st.Go);
            _stickers.Clear();
            _layer = 0;
            Cleared?.Invoke();
        }

        public void SetAllVisible(bool visible)
        {
            foreach (var s in _strokes) s.SetVisible(visible);
            _fill?.SetVisible(visible);
            foreach (var st in _stickers) if (st.Go != null) st.Go.SetActive(visible && !st.Deleted);
            UpdateSelectionFrame();
        }
    }
}
