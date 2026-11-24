using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nguồn bàn tay qua CAMERA TRƯỚC, nhận diện bằng deep learning ngay trên thiết bị (BlazeHandTracker / Inference Engine):
    /// camera 640×480 → 21 điểm khớp tay → GestureClassifier (giống hệt bản Python) + chống nhấp nháy 4 khung
    /// → ViewportPos (đầu ngón trỏ, lật gương, vùng hoạt động) + Gesture. Không cần plugin MediaPipe native.
    /// Điện thoại: bật khi chế độ điều khiển khác "Chạm". Máy tính / Editor: bật khi chọn "Camera (bàn tay)" (không cần Python).
    /// Mỗi lúc chỉ xử lý MỘT khung (khung đến khi đang bận bị bỏ qua) → không dồn việc, không chặn khung hình.
    /// Không có quyền camera / lỗi → IsAvailable = false, game tự dùng chạm / chuột.
    /// HAI TAY (IMultiHandSource): RequestedHands = 2 (chế độ Tự do) → tracker bám tối đa 2 tay, mỗi tay một bộ chống nhấp
    /// nháy cử chỉ riêng theo mã tay ổn định của tracker. Chế độ một tay chỉ tốn công cho một tay.
    /// </summary>
    public class InferenceHandSource : MonoBehaviour, IMobileCameraSource, IMultiHandSource
    {
        const int CamWidth = 640, CamHeight = 480, CamFps = 30;

        public string Name => "Camera (AI bàn tay)";
        public bool IsAvailable => !_failed && BlazeHandTracker.ModelsAvailable;
        public bool HasData => _running && !_userPaused && Time.unscaledTime - _lastResultTime <= GameConfig.InputTimeout;
        public bool Detected { get; private set; }
        public Vector2 ViewportPos { get; private set; } = new Vector2(0.5f, 0.5f);
        public GestureType Gesture { get; private set; }
        public bool NeedsSmoothing => true;
        public bool SupportsDwell => true;
        public float Fps { get; private set; }
        public float LatencyMs { get; private set; }
        /// <summary>Thời gian suy luận trung bình (ms) mỗi khung — hiện ở nhãn debug / CSV đánh giá.</summary>
        public float InferenceMs { get; private set; }
        public string Status { get; private set; } = "Chưa bật";
        /// <summary>21 điểm gần nhất của tay đầu tiên (chuẩn hóa 0..1, gốc trên-trái kiểu MediaPipe) — để vẽ khung xương debug.</summary>
        public IReadOnlyList<Vector2> Landmarks => _normalized[0];
        public IReadOnlyList<HandSample> Hands => _hands;
        public int RequestedHands { get; set; } = 1;
        /// <summary>Số tay thấy ở khung gần nhất.</summary>
        public int HandCount => _hands.Count;

        WebCamTexture _webcam;
        Color32[] _pixels;
        BlazeHandTracker _tracker;
        const int MaxHands = BlazeHandTracker.MaxSupportedHands;
        readonly Vector2[][] _texLandmarks = { new Vector2[BlazeHandMath.NumKeypoints], new Vector2[BlazeHandMath.NumKeypoints] };
        readonly int[] _ids = new int[MaxHands], _resultIds = new int[MaxHands];
        readonly List<Vector2>[] _normalized = { new List<Vector2>(BlazeHandMath.NumKeypoints), new List<Vector2>(BlazeHandMath.NumKeypoints) };
        readonly List<HandSample> _hands = new List<HandSample>(MaxHands);
        // Bộ chống nhấp nháy cử chỉ theo mã tay (mã của tracker ổn định khi còn bám theo)
        readonly Dictionary<int, GestureStabilizer> _stabilizers = new Dictionary<int, GestureStabilizer>();
        readonly List<int> _staleIds = new List<int>();
        int _handCount;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        bool _running, _failed, _starting, _busy, _userPaused, _fresh;
        float _lastResultTime = -999f, _fpsTimer;
        int _resultCount;

        public void StartCamera()
        {
            if (_running || _starting || _failed) return;
            if (!BlazeHandTracker.ModelsAvailable) { Fail("Thiếu mô hình Resources/AI/Hand"); return; }
            _starting = true;
            StartCoroutine(StartRoutine());
        }

        IEnumerator StartRoutine()
        {
            Status = "Đang xin quyền camera";
#if UNITY_ANDROID && !UNITY_EDITOR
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
            string device = null;
            foreach (var d in WebCamTexture.devices) if (d.isFrontFacing) { device = d.name; break; }
            if (device == null && WebCamTexture.devices.Length > 0) device = WebCamTexture.devices[0].name;
            if (device == null) { Fail("Không tìm thấy camera"); yield break; }
            _webcam = new WebCamTexture(device, CamWidth, CamHeight, CamFps);
            _webcam.Play();
            float wait = 0f;
            while (_webcam.width <= 16 && wait < 5f) { wait += Time.unscaledDeltaTime; yield return null; }
            if (_webcam.width <= 16) { Fail("Camera không khởi động"); yield break; }

            Status = "Đang nạp mô hình bàn tay";
            yield return null;
            try { _tracker = new BlazeHandTracker(GameConfig.HandTrackingPreferGpu); }
            catch (Exception e) { Fail("Không nạp được mô hình bàn tay: " + e.Message); yield break; }
            _pixels = new Color32[_webcam.width * _webcam.height];
            _running = true;
            _starting = false;
            Status = $"{device} {_webcam.width}x{_webcam.height}, {_tracker.Backend}";
            Debug.Log($"[Hand] Camera {Status}, xoay {_webcam.videoRotationAngle}°, lật dọc {_webcam.videoVerticallyMirrored}");
        }

        void Fail(string reason)
        {
            Debug.LogWarning("[Hand] " + reason + " → dùng chạm / chuột.");
            Status = reason;
            _failed = true;
            _starting = false;
            Shutdown();
        }

        void Update()
        {
            if (!_running || _userPaused || _busy || _webcam == null || !_webcam.didUpdateThisFrame) return;
            if (_pixels.Length != _webcam.width * _webcam.height) _pixels = new Color32[_webcam.width * _webcam.height];
            _webcam.GetPixels32(_pixels);
            ProcessFrame(_webcam.width, _webcam.height, _webcam.videoVerticallyMirrored);
        }

        async void ProcessFrame(int w, int h, bool vMirror)
        {
            _busy = true;
            long t0 = _clock.ElapsedMilliseconds;
            try
            {
                _tracker.MaxHands = RequestedHands;
                int count = await _tracker.ProcessAsync(_pixels, w, h, _texLandmarks, _ids);
                if (!_running) return;
                _handCount = count;
                for (int k = 0; k < count; k++)
                {
                    _resultIds[k] = _ids[k];
                    var list = _normalized[k];
                    list.Clear();
                    foreach (var p in _texLandmarks[k]) list.Add(BlazeHandMath.ToNormalizedTopLeft(p, w, h, vMirror));
                }
                float ms = _clock.ElapsedMilliseconds - t0;
                InferenceMs = InferenceMs <= 0f ? ms : Mathf.Lerp(InferenceMs, ms, 0.1f);
                LatencyMs = ms;
                _fresh = true;
                _resultCount++;
            }
            catch (Exception e)
            {
                if (_running) Debug.LogWarning("[Hand] Lỗi suy luận: " + e.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        public void Tick(Camera cam)
        {
            if (!_running) return;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 1f)
            {
                Fps = _resultCount / _fpsTimer;
                _resultCount = 0;
                _fpsTimer = 0f;
            }
            if (!_fresh) return;
            _fresh = false;
            _lastResultTime = Time.unscaledTime;
            _hands.Clear();
            for (int k = 0; k < _handCount; k++)
            {
                int id = _resultIds[k];
                if (!_stabilizers.TryGetValue(id, out var stab)) _stabilizers[id] = stab = new GestureStabilizer(4);
                var g = stab.Update(GestureClassifier.Classify(_normalized[k]));
                var vp = CameraCoords.ToViewport(_normalized[k][8], _webcam.videoRotationAngle, true, GameConfig.MobileCameraMargin);
                _hands.Add(new HandSample(id, vp, g));
            }
            // Quên bộ chống nhấp nháy của tay đã mất (tay xuất hiện lại sẽ có mã mới)
            _staleIds.Clear();
            foreach (var id in _stabilizers.Keys) if (!ContainsId(id)) _staleIds.Add(id);
            foreach (var id in _staleIds) _stabilizers.Remove(id);

            Detected = _hands.Count > 0;
            Gesture = Detected ? _hands[0].Gesture : GestureType.None;
            if (Detected) ViewportPos = _hands[0].ViewportPos;
        }

        bool ContainsId(int id)
        {
            for (int k = 0; k < _hands.Count; k++) if (_hands[k].Id == id) return true;
            return false;
        }

        /// <summary>Tạm dừng camera trước (khi vào AR dùng camera sau) / chạy lại.</summary>
        public void SetPaused(bool paused)
        {
            _userPaused = paused;
            _tracker?.ResetTracking();
            if (_webcam == null) return;
            if (paused) _webcam.Stop(); else _webcam.Play();
        }

        void OnApplicationPause(bool paused)
        {
            if (_webcam == null) return;
            if (paused) _webcam.Pause(); else if (!_userPaused) _webcam.Play();
        }

        public void Shutdown()
        {
            _running = false;
            if (_webcam != null) { _webcam.Stop(); _webcam = null; }
            _tracker?.Dispose();
            _tracker = null;
        }

        void OnDestroy() => Shutdown();
    }
}
