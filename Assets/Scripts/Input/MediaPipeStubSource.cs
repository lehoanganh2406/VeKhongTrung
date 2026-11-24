using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>Nguồn camera điện thoại có thể bật bằng StartCamera().</summary>
    public interface IMobileCameraSource : IHandInputSource
    {
        void StartCamera();
        /// <summary>Tạm dừng / chạy lại camera (ví dụ khi vào AR dùng camera sau).</summary>
        void SetPaused(bool paused);
    }

    /// <summary>
    /// Chọn nguồn camera bàn tay:
    /// 1) assembly tùy chọn VeCuChiTay.MediaPipe (plugin MediaPipe native, define MEDIAPIPE_PLUGIN) tự gán Factory;
    /// 2) mặc định: InferenceHandSource — mạng BlazeHand chạy bằng Unity Inference Engine (mô hình trong Resources/AI/Hand);
    /// 3) thiếu mô hình → bản rỗng (chỉ chạm / chuột).
    /// </summary>
    public static class MobileCameraSourceFactory
    {
        public static System.Func<GameObject, IMobileCameraSource> Factory;

        public static IMobileCameraSource Create(GameObject host)
        {
            if (Factory != null) return Factory(host);
            if (BlazeHandTracker.ModelsAvailable) return host.AddComponent<InferenceHandSource>();
            return host.AddComponent<MediaPipeStubSource>();
        }
    }

    /// <summary>
    /// Bản rỗng khi không có cả plugin MediaPipe lẫn mô hình BlazeHand: luôn "không khả dụng" để HandInput dùng chạm/chuột.
    /// Bản thật: Assets/Scripts/MediaPipe/MediaPipePluginSource.cs.
    /// </summary>
    public class MediaPipeStubSource : MonoBehaviour, IMobileCameraSource
    {
        public string Name => "Camera (MediaPipe - chưa cài plugin)";
        public bool IsAvailable => false;
        public bool HasData => false;
        public bool Detected => false;
        public Vector2 ViewportPos => new Vector2(0.5f, 0.5f);
        public GestureType Gesture => GestureType.None;
        public bool NeedsSmoothing => true;
        public bool SupportsDwell => true;
        public float Fps => 0f;
        public float LatencyMs => 0f;
        public void StartCamera() { }
        public void SetPaused(bool paused) { }
        public void Tick(Camera cam) { }
        public void Shutdown() { }
    }
}
