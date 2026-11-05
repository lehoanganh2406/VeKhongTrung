using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using VeCuChiTay.Levels;
using VeCuChiTay.Core;
using VeCuChiTay.Inputs;
using VeCuChiTay.Recognition;

namespace VeCuChiTay.Evaluation
{
    /// <summary>
    /// Ghi dữ liệu đánh giá ra CSV (để làm báo cáo), mỗi lần chạy một thư mục:
    ///   persistentDataPath/Evaluation/session_yyyyMMdd_HHmmss/
    ///     perf.csv        – mỗi giây: FPS game, FPS tracker, độ trễ (trung bình/lớn nhất theo "ts"), gói/giây
    ///     recognition.csv – mỗi lần nhận dạng hình: chế độ, hình mong đợi, kết quả, độ tin cậy, đúng/sai
    ///     challenge.csv   – mỗi màn vẽ theo mẫu: accuracy, coverage, score, sao, thời gian
    /// Số được ghi theo InvariantCulture (dấu chấm thập phân) để Excel/Python đọc thống nhất.
    /// </summary>
    public class EvalLogger : MonoBehaviour
    {
        public static EvalLogger Instance { get; private set; }
        public string SessionDir { get; private set; }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        StreamWriter _perf, _recog, _challenge, _ai;
        HandInput _input;

        float _windowTime;
        int _windowFrames;
        int _packets;
        float _latSum, _latMax;
        int _latCount;
        float _startTime;

        public void Init(HandInput input)
        {
            Instance = this;
            _input = input;
            _input.PacketProcessed += OnPacket;
            _startTime = Time.realtimeSinceStartup;
            try
            {
                SessionDir = Path.Combine(Application.persistentDataPath, "Evaluation",
                    "session_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv));
                Directory.CreateDirectory(SessionDir);
                _perf = Open("perf.csv",
                    "time,elapsed_s,source,game_fps,tracker_fps,latency_avg_ms,latency_max_ms,packets_per_s,gesture");
                _recog = Open("recognition.csv",
                    "time,context,via_hold,expected,recognized,confidence,correct,details");
                _challenge = Open("challenge.csv",
                    "time,theme,level_id,level_name,type,difficulty,score,stars,retries,time_used_s");
                _ai = Open("ai_rounds.csv", "time,mode,category,won,time_ms,avg_inference_ms");
                Debug.Log("[EvalLogger] Ghi CSV đánh giá tại: " + SessionDir);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[EvalLogger] Không tạo được file CSV: " + e.Message);
            }
        }

        StreamWriter Open(string file, string header)
        {
            var w = new StreamWriter(Path.Combine(SessionDir, file), false, new System.Text.UTF8Encoding(true)) { AutoFlush = true };
            w.WriteLine(header);
            return w;
        }

        void OnPacket(HandPacket p, float latencyMs)
        {
            _packets++;
            if (p.ts <= 0) return;
            _latSum += latencyMs;
            _latMax = Mathf.Max(_latMax, latencyMs);
            _latCount++;
        }

        void Update()
        {
            if (_perf == null || _input == null) return;
            _windowTime += Time.unscaledDeltaTime;
            _windowFrames++;
            if (_windowTime < GameConfig.PerfLogInterval) return;

            float fps = _windowFrames / _windowTime;
            bool hand = _input.Source == InputSource.Hand;
            string lat = _latCount > 0 ? F(_latSum / _latCount) : "";
            string latMax = _latCount > 0 ? F(_latMax) : "";
            _perf.WriteLine(string.Join(",",
                Now(), F(Time.realtimeSinceStartup - _startTime), hand ? "hand" : "mouse", F(fps),
                hand ? F(_input.TrackerFps) : "", lat, latMax, F(_packets / _windowTime), _input.Gesture.ToString()));

            _windowTime = 0f;
            _windowFrames = 0;
            _packets = 0;
            _latSum = 0f;
            _latMax = 0f;
            _latCount = 0;
        }

        /// <summary>expectedId = null nếu không biết hình mong đợi (vẽ tự do).</summary>
        public void LogRecognition(string context, bool viaHold, string expectedId, RecognitionResult r)
        {
            if (_recog == null || r == null) return;
            string correct = expectedId != null ? (r.Id != null && StrokeFont.AreConfusable(expectedId, r.Id) ? "1" : "0") : "";
            _recog.WriteLine(string.Join(",",
                Now(), context, viaHold ? "1" : "0", expectedId ?? "", r.Id ?? "", F(r.Score), correct,
                Quote(r.Method + " | " + r.TopText())));
        }

        /// <summary>Dòng tổng kết một đợt kiểm thử (ví dụ 20 lần vẽ một ký tự).</summary>
        public void LogRecognitionSummary(string expectedId, int correct, int total)
        {
            if (_recog == null) return;
            _recog.WriteLine(string.Join(",",
                Now(), "test_summary", "", expectedId, "", "",
                F(total > 0 ? correct / (float)total : 0f), Quote($"{correct}/{total}")));
        }

        public void LogChallenge(LevelDefinition l, int stars, float score, int retries, float timeUsed)
        {
            if (_challenge == null) return;
            _challenge.WriteLine(string.Join(",",
                Now(), Quote(l.Theme != null ? l.Theme.Id : ""), Quote(l.Id), Quote(l.Name), l.Type.ToString(),
                GameSettings.Current.difficulty.ToString(), F(score), stars.ToString(Inv), retries.ToString(Inv), F(timeUsed)));
        }

        /// <summary>Một lượt "AI đoán hình".</summary>
        public void LogAiGuess(string category, bool won, float timeMs, float avgInferenceMs)
        {
            if (_ai == null) return;
            _ai.WriteLine(string.Join(",", Now(), "ai_guess", category, won ? "1" : "0", F(timeMs), F(avgInferenceMs)));
        }

        static string F(float v) => v.ToString("0.###", Inv);
        static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", Inv);
        static string Quote(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";

        void OnDestroy()
        {
            if (_input != null) _input.PacketProcessed -= OnPacket;
            _perf?.Dispose();
            _recog?.Dispose();
            _challenge?.Dispose();
            _ai?.Dispose();
            _perf = _recog = _challenge = _ai = null;
            if (Instance == this) Instance = null;
        }
    }
}
