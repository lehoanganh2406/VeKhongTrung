using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Nét vẽ người thật cho BOT OFFLINE: StreamingAssets/AI/bot_strokes/&lt;đề&gt;.json (bản rút gọn của dữ liệu
    /// server dùng, do ml/scripts/copy_to_targets.sh tạo). Chọn bức vẽ theo độ khó như ai-service:
    /// dễ = bức vẽ model ít chắc chắn, khó = bức vẽ được nhận ra nhanh; khó vẽ nhanh hơn, dễ vẽ chậm hơn.
    /// </summary>
    public static class BotStrokeLibrary
    {
        [Serializable] public class BotDrawing { public float confidence; public float duration_ms; public List<NetStroke> strokes = new List<NetStroke>(); }
        [Serializable] class FileData { public List<BotDrawing> drawings = new List<BotDrawing>(); }

        static readonly Dictionary<string, List<BotDrawing>> Cache = new Dictionary<string, List<BotDrawing>>();

        public static async Awaitable<BotDrawing> PickAsync(string category, string difficulty)
        {
            if (!Cache.TryGetValue(category, out var list))
            {
                string json = await StreamingAssetsReader.ReadTextAsync($"AI/bot_strokes/{category}.json");
                list = string.IsNullOrEmpty(json) ? new List<BotDrawing>() : JsonUtility.FromJson<FileData>(json)?.drawings ?? new List<BotDrawing>();
                list.Sort((a, b) => a.confidence.CompareTo(b.confidence));
                Cache[category] = list;
            }
            if (list.Count == 0) return null;
            float lo, hi, speed;
            switch (difficulty)
            {
                case "easy": lo = 0f; hi = 0.45f; speed = Core.GameConfig.BotPaceEasy; break;
                case "hard": lo = 0.75f; hi = 1f; speed = Core.GameConfig.BotPaceHard; break;
                default: lo = 0.35f; hi = 0.8f; speed = Core.GameConfig.BotPaceNormal; break;
            }
            int a = Mathf.Clamp((int)(lo * list.Count), 0, list.Count - 1);
            int b = Mathf.Clamp(Mathf.Max(a + 1, (int)(hi * list.Count)), a + 1, list.Count);
            var src = list[UnityEngine.Random.Range(a, b)];
            // Giống ai-service: bot vẽ xong trong 85% thời gian trận
            float maxMs = Core.GameConfig.DuelDrawSeconds * 850f;
            if (src.duration_ms > 0f) speed = Mathf.Min(speed, maxMs / src.duration_ms);
            var copy = new BotDrawing { confidence = src.confidence, duration_ms = src.duration_ms * speed };
            foreach (var s in src.strokes)
            {
                var ns = new NetStroke();
                ns.x.AddRange(s.x);
                ns.y.AddRange(s.y);
                foreach (var t in s.t) ns.t.Add(t * speed);
                copy.strokes.Add(ns);
            }
            return copy;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();
    }
}
