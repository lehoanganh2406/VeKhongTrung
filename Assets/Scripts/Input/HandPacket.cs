using System;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Gói tin JSON từ tracker Python (tên trường phải khớp JSON để JsonUtility đọc được):
    /// {"detected": true, "x": 0.52, "y": 0.31, "gesture": "draw", "fps": 28.5, "ts": 1700000000000,
    ///  "hands": [{"id": 1, "x": 0.52, "y": 0.31, "gesture": "draw"}, {"id": 0, "x": 0.2, "y": 0.4, "gesture": "hover"}]}
    /// x/y/gesture = tay đầu tiên (tương thích gói cũ). "hands" (tùy chọn) = mọi tay thấy được, id = 0 tay trái / 1 tay phải
    /// theo MediaPipe (ổn định hơn thứ tự trong danh sách).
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
        public HandPacketHand[] hands;
    }

    [Serializable]
    public class HandPacketHand
    {
        public int id = -1;
        public float x;
        public float y;
        public string gesture;
    }
}
