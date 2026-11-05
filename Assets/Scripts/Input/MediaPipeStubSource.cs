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
    /// Điểm nối với assembly tùy chọn VeCuChiTay.MediaPipe (chỉ biên dịch khi có define MEDIAPIPE_PLUGIN):
    /// assembly đó tự gán Factory lúc khởi động. Không có plugin → Factory = null → dùng bản rỗng.
    /// </summary>
    public static class MobileCameraSourceFactory
    {
        public static System.Func<GameObject, IMobileCameraSource> Factory;

        public static IMobileCameraSource Create(GameObject host) =>
            Factory != null ? Factory(host) : host.AddComponent<MediaPipeStubSource>();
    }

    /// <summary>
    /// Bản rỗng khi CHƯA cài MediaPipeUnityPlugin: luôn "không khả dụng" để HandInput dùng chạm/chuột.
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
