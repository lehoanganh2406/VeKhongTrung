using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nguồn chuột (desktop) hoặc CHẠM (điện thoại): giữ chuột trái / chạm giữ = Draw, còn lại = Hover.
    /// Luôn có dữ liệu → là nguồn dự phòng cuối cùng.
    /// Trên màn hình cảm ứng, khi không chạm thì coi như "không thấy tay" (ẩn con trỏ, không dwell).
    /// </summary>
    public class PointerSource : IHandInputSource
    {
        Vector2 _viewport = new Vector2(0.5f, 0.5f);
        bool _detected = true;
        GestureType _gesture = GestureType.Hover;

        public string Name => InputCompat.IsMobile ? "Chạm" : "Chuột";
        public bool IsAvailable => true;
        public bool HasData => true;
        public bool Detected => _detected;
        public Vector2 ViewportPos => _viewport;
        public GestureType Gesture => _gesture;
        public bool NeedsSmoothing => false;
        public bool SupportsDwell => false;
        public float Fps => 0f;
        public float LatencyMs => 0f;

        public void Tick(Camera cam)
        {
            Vector2 p = InputCompat.PointerPosition;
            bool held = InputCompat.PointerHeld;
            bool touch = InputCompat.PointerIsTouch;
            if (cam != null && cam.pixelWidth > 0 && cam.pixelHeight > 0 && (touch || !InputCompat.IsMobile))
                _viewport = new Vector2(p.x / cam.pixelWidth, p.y / cam.pixelHeight);
            _gesture = held ? GestureType.Draw : GestureType.Hover;
            // Màn hình cảm ứng: chỉ "thấy" khi đang chạm
            _detected = !InputCompat.IsMobile || touch;
        }

        public void Shutdown() { }
    }
}
