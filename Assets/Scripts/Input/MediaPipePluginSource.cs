#if !MEDIAPIPE_PLUGIN
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Bản rỗng khi CHƯA cài MediaPipeUnityPlugin (không có define MEDIAPIPE_PLUGIN):
    /// luôn "không khả dụng" để HandInput dùng chạm/chuột. Bản thật ở MediaPipePluginSource.Plugin.cs.
    /// </summary>
    public class MediaPipePluginSource : MonoBehaviour, IHandInputSource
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
        public void Tick(Camera cam) { }
        public void Shutdown() { }
    }
}
#endif
