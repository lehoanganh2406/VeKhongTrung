using System;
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
        /// <summary>Nhạc nền vui nhẹ (sinh bằng code).</summary>
        public bool musicOn = true;
        /// <summary>Giảm chuyển động: tắt mây trôi, nhún nhảy, chuyển cảnh trượt (UITween.ReduceMotion).</summary>
        public bool reduceMotion;
        /// <summary>Đã xem hướng dẫn lần đầu (OnboardingUI).</summary>
        public bool onboardingDone;
        public bool autoRecognize = true;
        public RecognizeKind recognizeKind = RecognizeKind.Both;
        public float holdDuration = 2f;
        /// <summary>Hiện nhãn "AI đoán: ..." khi vẽ ở chế độ Tự do.</summary>
        public bool aiGuess = true;
        /// <summary>Tự do: vẽ bằng HAI TAY cùng lúc khi dùng camera (mỗi tay một nét).</summary>
        public bool twoHands = true;
        /// <summary>Ảnh nền Tự do: id mẫu (DrawingBackground.Presets) hoặc "photo" (ảnh tải từ máy). Rỗng = giấy trắng.</summary>
        public string freeBackground = "";
        /// <summary>Cỡ cục tẩy (chỉ số GameConfig.EraserRadii).</summary>
        public int eraserSize = GameConfig.DefaultEraserSize;
        /// <summary>Tên hiển thị trong chế độ Thách đấu.</summary>
        public string playerName = "";
        /// <summary>Máy chủ Nakama (đổi trong Cài đặt).</summary>
        public string serverScheme = "";
        public string serverHost = "";
        public int serverPort = 0;
        /// <summary>Độ khó BOT khi không tìm thấy người: easy | normal | hard.</summary>
        public string botDifficulty = "normal";

        public static event Action Changed;

        static GameSettings _current;
        public static GameSettings Current => _current ?? (_current = Load());

        const string FileName = "settings.json";

        static GameSettings Load() => LocalStore.Load(FileName, () => new GameSettings());

        public void Save()
        {
            LocalStore.Save(FileName, this, true);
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
