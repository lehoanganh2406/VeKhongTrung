using System;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Gói tin JSON từ tracker Python (tên trường phải khớp JSON để JsonUtility đọc được):
    /// {"detected": true, "x": 0.52, "y": 0.31, "gesture": "draw", "fps": 28.5, "ts": 1700000000000}
    /// </summary>
    [Serializable]
    public class HandPacket
    {
        public bool detected;
        public float x;
        public float y;
        public string gesture;
        public float fps;
        public long ts;
    }
}
