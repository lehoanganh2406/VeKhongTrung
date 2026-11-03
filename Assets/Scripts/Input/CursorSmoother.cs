using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Làm mượt vị trí con trỏ bằng bộ lọc hàm mũ (exponential moving average) + vùng chết.
    ///
    ///   p(t) = p(t-1) + a * (x(t) - p(t-1))
    ///
    /// - a (alpha) nhỏ → mượt nhưng trễ; a lớn → bám nhanh nhưng rung.
    /// - a được quy đổi theo thời gian khung hình: a_dt = 1 - (1 - a)^(dt * 60)
    ///   để kết quả giống nhau ở mọi FPS.
    /// - Vùng chết (dead zone): nếu điểm mới cách điểm hiện tại nhỏ hơn deadZone
    ///   thì giữ nguyên → khử rung tay khi đứng yên.
    /// - Nếu dịch chuyển rất lớn (vung tay nhanh) thì tăng alpha để giảm độ trễ.
    /// </summary>
    public class CursorSmoother
    {
        public float Alpha;
        public float DeadZone;
        public float FastMoveDistance;

        Vector2 _value;
        bool _initialized;

        public CursorSmoother(float alpha, float deadZone, float fastMoveDistance)
        {
            Alpha = alpha;
            DeadZone = deadZone;
            FastMoveDistance = fastMoveDistance;
        }

        public Vector2 Value => _value;

        public void Reset(Vector2 value)
        {
            _value = value;
            _initialized = true;
        }

        public Vector2 Update(Vector2 target, float deltaTime)
        {
            if (!_initialized)
            {
                Reset(target);
                return _value;
            }
            Vector2 delta = target - _value;
            float dist = delta.magnitude;
            if (dist < DeadZone) return _value;

            float a = Mathf.Clamp01(Alpha);
            // Dịch chuyển lớn → alpha tăng dần lên 1 (giảm trễ khi di chuyển nhanh)
            if (FastMoveDistance > 0f)
                a = Mathf.Lerp(a, 1f, Mathf.Clamp01(dist / FastMoveDistance));
            float aDt = 1f - Mathf.Pow(1f - a, Mathf.Max(0f, deltaTime) * 60f);

            // Chỉ tiến phần vượt khỏi vùng chết để không bị "giật" khi ra khỏi vùng chết
            Vector2 effectiveTarget = target - delta / dist * DeadZone;
            _value += (effectiveTarget - _value) * aDt;
            return _value;
        }
    }
}
