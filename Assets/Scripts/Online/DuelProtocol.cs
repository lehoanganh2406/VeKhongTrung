using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Online
{
    /// <summary>Mã thông điệp — khớp server/nakama/src/config.ts (OpCode).</summary>
    public static class DuelOp
    {
        public const long State = 1;
        public const long StrokeBatch = 2;
        public const long Result = 3;
        public const long Clear = 4;
    }

    public static class DuelPhase
    {
        public const string Waiting = "WAITING", Countdown = "COUNTDOWN", Drawing = "DRAWING", Scoring = "SCORING", Result = "RESULT";
    }

    // ---------------- Thông điệp JSON (tên trường khớp server) ----------------

    [Serializable] public class DuelPrompt { public string id; public string vi; public string emoji; }
    [Serializable] public class DuelPlayer { public string userId; public string name; public string avatar; public bool isBot; }

    [Serializable]
    public class DuelStateMsg
    {
        public string phase;
        public float remainingMs;
        public DuelPrompt prompt;
        public List<DuelPlayer> players = new List<DuelPlayer>();
    }

    /// <summary>Lô điểm: s = chỉ số nét, p = [x0, y0, t0, x1, ...] (tọa độ StrokeSpace 0..1000, y xuống; t ms từ lúc bắt đầu vẽ).</summary>
    [Serializable] public class StrokeBatchMsg { public string u; public int s; public List<float> p = new List<float>(); }

    [Serializable] public class Top3Item { public string category; public float prob; }

    [Serializable] public class NetStroke { public List<float> x = new List<float>(); public List<float> y = new List<float>(); public List<float> t = new List<float>(); }

    [Serializable]
    public class DuelResultPlayer
    {
        public string userId;
        public string name;
        public string avatar;
        public bool isBot;
        /// <summary>-1 nếu AI không nhận ra (JSON null được JsonUtility đọc thành 0 → server luôn gửi số hoặc null; xem HasRecognized).</summary>
        public float firstRecognizedMs;
        public bool recognized;
        public float finalProb;
        public List<Top3Item> top3 = new List<Top3Item>();
        public int rankBefore, rankAfter, delta;
        public List<NetStroke> strokes = new List<NetStroke>();
    }

    [Serializable]
    public class DuelResultMsg
    {
        public string matchId;
        public DuelPrompt prompt;
        public string winner;
        public bool draw;
        public string reason;
        public bool withBot;
        public bool offline;
        public List<DuelResultPlayer> players = new List<DuelResultPlayer>();

        public DuelResultPlayer Find(string userId) => players.Find(p => p.userId == userId);
        public DuelResultPlayer Other(string userId) => players.Find(p => p.userId != userId);
    }

    public static class DuelJson
    {
        /// <summary>
        /// JsonUtility không đọc được null cho số: server gửi "firstRecognizedMs": null khi chưa nhận ra.
        /// Thay null bằng -1 và đặt cờ recognized trước khi parse.
        /// </summary>
        public static DuelResultMsg ParseResult(string json)
        {
            string fixedJson = json.Replace("\"firstRecognizedMs\":null", "\"firstRecognizedMs\":-1");
            var r = JsonUtility.FromJson<DuelResultMsg>(fixedJson);
            if (r != null) foreach (var p in r.players) p.recognized = p.firstRecognizedMs >= 0;
            return r;
        }

        public static List<List<Vector2>> ToPoints(List<NetStroke> strokes)
        {
            var r = new List<List<Vector2>>();
            if (strokes == null) return r;
            foreach (var s in strokes)
            {
                var pts = new List<Vector2>(s.x.Count);
                for (int i = 0; i < s.x.Count && i < s.y.Count; i++) pts.Add(new Vector2(s.x[i], s.y[i]));
                r.Add(pts);
            }
            return r;
        }
    }
}
