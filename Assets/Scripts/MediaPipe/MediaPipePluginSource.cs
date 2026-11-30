#if MEDIAPIPE_PLUGIN
// =====================================================================================================
// Nguồn bàn tay trên ĐIỆN THOẠI dùng MediaPipeUnityPlugin (homuler) — Tasks API "Hand Landmarker".
// Nằm trong assembly riêng VeCuChiTay.MediaPipe (defineConstraints: MEDIAPIPE_PLUGIN) → chỉ biên dịch khi đã
// import plugin VÀ thêm Scripting Define Symbol MEDIAPIPE_PLUGIN. Không có plugin, project vẫn biên dịch bình thường.
// Viết theo API của plugin bản 0.16.x (namespace Mediapipe.Tasks.Vision.HandLandmarker). Nếu bản plugin
// khác tên lớp/hàm, chỉ cần sửa trong file này — phần còn lại của game không đổi.
// Cần file mô hình "hand_landmarker.bytes" trong Assets/StreamingAssets (có sẵn trong gói plugin).
// =====================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using Mediapipe;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Unity;
using UnityEngine;
using VeCuChiTay.Core;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Camera trước 640x480 → Hand Landmarker (LIVE_STREAM, 1 bàn tay) → 21 landmark → GestureClassifier
    /// (+ chống nhấp nháy 4 frame) → ViewportPos + Gesture giống hệt bản Python/UDP.
    /// Kết quả trả về trên thread của MediaPipe → lưu bản sao có khóa; main thread đọc trong Tick().
    /// Nếu không có quyền camera / lỗi khởi tạo → IsAvailable = false, game tự dùng CHẠM.
    /// </summary>
    public class MediaPipePluginSource : MonoBehaviour, IMobileCameraSource
    {
        /// <summary>Tự đăng ký vào game khi assembly này được nạp (chỉ khi có plugin + define MEDIAPIPE_PLUGIN).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => MobileCameraSourceFactory.Factory = host => host.AddComponent<MediaPipePluginSource>();

        public const string ModelFile = "hand_landmarker.bytes";
        const int CamWidth = 640, CamHeight = 480, CamFps = 30;

        public string Name => "Camera (MediaPipe)";
        public bool IsAvailable => !_failed;
        public bool HasData => _running && Time.unscaledTime - _lastResultTime <= GameConfig.InputTimeout;
        public bool Detected { get; private set; }
        public Vector2 ViewportPos { get; private set; } = new Vector2(0.5f, 0.5f);
        public GestureType Gesture { get; private set; }
        public bool NeedsSmoothing => true;
        public bool SupportsDwell => true;
        public float Fps { get; private set; }
        public float LatencyMs { get; private set; }

        WebCamTexture _webcam;
        Texture2D _frame;
        Color32[] _pixels, _flipped;
        HandLandmarker _landmarker;
        readonly Stopwatch _clock = new Stopwatch();
        readonly GestureStabilizer _stabilizer = new GestureStabilizer(4);
        readonly List<Vector2> _landmarks = new List<Vector2>(21);

        // Dữ liệu chia sẻ với thread MediaPipe
        readonly object _lock = new object();
        readonly Vector2[] _shared = new Vector2[21];
        bool _sharedHasHand;
        long _sharedTs, _readTs;
        int _resultCount;

        bool _running, _failed, _starting;
        float _lastResultTime = -999f, _fpsTimer;
        long _lastSentTs = -1;

        public void StartCamera()
        {
            if (_running || _starting || _failed) return;
            _starting = true;
            StartCoroutine(StartRoutine());
        }

        IEnumerator StartRoutine()
        {
            // 1) Xin quyền camera
#if UNITY_ANDROID
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
                float t = 0f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) && t < 15f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) { Fail("Không có quyền camera"); yield break; }
#else
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
            if (!Application.HasUserAuthorization(UserAuthorization.WebCam)) { Fail("Không có quyền camera"); yield break; }
