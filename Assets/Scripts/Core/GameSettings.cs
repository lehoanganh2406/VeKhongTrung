using System;
using System.IO;
using UnityEngine;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Core
{
    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>Loại hình được nhận dạng ở chế độ Tự do.</summary>
    public enum RecognizeKind { Shapes, Letters, Both }

    /// <summary>
    /// Cài đặt người dùng, lưu JSON tại persistentDataPath/settings.json.
    /// Truy cập qua GameSettings.Current; gọi Save() sau khi đổi.
    /// </summary>
    [Serializable]
    public class GameSettings
    {
        public InputMode inputMode = InputMode.Auto;
        public Difficulty difficulty = Difficulty.Easy;
        public bool soundOn = true;
        public bool vibrationOn = true;
        public bool autoRecognize = true;
        public RecognizeKind recognizeKind = RecognizeKind.Both;
        public float holdDuration = 2f;
        /// <summary>Hiện nhãn "AI đoán: ..." khi vẽ ở chế độ Tự do.</summary>
        public bool aiGuess = true;
        /// <summary>Tên hiển thị trong chế độ Thách đấu.</summary>
        public string playerName = "";
        /// <summary>Máy chủ Nakama (đổi trong Cài đặt).</summary>
        public string serverScheme = "http";
        public string serverHost = "127.0.0.1";
        public int serverPort = 7350;
        /// <summary>Độ khó BOT khi không tìm thấy người: easy | normal | hard.</summary>
        public string botDifficulty = "normal";

        public static event Action Changed;

        static GameSettings _current;
        public static GameSettings Current => _current ?? (_current = Load());

        static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

        static GameSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonUtility.FromJson<GameSettings>(File.ReadAllText(FilePath));
                    if (s != null) return s;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameSettings] Không đọc được settings.json: " + e.Message);
            }
            return new GameSettings();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Debug.LogWarning("[GameSettings] Không lưu được: " + e.Message); }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _current = null;
            Changed = null;
        }
    }
}
