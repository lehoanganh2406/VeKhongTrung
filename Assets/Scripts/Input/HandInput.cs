using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nguồn input thống nhất cho toàn game: vị trí con trỏ (world + screen) và cử chỉ.
    ///
    /// Có nhiều nguồn (IHandInputSource), mỗi frame chọn một nguồn theo InputMode trong Cài đặt:
    /// - Auto: ưu tiên nguồn camera có dữ liệu (UDP Python trên desktop / MediaPipe plugin trên
    ///   điện thoại), nếu không có thì dùng chuột/chạm (PointerSource).
    /// - Camera: chỉ dùng camera (nếu mất dữ liệu quá InputTimeout vẫn rơi về chuột/chạm để không bị kẹt).
    /// - Pointer: chỉ dùng chuột/chạm.
    /// Nguồn camera được làm mượt bằng CursorSmoother; chuột/chạm thì không.
    ///
    /// HAI TAY: nguồn camera (IMultiHandSource) trả tối đa 2 tay; mỗi tay được gán vào một "khe" ổn định
    /// (HandSlotAssigner) với bộ làm mượt riêng → `Hands[0..1]`. Các thuộc tính cũ (Gesture, WorldPosition...) là của
    /// tay CHÍNH (`PrimarySlot`, giữ nguyên chừng nào tay đó còn thấy) → mọi chế độ một tay, nút dwell, con trỏ không đổi.
    /// `WantTwoHands` (Tự do bật) báo nguồn tìm tay thứ hai và cho DrawingManager vẽ bằng cả hai tay.
    /// Chạy trước các script khác trong frame (DefaultExecutionOrder) để mọi nơi đọc cùng một trạng thái.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HandInput : MonoBehaviour
    {
        public static HandInput Instance { get; private set; }

        public Camera Cam { get; private set; }
        public UdpHandSource Udp { get; private set; }
        public PointerSource Pointer { get; private set; }
        public IHandInputSource MobileCamera { get; private set; }
        public IHandInputSource ActiveSource { get; private set; }
        public UDPReceiver Receiver => Udp?.Receiver;

        /// <summary>Hand = nguồn camera (UDP/plugin), Mouse = chuột/chạm.</summary>
        public InputSource Source => ActiveSource == Pointer ? InputSource.Mouse : InputSource.Hand;
        public GestureType Gesture { get; private set; } = GestureType.None;
        public GestureType PreviousGesture { get; private set; } = GestureType.None;
        public Vector2 WorldPosition { get; private set; }
        public Vector2 ScreenPosition { get; private set; }
        public bool PointerVisible { get; private set; } = true;
        public bool SupportsDwell => ActiveSource != null && ActiveSource.SupportsDwell;

        public const int MaxHands = HandSlotAssigner.Slots;
        /// <summary>Hai khe bàn tay (khe 1 chỉ có dữ liệu khi nguồn camera thấy tay thứ hai).</summary>
        public HandPointer[] Hands { get; } = { new HandPointer(0), new HandPointer(1) };
        /// <summary>Khe của tay chính (con trỏ, nút, các chế độ một tay).</summary>
        public int PrimarySlot { get; private set; }
        public HandPointer Primary => Hands[PrimarySlot];
        /// <summary>Chế độ đang chơi muốn dùng hai tay (Tự do bật khi "2 tay" được chọn).</summary>
        public static bool WantTwoHands { get; set; }
        /// <summary>Đang thực sự vẽ được bằng hai tay: chế độ muốn + nguồn đang dùng thấy được nhiều tay.</summary>
        public bool TwoHandsActive => WantTwoHands && !_forcePointer && ActiveSource is IMultiHandSource;
        public int VisibleHandCount => (Hands[0].Visible ? 1 : 0) + (Hands[1].Visible ? 1 : 0);

        public float TrackerFps => ActiveSource?.Fps ?? 0f;
        public float LatencyMs => ActiveSource?.LatencyMs ?? 0f;
        public string SourceName => ActiveSource?.Name ?? "-";

        /// <summary>Phát ra mỗi khi xử lý một gói UDP mới (dùng cho ghi log đánh giá).</summary>
        public event Action<HandPacket, float> PacketProcessed;
        public event Action<IHandInputSource> SourceChanged;

        readonly List<IHandInputSource> _sources = new List<IHandInputSource>();

        static bool _forcePointer;
        /// <summary>
        /// Ép dùng chuột/chạm (ví dụ trong AR: chỉ dùng chạm) và TẠM DỪNG camera trước của MediaPipe
        /// để không tranh camera với AR (camera sau).
        /// </summary>
        public static bool ForcePointer
        {
            get => _forcePointer;
            set
            {
                _forcePointer = value;
                if (Instance != null && Instance.MobileCamera is IMobileCameraSource m) m.SetPaused(value);
            }
        }
        // Bộ đệm cho HandSlotAssigner
        readonly bool[] _prevVisible = new bool[MaxHands], _fresh = new bool[MaxHands];
        readonly Vector2[] _prevPos = new Vector2[MaxHands];
        readonly int[] _prevId = new int[MaxHands];
        readonly int[] _slotOfHand = new int[8];
        readonly List<HandSample> _frameHands = new List<HandSample>(MaxHands);

        public void Init(Camera cam, UDPReceiver receiver, IHandInputSource mobileCamera)
        {
            Instance = this;
            Cam = cam;
            if (receiver != null)
            {
                Udp = new UdpHandSource(receiver);
                Udp.PacketProcessed += (p, l) => PacketProcessed?.Invoke(p, l);
                _sources.Add(Udp);
            }
            MobileCamera = mobileCamera;
            if (mobileCamera != null) _sources.Add(mobileCamera);
            Pointer = new PointerSource();
            _sources.Add(Pointer);
            ActiveSource = Pointer;
        }

        /// <summary>Thêm nguồn ƯU TIÊN CAO NHẤT (test PlayMode: camera giả thấy hai tay).</summary>
        public void AddSource(IHandInputSource source)
        {
            if (source != null && !_sources.Contains(source)) _sources.Insert(0, source);
        }

        public void RemoveSource(IHandInputSource source) => _sources.Remove(source);

        /// <summary>Đổi camera (camera nằm trong scene Main, dịch vụ input sống xuyên scene).</summary>
        public void SetCamera(Camera cam)
        {
            Cam = cam;
            if (cam == null) return;
            var target = ViewportToWorld(ActiveSource != null ? ActiveSource.ViewportPos : new Vector2(0.5f, 0.5f));
            foreach (var h in Hands) h.Reset(target);
        }

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => WantTwoHands = false;

        void OnDestroy()
        {
            foreach (var s in _sources) s.Shutdown();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Cam == null) return;
            PreviousGesture = Gesture;
            foreach (var s in _sources) s.Tick(Cam);

            var chosen = ChooseSource(GameSettings.Current.inputMode);
            if (chosen != ActiveSource)
            {
                ActiveSource = chosen;
                // Đặt lại các tay để con trỏ không trượt từ vị trí cũ
                var target = ViewportToWorld(chosen.ViewportPos);
                foreach (var h in Hands) { h.Reset(target); h.Visible = false; h.Id = -1; }
                PrimarySlot = 0;
                SourceChanged?.Invoke(chosen);
            }

            var src = ActiveSource;
            if (src is IMultiHandSource multi)
            {
                multi.RequestedHands = WantTwoHands ? MaxHands : 1;
                UpdateMultiHands(multi);
            }
            else UpdateSingleHand(src);

            // Tay chính "dính": chỉ đổi sang khe kia khi tay chính mất mà tay kia còn
            if (!Hands[PrimarySlot].Visible && Hands[1 - PrimarySlot].Visible) PrimarySlot = 1 - PrimarySlot;
            foreach (var h in Hands) h.ScreenPosition = Cam.WorldToScreenPoint(h.WorldPosition);

            var p = Primary;
            PointerVisible = p.Visible;
            Gesture = p.Visible ? p.Gesture : GestureType.None;
            WorldPosition = p.WorldPosition;
            ScreenPosition = p.ScreenPosition;
        }

        /// <summary>Nguồn một tay (chuột/chạm, plugin cũ): mọi thứ vào khe 0, như trước khi có hai tay.</summary>
        void UpdateSingleHand(IHandInputSource src)
        {
            var h = Hands[0];
            h.Fresh = false;
            h.Id = -1;
            h.Visible = src.Detected;
            h.Gesture = src.Detected ? src.Gesture : GestureType.None;
            if (src.Detected || src == Pointer) h.Move(ViewportToWorld(src.ViewportPos), src.NeedsSmoothing, Time.unscaledDeltaTime);
            var other = Hands[1];
            other.Visible = false;
            other.Gesture = GestureType.None;
            other.Fresh = false;
            other.Id = -1;
            PrimarySlot = 0;
        }

        void UpdateMultiHands(IMultiHandSource src)
        {
            _frameHands.Clear();
            if (src.Detected)
            {
                var list = src.Hands;
                for (int i = 0; i < list.Count && _frameHands.Count < MaxHands; i++) _frameHands.Add(list[i]);
            }
            for (int s = 0; s < MaxHands; s++)
            {
                _prevVisible[s] = Hands[s].Visible;
                _prevPos[s] = Hands[s].Viewport;
                _prevId[s] = Hands[s].Id;
            }
            HandSlotAssigner.Assign(_prevVisible, _prevPos, _prevId, _frameHands, _slotOfHand, _fresh);

            foreach (var h in Hands) h.Visible = false;
            for (int i = 0; i < _frameHands.Count; i++)
            {
                int slot = _slotOfHand[i];
                if (slot < 0) continue;
                var h = Hands[slot];
                var sample = _frameHands[i];
                h.Visible = true;
                h.Fresh = _fresh[slot];
                h.Id = sample.Id;
                h.Gesture = sample.Gesture;
                h.Viewport = sample.ViewportPos;
                var target = ViewportToWorld(sample.ViewportPos);
                if (h.Fresh) h.Reset(target);
                else h.Move(target, src.NeedsSmoothing, Time.unscaledDeltaTime);
            }
            foreach (var h in Hands)
            {
                if (h.Visible) continue;
                h.Gesture = GestureType.None;
                h.Fresh = false;
            }
        }

        /// <summary>Chọn nguồn theo chế độ: nguồn camera có dữ liệu được ưu tiên, chuột/chạm là dự phòng.</summary>
        IHandInputSource ChooseSource(InputMode mode)
        {
            if (mode != InputMode.Pointer && !_forcePointer)
            {
                foreach (var s in _sources)
                    if (s != Pointer && s.IsAvailable && s.HasData) return s;
            }
            return Pointer;
        }

        public Vector2 ViewportToWorld(Vector2 vp)
        {
            Vector3 w = Cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, -Cam.transform.position.z));
            return new Vector2(w.x, w.y);
        }

        /// <summary>Danh sách tên nguồn (cho màn Cài đặt).</summary>
        public static string ModeName(InputMode m)
        {
            switch (m)
            {
                case InputMode.Camera: return "Camera (bàn tay)";
                case InputMode.Pointer: return Application.isMobilePlatform ? "Chạm" : "Chuột";
                default: return "Tự động";
            }
        }
    }

    /// <summary>Trạng thái MỘT bàn tay (một khe) sau khi làm mượt.</summary>
    public class HandPointer
    {
        public readonly int Slot;
        public bool Visible;
        /// <summary>Khung này khe vừa nhận một bàn tay khác (mới xuất hiện / đổi tay) → không nối nét từ vị trí cũ.</summary>
        public bool Fresh;
        public int Id = -1;
        public GestureType Gesture = GestureType.None;
        public Vector2 Viewport = new Vector2(0.5f, 0.5f);
        public Vector2 WorldPosition;
        public Vector2 ScreenPosition;
        readonly CursorSmoother _smoother = new CursorSmoother(
            GameConfig.SmoothingAlpha, GameConfig.DeadZone, GameConfig.FastMoveDistance);

        public HandPointer(int slot) { Slot = slot; }

        public bool Drawing => Visible && Gesture == GestureType.Draw;

        public void Reset(Vector2 world)
        {
            _smoother.Reset(world);
            WorldPosition = world;
        }

        public void Move(Vector2 target, bool smooth, float dt)
        {
            WorldPosition = smooth ? _smoother.Update(target, dt) : target;
            if (!smooth) _smoother.Reset(target);
        }
    }
}
