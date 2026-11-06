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
        readonly CursorSmoother _smoother = new CursorSmoother(
            GameConfig.SmoothingAlpha, GameConfig.DeadZone, GameConfig.FastMoveDistance);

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

        /// <summary>Đổi camera (camera nằm trong scene Main, dịch vụ input sống xuyên scene).</summary>
        public void SetCamera(Camera cam)
        {
            Cam = cam;
            if (cam != null) _smoother.Reset(ViewportToWorld(ActiveSource != null ? ActiveSource.ViewportPos : new Vector2(0.5f, 0.5f)));
        }

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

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
                // Đặt lại bộ làm mượt để con trỏ không trượt từ vị trí cũ
                _smoother.Reset(ViewportToWorld(chosen.ViewportPos));
                SourceChanged?.Invoke(chosen);
            }

            var src = ActiveSource;
            PointerVisible = src.Detected;
            Gesture = src.Detected ? src.Gesture : GestureType.None;
            if (src.Detected || src == Pointer)
            {
                Vector2 target = ViewportToWorld(src.ViewportPos);
                WorldPosition = src.NeedsSmoothing ? _smoother.Update(target, Time.unscaledDeltaTime) : target;
                if (!src.NeedsSmoothing) _smoother.Reset(target);
            }
            ScreenPosition = Cam.WorldToScreenPoint(WorldPosition);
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

        Vector2 ViewportToWorld(Vector2 vp)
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
}
