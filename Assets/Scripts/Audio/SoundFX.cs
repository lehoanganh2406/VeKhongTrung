using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Audio
{
    /// <summary>
    /// Âm thanh sinh hoàn toàn bằng code (tổng hợp sóng), không cần file âm thanh.
    /// Mỗi nốt = sóng sin (+ một chút họa âm bậc 2) nhân đường bao: tăng nhanh 5 ms rồi tắt dần theo hàm mũ.
    /// </summary>
    public class SoundFX : MonoBehaviour
    {
        public static SoundFX Instance { get; private set; }

        const int SampleRate = 44100;
        AudioSource _source;
        AudioClip _click, _ding, _beep, _go, _clear, _save, _fail;
        AudioClip[] _stars;

        public float Volume = 0.6f;

        void Awake()
        {
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _click = Notes("Click", new[] { 1250f }, 0.05f, 0.5f);
            _ding = Notes("Ding", new[] { 880f, 1320f }, 0.11f, 0.6f);
            _beep = Notes("Beep", new[] { 660f }, 0.15f, 0.6f);
            _go = Notes("Go", new[] { 990f }, 0.35f, 0.7f);
            _save = Notes("Save", new[] { 660f, 990f }, 0.09f, 0.5f);
            _fail = Notes("Fail", new[] { 392f, 330f }, 0.18f, 0.5f);
            _clear = Noise("Clear", 0.3f, 0.35f);
            _stars = new[]
            {
                _fail,
                Notes("Star1", new[] { 523f, 659f }, 0.14f, 0.6f),
                Notes("Star2", new[] { 523f, 659f, 784f }, 0.13f, 0.6f),
                Notes("Star3", new[] { 523f, 659f, 784f, 1047f, 1319f }, 0.12f, 0.65f),
            };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Play(AudioClip c, float vol = 1f)
        {
            if (c != null && _source != null && GameSettings.Current.soundOn) _source.PlayOneShot(c, Volume * vol);
        }

        public void Click() => Play(_click, 0.6f);
        public void Ding() => Play(_ding);
        public void Beep() => Play(_beep);
        public void Go() => Play(_go);
        public void Clear() => Play(_clear);
        public void Save() => Play(_save);
        public void Fail() => Play(_fail, 0.7f);
        public void Stars(int n) => Play(_stars[Mathf.Clamp(n, 0, 3)]);

        /// <summary>Chuỗi nốt nối tiếp nhau, mỗi nốt dài noteDuration giây.</summary>
        static AudioClip Notes(string name, float[] freqs, float noteDuration, float volume)
        {
            int perNote = Mathf.CeilToInt(noteDuration * SampleRate);
            int tail = Mathf.CeilToInt(0.08f * SampleRate);   // để nốt cuối ngân thêm
            var data = new float[perNote * freqs.Length + tail];
            for (int n = 0; n < freqs.Length; n++)
            {
                int len = n == freqs.Length - 1 ? perNote + tail : perNote;
                float f = freqs[n];
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 4.5f / noteDuration);
                    float w = Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t);
                    data[n * perNote + i] += w * env * volume * 0.7f;
                }
            }
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Tiếng "xoẹt": nhiễu trắng qua bộ lọc thông thấp một cực, biên độ tắt dần.</summary>
        static AudioClip Noise(string name, float duration, float volume)
        {
            int len = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[len];
            var rnd = new System.Random(7);
            float y = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float a = Mathf.Lerp(0.05f, 0.5f, t);        // bộ lọc mở dần → tiếng "vút"
                float x = (float)(rnd.NextDouble() * 2.0 - 1.0);
                y += a * (x - y);
                data[i] = y * volume * Mathf.Sin(Mathf.PI * t);
            }
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
