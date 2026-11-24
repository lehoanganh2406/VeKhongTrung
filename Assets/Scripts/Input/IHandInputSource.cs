using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Một nguồn cung cấp vị trí con trỏ + cử chỉ. HandInput chọn một nguồn đang có dữ liệu.
    /// Các nguồn: UdpHandSource (Python trên desktop), PointerSource (chuột / chạm),
    /// InferenceHandSource (camera + mạng BlazeHand trên Inference Engine), MediaPipePluginSource (tùy chọn, cần plugin).
    /// </summary>
    public interface IHandInputSource
    {
        string Name { get; }
        /// <summary>Nguồn dùng được trên thiết bị này (ví dụ plugin đã cài).</summary>
        bool IsAvailable { get; }
        /// <summary>Đang có dữ liệu mới (ví dụ nhận gói UDP trong 1 giây gần nhất).</summary>
        bool HasData { get; }
        /// <summary>Có thấy bàn tay/ngón tay không (để hiện con trỏ, dwell nút).</summary>
        bool Detected { get; }
        /// <summary>Vị trí chuẩn hóa 0..1 theo viewport (0,0 = góc dưới trái).</summary>
        Vector2 ViewportPos { get; }
        GestureType Gesture { get; }
        /// <summary>Có cần làm mượt không (camera thì cần, chuột/chạm thì không).</summary>
        bool NeedsSmoothing { get; }
        /// <summary>Cho phép kích hoạt nút bằng cách giữ con trỏ (dwell).</summary>
        bool SupportsDwell { get; }
        float Fps { get; }
        float LatencyMs { get; }
        /// <summary>Gọi mỗi frame trên main thread.</summary>
        void Tick(Camera cam);
        void Shutdown();
    }

    /// <summary>Một bàn tay trong khung hình: mã định danh của nguồn (−1 = không có), vị trí viewport, cử chỉ.</summary>
    public struct HandSample
    {
        public int Id;
        public Vector2 ViewportPos;
        public GestureType Gesture;

        public HandSample(int id, Vector2 viewportPos, GestureType gesture)
        {
            Id = id;
            ViewportPos = viewportPos;
            Gesture = gesture;
        }
    }

    /// <summary>
    /// Nguồn thấy được NHIỀU bàn tay (camera): danh sách tay của khung gần nhất (≤ 2, không cần đúng thứ tự —
    /// HandInput tự gán tay vào "khe" ổn định bằng HandSlotAssigner). Các thuộc tính đơn của IHandInputSource = tay đầu tiên.
    /// </summary>
    public interface IMultiHandSource : IHandInputSource
    {
        IReadOnlyList<HandSample> Hands { get; }
        /// <summary>Số tay game đang cần (1 hoặc 2) — nguồn tốn công cho tay thứ hai chỉ khi cần.</summary>
        int RequestedHands { get; set; }
    }

    /// <summary>Lựa chọn nguồn input trong Cài đặt.</summary>
    public enum InputMode
    {
        Auto,       // tự chọn theo nền tảng và dữ liệu
        Camera,     // bàn tay qua camera (UDP Python hoặc AI trong app trên desktop; AI trong app trên điện thoại)
        Pointer,    // chỉ chuột / chạm
    }
}
