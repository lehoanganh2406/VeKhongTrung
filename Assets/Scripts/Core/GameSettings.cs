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
        public bool autoRecognize = true;
        public RecognizeKind recognizeKind = RecognizeKind.Both;
        public float holdDuration = 2f;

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
