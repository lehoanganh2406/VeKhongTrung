using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nhận diện bàn tay bằng DEEP LEARNING chạy ngay trên thiết bị (Unity Inference Engine — không cần plugin native,
    /// chạy được iOS / Android / máy tính): hai mạng nơ-ron BlazeHand của Google MediaPipe (bản ONNX do Unity phát hành,
    /// Apache-2.0) đặt trong Assets/Resources/AI/Hand:
    ///   • hand_detector.onnx (ảnh 192×192 → 2016 khung lòng bàn tay + điểm tin cậy),
    ///   • hand_landmarks_detector.onnx (ảnh 224×224 đã xoay theo bàn tay → 21 điểm khớp + xác suất có tay).
    /// Toán cắt ảnh / giải mã: BlazeHandMath. Backend: GPU (Metal / Vulkan / D3D) nếu thiết bị có compute shader, không thì CPU.
    /// Mỗi bước tách "chuẩn bị" (Sample + Schedule) và "kết quả" để có cả bản bất đồng bộ (game) lẫn bản chặn (unit test).
    /// Nhiều tay (MaxHands = 2): mỗi tay một "track" (vùng bám theo + mã định danh ổn định); landmarker chạy lần lượt cho từng
    /// track; thiếu tay thì detector chạy mỗi RedetectInterval khung để tìm thêm, bỏ qua vùng tay đang bám.
    /// </summary>
    public sealed class BlazeHandTracker : IDisposable
    {
        public const string DetectorPath = "AI/Hand/hand_detector";
        public const string LandmarkerPath = "AI/Hand/hand_landmarks_detector";
        public const string AnchorsPath = "AI/Hand/hand_anchors";

        public float DetectThreshold = 0.5f, PresenceThreshold = 0.5f;
        /// <summary>Số bàn tay tối đa (1 hoặc 2). Đổi lúc chạy được (Tự do bật 2 tay, chế độ khác 1 tay).</summary>
        public int MaxHands
        {
            get => _maxHands;
            set
            {
                _maxHands = Mathf.Clamp(value, 1, MaxSupportedHands);
                while (_tracks.Count > _maxHands) _tracks.RemoveAt(_tracks.Count - 1);
            }
        }
        /// <summary>Đang bám theo ít tay hơn MaxHands → cứ ngần này khung chạy detector một lần để tìm tay mới (tiết kiệm).</summary>
        public int RedetectInterval = 6;
        public BackendType Backend { get; }
        /// <summary>Lần xử lý gần nhất có chạy detector.</summary>
        public bool UsedDetector { get; private set; }
        /// <summary>Xác suất có tay của bàn tay đầu tiên ở lần xử lý gần nhất.</summary>
        public float LastPresence { get; private set; }
        /// <summary>Số tay đang bám theo.</summary>
        public int TrackedHands => _tracks.Count;

        public const int MaxSupportedHands = 2;

        struct Track
        {
            public HandRoi Roi;
            public int Id;
        }

        readonly Worker _detector, _landmarker;
        readonly float[,] _anchors;
        readonly float[] _detIn = new float[BlazeHandMath.DetectorSize * BlazeHandMath.DetectorSize * 3];
        readonly float[] _lmIn = new float[BlazeHandMath.LandmarkerSize * BlazeHandMath.LandmarkerSize * 3];
        readonly Vector2[] _lmTensor = new Vector2[BlazeHandMath.NumKeypoints];
        readonly List<Track> _tracks = new List<Track>(MaxSupportedHands);
        readonly List<HandRoi> _trackRois = new List<HandRoi>(MaxSupportedHands);
        readonly Vector2[][] _single = { new Vector2[BlazeHandMath.NumKeypoints] };
        readonly int[] _singleIds = new int[1];
        int _maxHands = 1, _sinceDetect, _nextId, _frame;
        // Tay vừa mất dấu (vùng + mã + khung): phát hiện lại gần chỗ cũ trong 15 khung → DÙNG LẠI mã cũ (nét vẽ nối tiếp)
        readonly List<(HandRoi roi, int id, int frame)> _lost = new List<(HandRoi, int, int)>();
        Affine2 _letterbox, _roiMatrix;

        static bool? s_available;

        /// <summary>Có đủ 2 mô hình + anchors trong Resources không (đã kiểm tra một lần).</summary>
        public static bool ModelsAvailable =>
            s_available ??= Resources.Load<ModelAsset>(DetectorPath) != null && Resources.Load<ModelAsset>(LandmarkerPath) != null &&
                            Resources.Load<TextAsset>(AnchorsPath) != null;

        public BlazeHandTracker(bool preferGpu = true)
        {
            _anchors = BlazeHandMath.LoadAnchors(Resources.Load<TextAsset>(AnchorsPath).text);
            var det = ModelLoader.Load(Resources.Load<ModelAsset>(DetectorPath));
            var lm = ModelLoader.Load(Resources.Load<ModelAsset>(LandmarkerPath));
            Backend = preferGpu && SystemInfo.supportsComputeShaders ? BackendType.GPUCompute : BackendType.CPU;
            try
            {
                _detector = new Worker(det, Backend);
                _landmarker = new Worker(lm, Backend);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Hand] Backend {Backend} lỗi ({e.Message}) → dùng CPU");
                _detector?.Dispose();
                Backend = BackendType.CPU;
                _detector = new Worker(det, Backend);
                _landmarker = new Worker(lm, Backend);
            }
        }

        public void ResetTracking()
        {
            _tracks.Clear();
            _sinceDetect = 0;
        }

        /// <summary>
        /// Xử lý một khung hình (bất đồng bộ — không chặn khung hình). `pixels` theo GetPixels32 (hàng 0 ở dưới).
        /// Ghi 21 điểm (pixel texture, gốc dưới-trái) của từng tay vào `landmarks[k]` (cần ≥ MaxHands mảng 21 phần tử)
        /// và mã định danh ỔN ĐỊNH của tay đó vào `ids[k]` (giữ nguyên chừng nào còn bám theo được). Trả về số tay.
        /// </summary>
        public async Awaitable<int> ProcessAsync(Color32[] pixels, int width, int height, Vector2[][] landmarks, int[] ids)
        {
            if (BeginFrame(width, height))
            {
                using (var input = ScheduleDetector(pixels, width, height))
                {
                    using var boxes = await (_detector.PeekOutput("Identity") as Tensor<float>).ReadbackAndCloneAsync();
                    using var scores = await (_detector.PeekOutput("Identity_1") as Tensor<float>).ReadbackAndCloneAsync();
                    AddDetections(boxes.DownloadToArray(), scores.DownloadToArray());
                }
            }
            int count = 0;
            for (int t = 0; t < _tracks.Count;)
            {
                using var input = ScheduleLandmarker(pixels, width, height, _tracks[t].Roi);
                using var lm = await (_landmarker.PeekOutput("Identity") as Tensor<float>).ReadbackAndCloneAsync();
                using var presence = await (_landmarker.PeekOutput("Identity_1") as Tensor<float>).ReadbackAndCloneAsync();
                if (UpdateTrack(t, lm.DownloadToArray(), presence.DownloadToArray()[0], landmarks[count], count == 0))
                {
                    ids[count++] = _tracks[t].Id;
                    t++;
                }
            }
            return EndFrame(count, landmarks, ids);
        }

        /// <summary>Bản chặn (đồng bộ) — dùng cho unit test / công cụ, không dùng trong vòng lặp game.</summary>
        public int ProcessBlocking(Color32[] pixels, int width, int height, Vector2[][] landmarks, int[] ids)
        {
            if (BeginFrame(width, height))
            {
                using (var input = ScheduleDetector(pixels, width, height))
                {
                    using var boxes = (_detector.PeekOutput("Identity") as Tensor<float>).ReadbackAndClone();
                    using var scores = (_detector.PeekOutput("Identity_1") as Tensor<float>).ReadbackAndClone();
                    AddDetections(boxes.DownloadToArray(), scores.DownloadToArray());
                }
            }
            int count = 0;
            for (int t = 0; t < _tracks.Count;)
            {
                using var input = ScheduleLandmarker(pixels, width, height, _tracks[t].Roi);
                using var lm = (_landmarker.PeekOutput("Identity") as Tensor<float>).ReadbackAndClone();
                using var presence = (_landmarker.PeekOutput("Identity_1") as Tensor<float>).ReadbackAndClone();
                if (UpdateTrack(t, lm.DownloadToArray(), presence.DownloadToArray()[0], landmarks[count], count == 0))
                {
                    ids[count++] = _tracks[t].Id;
                    t++;
                }
            }
            return EndFrame(count, landmarks, ids);
        }

        /// <summary>Một tay (bản cũ): true + 21 điểm của tay đầu tiên.</summary>
        public bool ProcessBlocking(Color32[] pixels, int width, int height, Vector2[] landmarks)
        {
            int n = ProcessBlocking(pixels, width, height, _single, _singleIds);
            if (n > 0) Array.Copy(_single[0], landmarks, BlazeHandMath.NumKeypoints);
            return n > 0;
        }

        /// <summary>Có cần chạy detector khung này không: chưa bám tay nào, hoặc còn thiếu tay và đã tới lượt tìm lại.</summary>
        bool BeginFrame(int width, int height)
        {
            _letterbox = BlazeHandMath.LetterboxMatrix(width, height);
            LastPresence = 0f;
            _frame++;
            _lost.RemoveAll(l => _frame - l.frame > 15);
            bool run = _tracks.Count == 0 || (_tracks.Count < _maxHands && ++_sinceDetect >= RedetectInterval);
            if (run) _sinceDetect = 0;
            UsedDetector = run;
            return run;
        }

        Tensor<float> ScheduleDetector(Color32[] pixels, int width, int height)
        {
            int n = BlazeHandMath.DetectorSize;
            BlazeHandMath.Sample(pixels, width, height, _letterbox, n, _detIn);
            var input = new Tensor<float>(new TensorShape(1, n, n, 3), _detIn);
            _detector.Schedule(input);
            return input;
        }

        /// <summary>Thêm tay mới tìm được (không trùng tay đang bám theo) cho đủ MaxHands.</summary>
        void AddDetections(float[] boxes, float[] scores)
        {
            _trackRois.Clear();
            foreach (var t in _tracks) _trackRois.Add(t.Roi);
            var found = BlazeHandMath.SelectPalms(_anchors, boxes, scores, DetectThreshold, _maxHands - _tracks.Count, _trackRois);
            foreach (var roi in found)
            {
                int id = -1;
                for (int i = 0; i < _lost.Count; i++)
                {
                    var l = _lost[i];
                    if ((l.roi.Center - roi.Center).magnitude < Mathf.Max(l.roi.Size, roi.Size) * 0.6f) { id = l.id; _lost.RemoveAt(i); break; }
                }
                _tracks.Add(new Track { Roi = roi, Id = id >= 0 ? id : _nextId++ });
            }
        }

        Tensor<float> ScheduleLandmarker(Color32[] pixels, int width, int height, HandRoi roi)
        {
            int n = BlazeHandMath.LandmarkerSize;
            _roiMatrix = BlazeHandMath.RoiMatrix(_letterbox, roi);
            BlazeHandMath.Sample(pixels, width, height, _roiMatrix, n, _lmIn);
            var input = new Tensor<float>(new TensorShape(1, n, n, 3), _lmIn);
            _landmarker.Schedule(input);
            return input;
        }

        /// <summary>Giải mã 21 điểm của tay `t`; mất tay → bỏ track (khung sau detector tìm lại). Cập nhật vùng bám theo.</summary>
        bool UpdateTrack(int t, float[] raw, float presence, Vector2[] landmarks, bool first)
        {
            if (first) LastPresence = presence;
            if (presence < PresenceThreshold)
            {
                _lost.Add((_tracks[t].Roi, _tracks[t].Id, _frame));
                _tracks.RemoveAt(t);
                return false;
            }
            var toTensor = _letterbox.Inverse();
            for (int i = 0; i < BlazeHandMath.NumKeypoints; i++)
            {
                landmarks[i] = _roiMatrix.Apply(new Vector2(raw[3 * i], raw[3 * i + 1]));
                _lmTensor[i] = toTensor.Apply(landmarks[i]);
            }
            var tr = _tracks[t];
            tr.Roi = BlazeHandMath.RoiFromLandmarks(_lmTensor);
            _tracks[t] = tr;
            return true;
        }

        /// <summary>Hai track trôi về cùng một bàn tay (ví dụ hai tay chồng lên nhau) → giữ track cũ hơn, bỏ track sau.</summary>
        int EndFrame(int count, Vector2[][] landmarks, int[] ids)
        {
            for (int a = 0; a < _tracks.Count; a++)
            {
                for (int b = _tracks.Count - 1; b > a; b--)
                {
                    if (!BlazeHandMath.SameHand(_tracks[a].Roi, _tracks[b].Roi)) continue;
                    int dropId = _tracks[b].Id;
                    _tracks.RemoveAt(b);
                    // Bỏ cả kết quả của track đó khỏi output (giữ thứ tự)
                    for (int k = 0; k < count; k++)
                    {
                        if (ids[k] != dropId) continue;
                        for (int m = k; m < count - 1; m++)
                        {
                            ids[m] = ids[m + 1];
                            Array.Copy(landmarks[m + 1], landmarks[m], BlazeHandMath.NumKeypoints);
                        }
                        count--;
                        break;
                    }
                }
            }
            return count;
        }

        public void Dispose()
        {
            _detector?.Dispose();
            _landmarker?.Dispose();
        }
    }
}
