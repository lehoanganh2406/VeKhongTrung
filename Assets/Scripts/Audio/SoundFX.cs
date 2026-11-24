using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Audio
{
    /// <summary>
    /// Âm thanh sinh hoàn toàn bằng code (tổng hợp sóng), không cần file âm thanh.
    /// Mỗi nốt = sóng sin (+ một chút họa âm bậc 2) nhân đường bao: tăng nhanh 5 ms rồi tắt dần theo hàm mũ.
    /// Giao diện trẻ em: "pop" khi bấm (sin trượt tần số 760→320 Hz), "ting" khi đúng (chuông: họa âm không nguyên),
    /// mỗi ngôi sao một nốt cao dần (Đô–Mi–Son), nhạc nền vui nhẹ lặp lại (marimba + bass, 112 nhịp/phút, sinh bằng code)
    /// — tắt trong Cài đặt → "Nhạc nền".
    /// </summary>
    public class SoundFX : MonoBehaviour
    {
        public static SoundFX Instance { get; private set; }

        const int SampleRate = 44100;
        AudioSource _source, _music;
        AudioClip _click, _ding, _beep, _go, _clear, _save, _fail, _pop, _ting;
        AudioClip[] _stars, _starNotes;
        public float MusicVolume = 0.16f;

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
            _pop = Pop();
            _ting = Bell("Ting", 1568f, 0.5f);
            _starNotes = new[] { Bell("StarNote0", 1047f, 0.6f), Bell("StarNote1", 1319f, 0.6f), Bell("StarNote2", 1568f, 0.65f) };
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.clip = Music();
            GameSettings.Changed += RefreshMusic;
            RefreshMusic();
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
            GameSettings.Changed -= RefreshMusic;
            if (Instance == this) Instance = null;
        }

        /// <summary>Bật/tắt nhạc nền theo Cài đặt (GameSettings.musicOn).</summary>
        void RefreshMusic()
        {
            if (_music == null) return;
            bool on = GameSettings.Current != null && GameSettings.Current.musicOn;
            _music.volume = MusicVolume;
            if (on && !_music.isPlaying) _music.Play();
            else if (!on && _music.isPlaying) _music.Stop();
        }

        /// <summary>Tạm dừng nhạc (AR, quay phim...) và bật lại.</summary>
        public void PauseMusic(bool pause)
        {
            if (_music == null) return;
            if (pause) _music.Pause();
            else RefreshMusic();
            if (!pause && _music.clip != null && GameSettings.Current.musicOn) _music.UnPause();
        }

        void Play(AudioClip c, float vol = 1f)
        {
            if (c != null && _source != null && GameSettings.Current.soundOn) _source.PlayOneShot(c, Volume * vol);
        }

        /// <summary>Tiếng "pop" khi chạm nút.</summary>
        public void Click() => Play(_pop, 0.8f);
        /// <summary>"Ting" khi làm đúng.</summary>
        public void Ting() => Play(_ting, 0.8f);
        /// <summary>Nốt của ngôi sao thứ i (0, 1, 2) — cao dần khi sao bay vào.</summary>
        public void StarNote(int i) => Play(_starNotes[Mathf.Clamp(i, 0, 2)], 0.8f);
        /// <summary>Đúng / nhận ra hình → tiếng "ting" chuông.</summary>
        public void Ding() => Play(_ting != null ? _ting : _ding, 0.85f);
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

        /// <summary>Pop: sin trượt tần số 760 → 320 Hz trong 70 ms, tắt nhanh (như bong bóng vỡ).</summary>
        static AudioClip Pop()
        {
            int len = Mathf.CeilToInt(0.09f * SampleRate);
            var data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(760f, 320f, Mathf.Clamp01(t / 0.07f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 45f);
                data[i] = Mathf.Sin(phase) * env * 0.8f;
            }
            var clip = AudioClip.Create("Pop", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Chuông: tần số gốc + họa âm 2.76× và 5.4× (âm sắc chuông), ngân 0.6 s.</summary>
        static AudioClip Bell(string name, float f, float volume)
        {
            int len = Mathf.CeilToInt(0.6f * SampleRate);
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, t / 0.002f);
                float w = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 6f)
                          + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 11f)
                          + 0.15f * Mathf.Sin(2f * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 18f);
                data[i] = w * env * volume * 0.55f;
            }
            var clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Nhạc nền vui nhẹ (≈ 17 s, lặp liền mạch): 8 ô nhịp, hòa âm I–V–vi–IV giọng Đô trưởng, giai điệu ngũ cung
        /// (móc đơn) tiếng marimba (sin tắt nhanh + họa âm 4×), bass nốt gốc mỗi phách. Biên độ thấp để không át hiệu ứng.
        /// </summary>
        static AudioClip Music()
        {
            const float bpm = 112f;
            float beat = 60f / bpm, eighth = beat * 0.5f;
            int bars = 8;
            int len = Mathf.CeilToInt(bars * 4 * beat * SampleRate);
            var data = new float[len];
            float N(int semi) => 261.63f * Mathf.Pow(2f, semi / 12f);   // so với Đô 4
            int[] roots = { 0, 7, 9, 5, 0, 7, 5, 7 };                   // I V vi IV I V IV V
            // Giai điệu: 8 móc đơn mỗi ô (−1 = nghỉ), nốt ngũ cung Đô (C D E G A)
            int[][] melody =
            {
                new[] { 12, 16, 19, 16, 21, 19, 16, -1 }, new[] { 14, 19, 23, 19, 21, 19, 14, -1 },
                new[] { 16, 21, 24, 21, 19, 16, 14, -1 }, new[] { 12, 17, 21, 17, 19, 16, 14, 12 },
                new[] { 16, 19, 24, 19, 21, 24, 19, -1 }, new[] { 19, 23, 26, 23, 21, 19, 14, -1 },
                new[] { 17, 21, 24, 21, 19, 17, 16, 14 }, new[] { 14, 19, 23, 21, 19, 16, 12, -1 },
            };
            void Add(float freq, float start, float dur, float vol, float decay, float harm)
            {
                int s0 = Mathf.FloorToInt(start * SampleRate), n = Mathf.CeilToInt(dur * SampleRate);
                for (int i = 0; i < n; i++)
                {
                    int k = (s0 + i) % len;   // phần ngân tràn → vòng về đầu (lặp liền mạch)
                    float t = i / (float)SampleRate;
                    float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * decay);
                    data[k] += (Mathf.Sin(2f * Mathf.PI * freq * t) + harm * Mathf.Sin(2f * Mathf.PI * freq * 4f * t)) * env * vol;
                }
            }
            for (int b = 0; b < bars; b++)
            {
                float t0 = b * 4 * beat;
                for (int q = 0; q < 4; q++) Add(N(roots[b] - 24), t0 + q * beat, beat * 0.95f, 0.22f, 5f, 0f);
                for (int e = 0; e < 8; e++)
                    if (melody[b][e] >= 0) Add(N(melody[b][e]), t0 + e * eighth, eighth * 2.2f, 0.16f, 9f, 0.12f);
            }
            float peak = 0f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0.9f) for (int i = 0; i < len; i++) data[i] *= 0.9f / peak;
            var clip = AudioClip.Create("Music", len, 1, SampleRate, false);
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
