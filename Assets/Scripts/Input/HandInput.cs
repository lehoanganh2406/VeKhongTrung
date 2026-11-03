using System;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nguồn input thống nhất cho toàn game: vị trí con trỏ (world + screen) và cử chỉ.
    ///
    /// - Nếu đang nhận gói UDP từ tracker → dùng bàn tay (vị trí được làm mượt bằng CursorSmoother).
    /// - Nếu quá GameConfig.InputTimeout giây không có gói UDP → tự chuyển sang CHUỘT:
    ///   giữ chuột trái = Draw, còn lại = Hover.
    /// Chạy trước các script khác trong frame (DefaultExecutionOrder) để mọi nơi đọc cùng một trạng thái.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HandInput : MonoBehaviour
    {
        public static HandInput Instance { get; private set; }

        public UDPReceiver Receiver { get; private set; }
        public Camera Cam { get; private set; }

        public InputSource Source { get; private set; } = InputSource.Mouse;
        public GestureType Gesture { get; private set; } = GestureType.None;
        /// <summary>Gesture ở frame trước (để phát hiện thay đổi).</summary>
        public GestureType PreviousGesture { get; private set; } = GestureType.None;
        public Vector2 WorldPosition { get; private set; }
        public Vector2 ScreenPosition { get; private set; }
        /// <summary>Bàn tay có đang được thấy không (luôn true khi dùng chuột).</summary>
        public bool PointerVisible { get; private set; } = true;

        public float TrackerFps { get; private set; }
        /// <summary>Độ trễ (ms) = thời điểm Unity xử lý gói - "ts" lúc Python chụp frame.</summary>
        public float LatencyMs { get; private set; }
        /// <summary>Phát ra mỗi khi xử lý một gói UDP mới (dùng cho ghi log đánh giá).</summary>
        public event Action<HandPacket, float> PacketProcessed;
        public event Action<InputSource> SourceChanged;

        readonly CursorSmoother _smoother = new CursorSmoother(
            GameConfig.SmoothingAlpha, GameConfig.DeadZone, GameConfig.FastMoveDistance);
        HandPacket _lastPacket;
        float _lastPacketTime = -999f;

        public void Init(Camera cam, UDPReceiver receiver)
        {
            Instance = this;
            Cam = cam;
            Receiver = receiver;
        }

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Cam == null) return;
            PreviousGesture = Gesture;
            PollNetwork();

            bool handActive = Time.unscaledTime - _lastPacketTime <= GameConfig.InputTimeout;
            var newSource = handActive ? InputSource.Hand : InputSource.Mouse;
            if (newSource != Source)
            {
                Source = newSource;
                // Đặt lại bộ làm mượt để con trỏ không trượt từ vị trí cũ
                if (Source == InputSource.Hand && _lastPacket != null)
                    _smoother.Reset(ViewportToWorld(new Vector2(_lastPacket.x, _lastPacket.y)));
                SourceChanged?.Invoke(Source);
            }

            if (Source == InputSource.Hand) UpdateFromHand();
            else UpdateFromMouse();

            ScreenPosition = Cam.WorldToScreenPoint(WorldPosition);
        }

        /// <summary>Đọc gói mới nhất từ UDPReceiver (nếu có) và parse JSON trên main thread.</summary>
        void PollNetwork()
        {
            if (Receiver == null || !Receiver.TryGetLatest(out string json)) return;
            HandPacket p;
            try { p = JsonUtility.FromJson<HandPacket>(json); }
            catch (Exception) { return; }
            if (p == null) return;

            _lastPacket = p;
            _lastPacketTime = Time.unscaledTime;
            TrackerFps = p.fps;
            if (p.ts > 0)
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                LatencyMs = Mathf.Max(0f, now - p.ts);
            }
            PacketProcessed?.Invoke(p, LatencyMs);
        }

        void UpdateFromHand()
        {
            var p = _lastPacket;
            if (p == null || !p.detected)
            {
                // Mất bàn tay: giữ vị trí cũ, cử chỉ None
                Gesture = GestureType.None;
                PointerVisible = false;
                return;
            }
            PointerVisible = true;
            Gesture = GestureTypeExt.Parse(p.gesture);
            Vector2 target = ViewportToWorld(new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y)));
            WorldPosition = _smoother.Update(target, Time.unscaledDeltaTime);
        }

        void UpdateFromMouse()
        {
            PointerVisible = true;
            Vector2 mouse = InputCompat.MousePosition;
            Vector3 w = Cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -Cam.transform.position.z));
            WorldPosition = new Vector2(w.x, w.y);
            Gesture = InputCompat.MouseHeld ? GestureType.Draw : GestureType.Hover;
        }

        Vector2 ViewportToWorld(Vector2 vp)
        {
            Vector3 w = Cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, -Cam.transform.position.z));
            return new Vector2(w.x, w.y);
        }

        public string SourceName => Source == InputSource.Hand ? "Bàn tay (UDP)" : "Chuột (dự phòng)";
    }
}
