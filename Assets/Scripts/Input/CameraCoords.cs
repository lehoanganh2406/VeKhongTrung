using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Đổi tọa độ landmark (chuẩn hóa 0..1, gốc TRÊN-trái theo quy ước MediaPipe) của ảnh camera sang viewport
    /// Unity (0..1, gốc DƯỚI-trái), có tính:
    /// - rotation: WebCamTexture.videoRotationAngle (0/90/180/270) — ảnh cảm biến bị xoay so với màn hình;
    /// - mirror: lật gương (camera trước) để bé giơ tay phải thì con trỏ đi sang phải;
    /// - margin: vùng hoạt động [margin, 1 − margin] được ánh xạ ra toàn màn hình (như bản Python).
    /// Không phụ thuộc plugin → unit test được.
    /// </summary>
    public static class CameraCoords
    {
        public static Vector2 ToViewport(Vector2 lm, int rotationDeg, bool mirror, float margin)
        {
            // 1) Gốc trên-trái → gốc dưới-trái
            Vector2 p = new Vector2(lm.x, 1f - lm.y);
            // 2) Xoay ngược góc xoay của cảm biến quanh tâm ảnh (theo chiều kim đồng hồ rotationDeg)
            switch (((rotationDeg % 360) + 360) % 360)
            {
                case 90: p = new Vector2(1f - p.y, p.x); break;
                case 180: p = new Vector2(1f - p.x, 1f - p.y); break;
                case 270: p = new Vector2(p.y, 1f - p.x); break;
            }
            // 3) Lật gương
            if (mirror) p.x = 1f - p.x;
            // 4) Vùng hoạt động
            return new Vector2(GestureClassifier.RemapActiveArea(p.x, margin), GestureClassifier.RemapActiveArea(p.y, margin));
        }
    }
}
