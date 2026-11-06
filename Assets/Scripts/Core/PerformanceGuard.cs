using UnityEngine;
using VeCuChiTay.Inputs;
using VeCuChiTay.UI;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Giữ hiệu năng trên điện thoại: đo FPS trung bình mỗi cửa sổ 5 giây khi đang dùng camera (nhận diện tay).
    /// Nếu FPS &lt; GameConfig.MinFpsForHandTracking hai lần liên tiếp → tắt nhận diện tay (ép dùng chạm, dừng camera)
    /// và gợi ý bé chạm để vẽ. Có thể bật lại trong Cài đặt → Điều khiển.
    /// </summary>
    public class PerformanceGuard : MonoBehaviour
    {
        ToastUI _toast;
        float _window, _frames;
        int _lowCount;
        public bool HandTrackingDisabled { get; private set; }
        public float AverageFps { get; private set; } = 60f;

        public void Init(ToastUI toast)
        {
            _toast = toast;
            GameSettings.Changed += () =>
            {
                // Người dùng chủ động chọn lại Camera trong Cài đặt → cho thử lại
                if (HandTrackingDisabled && GameSettings.Current.inputMode == InputMode.Camera)
                {
                    HandTrackingDisabled = false;
                    HandInput.ForcePointer = false;
                    _lowCount = 0;
                }
            };
        }

        void Update()
        {
            _window += Time.unscaledDeltaTime;
            _frames++;
            if (_window < 5f) return;
            AverageFps = _frames / _window;
            _window = 0f;
            _frames = 0;
            var hand = HandInput.Instance;
            bool usingCamera = hand != null && hand.Source == InputSource.Hand && Application.isMobilePlatform;
            if (!usingCamera || HandTrackingDisabled) { _lowCount = 0; return; }
            _lowCount = AverageFps < GameConfig.MinFpsForHandTracking ? _lowCount + 1 : 0;
            if (_lowCount < 2) return;
            HandTrackingDisabled = true;
            HandInput.ForcePointer = true;
            _toast?.Show($"Máy hơi chậm ({AverageFps:0} FPS) — đã tắt nhận diện tay bằng camera.\nBé hãy CHẠM màn hình để vẽ nhé!", 5f,
                new Color(1f, 0.85f, 0.5f));
        }
    }
}
