using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Một nguồn cung cấp vị trí con trỏ + cử chỉ. HandInput chọn một nguồn đang có dữ liệu.
    /// Các nguồn: UdpHandSource (Python trên desktop), PointerSource (chuột / chạm),
    /// MediaPipePluginSource (camera trên điện thoại, cần plugin).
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

    /// <summary>Lựa chọn nguồn input trong Cài đặt.</summary>
    public enum InputMode
    {
        Auto,       // tự chọn theo nền tảng và dữ liệu
        Camera,     // bàn tay qua camera (UDP Python trên desktop, plugin MediaPipe trên điện thoại)
        Pointer,    // chỉ chuột / chạm
    }
}