#endif
            // 2) Mở camera trước
            string device = null;
            foreach (var d in WebCamTexture.devices) if (d.isFrontFacing) { device = d.name; break; }
            if (device == null && WebCamTexture.devices.Length > 0) device = WebCamTexture.devices[0].name;
            if (device == null) { Fail("Không tìm thấy camera"); yield break; }
            _webcam = new WebCamTexture(device, CamWidth, CamHeight, CamFps);
            _webcam.Play();
            float wait = 0f;
            while (_webcam.width <= 16 && wait < 5f) { wait += Time.unscaledDeltaTime; yield return null; }
            if (_webcam.width <= 16) { Fail("Camera không khởi động"); yield break; }

            // 3) Nạp mô hình từ StreamingAssets và tạo Hand Landmarker
            AssetLoader.Provide(new StreamingAssetsResourceManager());
            yield return AssetLoader.PrepareAssetAsync(ModelFile);
            try
            {
                var options = new HandLandmarkerOptions(
                    new Mediapipe.Tasks.Core.BaseOptions(Mediapipe.Tasks.Core.BaseOptions.Delegate.CPU, modelAssetPath: ModelFile),
                    runningMode: Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM,
                    numHands: 1,
                    minHandDetectionConfidence: 0.6f,
                    minHandPresenceConfidence: 0.5f,
                    minTrackingConfidence: 0.5f,
                    resultCallback: OnResult);
                _landmarker = HandLandmarker.CreateFromOptions(options);
            }
            catch (Exception e)
            {
                Fail("Không tạo được HandLandmarker: " + e.Message);
                yield break;
            }

            _frame = new Texture2D(_webcam.width, _webcam.height, TextureFormat.RGBA32, false);
            _pixels = new Color32[_webcam.width * _webcam.height];
            _flipped = new Color32[_pixels.Length];
            _clock.Start();
            _running = true;
            _starting = false;
            Debug.Log($"[MediaPipe] Camera {device} {_webcam.width}x{_webcam.height}, xoay {_webcam.videoRotationAngle}°");
        }

        void Fail(string reason)
        {
            Debug.LogWarning("[MediaPipe] " + reason + " → dùng chạm.");
            _failed = true;
            _starting = false;
            Shutdown();
        }

        void Update()
        {
            if (!_running || _userPaused || _webcam == null || !_webcam.didUpdateThisFrame) return;
            // Chép khung hình camera, lật dọc (texture Unity gốc dưới-trái, MediaPipe gốc trên-trái)
            _webcam.GetPixels32(_pixels);
            int w = _webcam.width, h = _webcam.height;
            for (int y = 0; y < h; y++) Array.Copy(_pixels, y * w, _flipped, (h - 1 - y) * w, w);
            _frame.SetPixels32(_flipped);
            _frame.Apply(false);

            long ts = _clock.ElapsedMilliseconds;
            if (ts <= _lastSentTs) return;   // MediaPipe yêu cầu timestamp tăng dần
            _lastSentTs = ts;
            using (var image = new Image(ImageFormat.Types.Format.Srgba, w, h, w * 4, _frame.GetRawTextureData<byte>()))
                _landmarker.DetectAsync(image, ts);
        }

        /// <summary>Gọi trên thread MediaPipe: chỉ chép dữ liệu (không gọi Unity API).</summary>
        void OnResult(HandLandmarkerResult result, Image image, long timestampMs)
        {
            lock (_lock)
            {
                _sharedHasHand = result.handLandmarks != null && result.handLandmarks.Count > 0;
                if (_sharedHasHand)
                {
                    var lms = result.handLandmarks[0].landmarks;
                    for (int i = 0; i < 21 && i < lms.Count; i++) _shared[i] = new Vector2(lms[i].x, lms[i].y);
                }
                _sharedTs = timestampMs;
                _resultCount++;
            }
        }

        public void Tick(Camera cam)
        {
            if (!_running) return;
            bool hasHand;
            long ts;
            lock (_lock)
            {
                if (_sharedTs == _readTs) return;
                _readTs = ts = _sharedTs;
                hasHand = _sharedHasHand;
                _landmarks.Clear();
                if (hasHand) _landmarks.AddRange(_shared);
            }
            _lastResultTime = Time.unscaledTime;
            LatencyMs = Mathf.Max(0f, _clock.ElapsedMilliseconds - ts);

            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 1f)
            {
                lock (_lock) { Fps = _resultCount / _fpsTimer; _resultCount = 0; }
                _fpsTimer = 0f;
            }

            if (!hasHand)
            {
                Detected = false;
                _stabilizer.Reset();
                Gesture = GestureType.None;
                return;
            }
            Detected = true;
            // Cử chỉ: phân loại trên tọa độ ảnh (không phụ thuộc xoay/lật) + chống nhấp nháy 4 frame
            Gesture = _stabilizer.Update(GestureClassifier.Classify(_landmarks, _stabilizer.Current));
            ViewportPos = CameraCoords.ToViewport(_landmarks[8], _webcam.videoRotationAngle, true, GameConfig.MobileCameraMargin);
        }

        public void Shutdown()
        {
            _running = false;
            try { _landmarker?.Close(); } catch (Exception) { }
            _landmarker = null;
            if (_webcam != null) { _webcam.Stop(); _webcam = null; }
        }

        void OnDestroy() => Shutdown();

        bool _userPaused;

        /// <summary>Tạm dừng camera trước (khi vào AR dùng camera sau) / chạy lại.</summary>
        public void SetPaused(bool paused)
        {
            _userPaused = paused;
            if (_webcam == null) return;
            if (paused) _webcam.Stop(); else _webcam.Play();
        }

        void OnApplicationPause(bool paused)
        {
            if (_webcam == null) return;
            if (paused) _webcam.Pause(); else if (!_userPaused) _webcam.Play();
        }
    }
}
#endif
