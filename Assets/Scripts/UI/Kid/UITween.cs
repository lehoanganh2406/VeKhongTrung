using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Hàm làm mượt (easing): t 0..1 → 0..1.</summary>
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) / 2f;

        /// <summary>Vượt quá đích một chút rồi về (xuất hiện "bật" ra): c1 = 1.70158.</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        /// <summary>Nảy khi chạm đất (sao rơi vào chỗ).</summary>
        public static float OutBounce(float t)
        {
            const float n1 = 7.5625f, d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) return n1 * (t -= 1.5f / d1) * t + 0.75f;
            if (t < 2.5f / d1) return n1 * (t -= 2.25f / d1) * t + 0.9375f;
            return n1 * (t -= 2.625f / d1) * t + 0.984375f;
        }
    }

    /// <summary>
    /// Hệ tween nhỏ tự viết (không cần plugin): một MonoBehaviour ẩn chạy mọi tween theo thời gian thực (unscaled).
    /// Mỗi tween = (đích, thời lượng, độ trễ, easing, hàm áp giá trị). Tween mới cùng đích + cùng "kênh" thay tween cũ
    /// (không giật khi bấm liên tục). Đích bị hủy → tween tự bỏ.
    /// Giảm chuyển động (Cài đặt): thời lượng = 0 (nhảy thẳng tới giá trị cuối), Loop (mây trôi, thở) không chạy.
    /// Thời lượng chuẩn: xuất hiện 0.3s easeOutBack, trôi nổi easeInOutSine, xuất hiện lần lượt cách nhau 0.05s.
    /// </summary>
    public class UITween : MonoBehaviour
    {
        public const float Appear = 0.3f, Stagger = 0.05f, Fast = 0.2f;

        /// <summary>Giảm chuyển động (GameSettings.reduceMotion).</summary>
        public static bool ReduceMotion => GameSettings.Current != null && GameSettings.Current.reduceMotion;

        class Item
        {
            public UnityEngine.Object Target;
            public string Channel;
            public float Delay, Duration, Time;
            public Func<float, float> Ease;
            public Action<float> Apply;
            public Action Done;
            public bool Loop;
        }

        static UITween _runner;
        float _lastTime = -1f;
        readonly List<Item> _items = new List<Item>();
        readonly List<Item> _adding = new List<Item>();

        // Vị trí "nhà" của phần tử trượt vào (lấy lần đầu) → gọi lại giữa chừng không bị lệch dần
        static readonly Dictionary<RectTransform, Vector2> Homes = new Dictionary<RectTransform, Vector2>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _runner = null;
            Homes.Clear();
        }

        static UITween Runner
        {
            get
            {
                if (_runner != null) return _runner;
                var go = new GameObject("UITween") { hideFlags = HideFlags.HideInHierarchy };
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _runner = go.AddComponent<UITween>();
                return _runner;
            }
        }

        /// <summary>Tween tổng quát: apply(easing(t)) với t chạy 0 → 1.</summary>
        public static void Run(UnityEngine.Object target, string channel, float duration, Func<float, float> ease, Action<float> apply,
            float delay = 0f, Action done = null)
        {
            if (!Application.isPlaying || ReduceMotion || duration <= 0f)
            {
                apply(1f);
                done?.Invoke();
                return;
            }
            var r = Runner;
            r.Cancel(target, channel);
            var it = new Item { Target = target, Channel = channel, Duration = duration, Delay = delay, Ease = ease ?? global::VeCuChiTay.UI.Ease.OutQuad, Apply = apply, Done = done };
            apply(0f);
            r._adding.Add(it);
        }

        /// <summary>Lặp mãi (mây trôi, linh vật thở): apply(t tuần hoàn 0..1 theo chu kỳ). Không chạy khi giảm chuyển động.</summary>
        public static void Loop(UnityEngine.Object target, string channel, float period, Action<float> apply, float phase = 0f)
        {
            if (!Application.isPlaying) return;
            var r = Runner;
            r.Cancel(target, channel);
            r._adding.Add(new Item { Target = target, Channel = channel, Duration = period, Time = phase * period, Apply = apply, Loop = true });
        }

        public static void Stop(UnityEngine.Object target, string channel = null)
        {
            if (_runner != null) _runner.Cancel(target, channel);
        }

        void Cancel(UnityEngine.Object target, string channel)
        {
            _items.RemoveAll(i => i.Target == target && (channel == null || i.Channel == channel));
            _adding.RemoveAll(i => i.Target == target && (channel == null || i.Channel == channel));
        }

        void Update()
        {
            if (_adding.Count > 0) { _items.AddRange(_adding); _adding.Clear(); }
            // dt theo đồng hồ thực (không phụ thuộc timeScale / giới hạn deltaTime)
            float now = Time.realtimeSinceStartup;
            float dt = _lastTime < 0f ? Time.unscaledDeltaTime : Mathf.Clamp(now - _lastTime, 0f, 0.5f);
            _lastTime = now;
            bool reduce = ReduceMotion;
            for (int k = _items.Count - 1; k >= 0; k--)
            {
                var it = _items[k];
                if (it.Target == null) { _items.RemoveAt(k); continue; }
                if (it.Loop)
                {
                    if (reduce) continue;
                    it.Time = (it.Time + dt) % it.Duration;
                    it.Apply(it.Time / it.Duration);
                    continue;
                }
                if (it.Delay > 0f) { it.Delay -= dt; continue; }
                it.Time += dt;
                float t = reduce ? 1f : Mathf.Clamp01(it.Time / it.Duration);
                it.Apply(it.Ease(t));
                if (t >= 1f)
                {
                    _items.RemoveAt(k);
                    it.Done?.Invoke();
                }
            }
        }

        // ------------------------------------------------------------------ tiện ích hay dùng

        /// <summary>Xuất hiện "bật" ra: scale 0 → 1 easeOutBack (0.3s).</summary>
        public static void PopIn(Transform t, float delay = 0f, float duration = Appear)
        {
            if (t == null) return;
            Run(t, "scale", duration, Ease.OutBack, v => { if (t != null) t.localScale = Vector3.one * Mathf.Max(0f, v); }, delay);
        }

        /// <summary>Các phần tử xuất hiện lần lượt cách nhau 0.05s.</summary>
        public static void StaggerIn(IList<Transform> items, float startDelay = 0f)
        {
            for (int i = 0; i < items.Count; i++) PopIn(items[i], startDelay + i * Stagger);
        }

        /// <summary>Trượt + hiện dần (chuyển màn): từ lệch `from` (đơn vị canvas) về vị trí hiện tại.</summary>
        public static void SlideFadeIn(RectTransform rt, Vector2 from, float duration = Appear)
        {
            if (rt == null) return;
            var cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            if (!Homes.TryGetValue(rt, out var home)) Homes[rt] = home = rt.anchoredPosition;
            Run(rt, "slide", duration, Ease.OutCubic, v =>
            {
                if (rt == null) return;
                rt.anchoredPosition = Vector2.LerpUnclamped(home + from, home, v);
                cg.alpha = v;
            });
        }

        /// <summary>Lún xuống (squash) khi nhấn.</summary>
        public static void Squash(Transform t)
        {
            if (t == null) return;
            Run(t, "scale", 0.08f, Ease.OutQuad, v => { if (t != null) t.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.06f, 0.88f, 1f), v); });
        }

        /// <summary>Thả ra nảy lên (bounce) về kích thước gốc.</summary>
        public static void Bounce(Transform t, float amount = 0.12f)
        {
            if (t == null) return;
            var start = t.localScale;
            Run(t, "scale", 0.35f, Ease.Linear, v =>
            {
                if (t == null) return;
                // dao động tắt dần quanh 1
                float wobble = Mathf.Sin(v * Mathf.PI * 2.5f) * (1f - v) * amount;
                var s = Vector3.Lerp(start, Vector3.one, Ease.OutQuad(v));
                t.localScale = new Vector3(s.x - wobble * 0.6f, s.y + wobble, 1f);
            });
        }

        /// <summary>Trôi nổi lên xuống nhẹ (easeInOutSine), biên độ `amp` đơn vị canvas.</summary>
        public static void Float(RectTransform rt, float amp, float period, float phase = 0f, Vector2? homePos = null)
        {
            if (rt == null) return;
            var home = homePos ?? rt.anchoredPosition;
            Loop(rt, "float", period, v =>
            {
                if (rt == null) return;
                float s = Ease.InOutSine(v < 0.5f ? v * 2f : 2f - v * 2f);
                rt.anchoredPosition = home + new Vector2(0f, (s - 0.5f) * 2f * amp);
            }, phase);
        }
    }
}
