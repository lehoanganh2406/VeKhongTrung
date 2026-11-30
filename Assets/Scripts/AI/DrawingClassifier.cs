using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.InferenceEngine;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace VeCuChiTay.AI
{
    /// <summary>Một dự đoán: đề + xác suất.</summary>
    public struct AiPrediction
    {
        public int Index;
        public string Id;
        public float Prob;
        public string Vi => AiCategories.All.Count > Index && Index >= 0 ? AiCategories.All[Index].vi : Id;
    }

    /// <summary>
    /// Nhận dạng bức vẽ bằng CNN tự train (Unity Inference Engine) — chạy TRÊN THIẾT BỊ.
    ///
    /// Nạp model:
    ///  1) StreamingAssets/AI/model.sentis — định dạng runtime của Inference Engine, do menu
    ///     "AirDraw/AI/Convert Model" (hoặc tự động khi import Assets/AI/model.onnx) sinh ra từ model.onnx.
    ///     Android: file nằm trong APK nên đọc qua UnityWebRequest (StreamingAssetsReader).
    ///  2) Dự phòng: Resources/AI/model (ModelAsset do Unity import trực tiếp từ .onnx).
    /// Suy luận: rasterize nét (DrawingRasterizer, giống hệt lúc train) → tensor [1,1,28,28] → Worker (CPU, Burst)
    /// → ReadbackAndCloneAsync (không chặn khung hình) → top-3. Khi đang vẽ gọi tối đa MaxRatePerSecond lần/giây.
    /// </summary>
    public class DrawingClassifier : MonoBehaviour
    {
        public static DrawingClassifier Instance { get; private set; }

        public float MaxRatePerSecond = 5f;
        public bool IsReady { get; private set; }
        public bool IsLoading { get; private set; }
        public string Status { get; private set; } = "Chưa nạp";
        public float AverageMs => _count > 0 ? (float)(_totalMs / _count) : 0f;
        public float LastMs { get; private set; }
        public int InferenceCount => _count;
        /// <summary>(thời gian suy luận ms) — dùng cho log đánh giá.</summary>
        public event Action<float> Inferred;

        Model _model;
        Worker _worker;
        readonly float[] _pixels = new float[DrawingRasterizer.Size * DrawingRasterizer.Size];
        bool _busy;
        float _lastRun = -999f;
        double _totalMs;
        int _count;

        // Yêu cầu đang chờ (chỉ giữ yêu cầu MỚI NHẤT)
        List<DrawingRasterizer.ImageStroke> _pending;
        Action<AiPrediction[]> _pendingCallback;

        void Awake()
        {
            Instance = this;
        }

        async void Start()
        {
            await LoadAsync();
        }

        public async Awaitable LoadAsync()
        {
            if (IsReady || IsLoading) return;
            IsLoading = true;
            try
            {
                await AiCategories.LoadAsync();
                var bytes = await StreamingAssetsReader.ReadBytesAsync("AI/model.sentis");
                if (bytes != null)
                {
                    using (var ms = new MemoryStream(bytes)) _model = ModelLoader.Load(ms);
                }
                else
                {
                    var asset = Resources.Load<ModelAsset>("AI/model");
                    if (asset != null) _model = ModelLoader.Load(asset);
                }
                if (_model == null || !AiCategories.Loaded)
                {
                    Status = "Chưa có model AI (chạy ml/scripts/copy_to_targets.sh rồi AirDraw/AI/Convert Model)";
                    Debug.LogWarning("[AI] " + Status);
                    return;
                }
                _worker = new Worker(_model, BackendType.CPU);
                IsReady = true;
                Status = $"Sẵn sàng ({AiCategories.All.Count} đề)";
                Debug.Log("[AI] " + Status);
            }
            catch (Exception e)
            {
                Status = "Lỗi nạp model: " + e.Message;
                Debug.LogError("[AI] " + e);
            }
            finally
            {
                IsLoading = false;
            }
        }

        void OnDestroy()
        {
            _worker?.Dispose();
            _worker = null;
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Yêu cầu nhận dạng (không chặn). Nếu đang bận hoặc chưa đủ khoảng cách 1/MaxRate giây,
        /// yêu cầu được giữ lại (chỉ cái mới nhất) và chạy ngay khi có thể.
        /// </summary>
        public void Request(List<DrawingRasterizer.ImageStroke> strokes, Action<AiPrediction[]> callback)
        {
            if (!IsReady || strokes == null || strokes.Count == 0) return;
            _pending = strokes;
            _pendingCallback = callback;
        }

        void Update()
        {
            if (_pending == null || _busy || Time.unscaledTime - _lastRun < 1f / Mathf.Max(0.1f, MaxRatePerSecond)) return;
            var s = _pending;
            var cb = _pendingCallback;
            _pending = null;
            _pendingCallback = null;
            RunAsync(s, cb);
        }

        async void RunAsync(List<DrawingRasterizer.ImageStroke> strokes, Action<AiPrediction[]> callback)
        {
            _busy = true;
            _lastRun = Time.unscaledTime;
            try
            {
                var preds = await ClassifyAsync(strokes);
                callback?.Invoke(preds);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI] Lỗi suy luận: " + e.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>Nhận dạng bất đồng bộ, trả về top-3.</summary>
        public async Awaitable<AiPrediction[]> ClassifyAsync(IList<DrawingRasterizer.ImageStroke> strokes)
        {
            if (!IsReady) return Array.Empty<AiPrediction>();
            var sw = Stopwatch.StartNew();
            DrawingRasterizer.Rasterize(DrawingRasterizer.Clean(strokes), _pixels);   // làm sạch nét như lúc train
            float[] probs;
            using (var input = new Tensor<float>(new TensorShape(1, 1, DrawingRasterizer.Size, DrawingRasterizer.Size), _pixels))
            {
                _worker.Schedule(input);
                var output = _worker.PeekOutput() as Tensor<float>;
                using (var cpu = await output.ReadbackAndCloneAsync()) probs = cpu.DownloadToArray();
            }
            Record(sw.Elapsed.TotalMilliseconds);
            return TopK(probs, 3);
        }

        /// <summary>Nhận dạng đồng bộ (chặn) — dùng khi chấm điểm cuối trận offline.</summary>
        public float[] ClassifyBlocking(IList<DrawingRasterizer.ImageStroke> strokes)
        {
            if (!IsReady) return null;
            var sw = Stopwatch.StartNew();
            DrawingRasterizer.Rasterize(DrawingRasterizer.Clean(strokes), _pixels);   // làm sạch nét như lúc train
            float[] probs;
            using (var input = new Tensor<float>(new TensorShape(1, 1, DrawingRasterizer.Size, DrawingRasterizer.Size), _pixels))
            {
                _worker.Schedule(input);
                var output = _worker.PeekOutput() as Tensor<float>;
                using (var cpu = output.ReadbackAndClone()) probs = cpu.DownloadToArray();
            }
            Record(sw.Elapsed.TotalMilliseconds);
            return probs;
        }

        void Record(double ms)
        {
            LastMs = (float)ms;
            _totalMs += ms;
            _count++;
            Inferred?.Invoke(LastMs);
        }

        public static AiPrediction[] TopK(float[] probs, int k)
        {
            if (probs == null) return Array.Empty<AiPrediction>();
            k = Mathf.Min(k, probs.Length);
            var res = new AiPrediction[k];
            var used = new bool[probs.Length];
            for (int n = 0; n < k; n++)
            {
                int best = -1;
                for (int i = 0; i < probs.Length; i++)
                    if (!used[i] && (best < 0 || probs[i] > probs[best])) best = i;
                used[best] = true;
                var cats = AiCategories.All;
                res[n] = new AiPrediction { Index = best, Prob = probs[best], Id = best < cats.Count ? cats[best].id : best.ToString() };
            }
            return res;
        }
    }
}
