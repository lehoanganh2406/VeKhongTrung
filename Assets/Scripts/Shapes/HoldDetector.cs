using UnityEngine;

namespace VeCuChiTay.Shapes
{
    /// <summary>
    /// Phát hiện "giữ yên" khi đang vẽ:
    /// - Lưu một điểm neo (anchor). Nếu con trỏ đi ra khỏi vòng tròn bán kính Radius quanh neo
    ///   thì đặt lại neo tại vị trí mới và đếm lại thời gian.
    /// - Nếu con trỏ ở trong vòng tròn liên tục Duration giây → kích hoạt.
    /// - HoldStartIndex = chỉ số điểm của nét lúc bắt đầu giữ; các điểm sau đó chỉ là rung tay
    ///   và sẽ bị cắt bỏ trước khi nhận dạng.
    /// Lớp thuần C# (không MonoBehaviour) để unit test được.
    /// </summary>
    public class HoldDetector
    {
        public float Radius;
        public float Duration;

        Vector2 _anchor;
        bool _hasAnchor;
        bool _fired;

        public float Elapsed { get; private set; }
        public int HoldStartIndex { get; private set; }
        public float Progress => Duration > 0f ? Mathf.Clamp01(Elapsed / Duration) : 0f;

        public HoldDetector(float radius, float duration)
        {
            Radius = radius;
            Duration = duration;
        }

        public void Reset()
        {
            _hasAnchor = false;
            _fired = false;
            Elapsed = 0f;
            HoldStartIndex = 0;
        }

        /// <summary>
        /// Gọi mỗi frame khi đang vẽ. pointCount = số điểm hiện có của nét.
        /// Trả về true đúng một lần khi đủ thời gian giữ yên.
        /// </summary>
        public bool Update(Vector2 position, int pointCount, float deltaTime)
        {
            if (!_hasAnchor || (position - _anchor).sqrMagnitude > Radius * Radius)
            {
                _anchor = position;
                _hasAnchor = true;
                _fired = false;
                Elapsed = 0f;
                HoldStartIndex = Mathf.Max(0, pointCount - 1);
                return false;
            }
            Elapsed += deltaTime;
            if (!_fired && Elapsed >= Duration)
            {
                _fired = true;
                return true;
            }
            return false;
        }
    }
}
