using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Trận Thách đấu OFFLINE với BOT (khi mất mạng / không kết nối được server):
    /// mô phỏng y hệt match handler của server trên máy — COUNTDOWN 3s → DRAWING (GameConfig.DuelDrawSeconds) → chấm điểm → RESULT.
    /// BOT phát dần nét người thật (bot_strokes trong StreamingAssets) theo thời gian; chấm bằng CNN trên máy
    /// (DuelRules.ScoreTimeline + DuelRules.Decide — cùng luật với server).
    /// </summary>
    public class OfflineBotSession : IDuelSession
    {
        const float CountdownSec = 3f;
        static float DrawingSec => Core.GameConfig.DuelDrawSeconds;

        public string MyUserId => "me";
        public bool IsOffline => true;
        public event Action<DuelStateMsg> StateChanged;
        public event Action<string, int, List<Vector2>> OpponentPoints;
#pragma warning disable 0067   // bot không xóa bảng / không mất kết nối
        public event Action<string> OpponentCleared;
        public event Action<string> Disconnected;
#pragma warning restore 0067
        public event Action<DuelResultMsg> ResultReceived;

        readonly DuelStateMsg _state = new DuelStateMsg();
        readonly BotStrokeLibrary.BotDrawing _bot;
        readonly List<NetStroke> _mine = new List<NetStroke>();
        readonly int[] _botCursor;
        readonly string _botId = "bot-offline";
        float _phaseLeft, _drawElapsed;
        int _lastSecond = -1;
        bool _finished;

        static readonly string[] BotNames = { "Bông", "Mít", "Bi", "Su Su", "Cún", "Bắp", "Na", "Kem", "Tôm", "Mèo Ú" };
        static readonly string[] Avatars = { "cat", "dog", "rabbit", "duck", "pig", "lion" };

        public string BotName { get; }

        public OfflineBotSession(string myName, AiCategory prompt, BotStrokeLibrary.BotDrawing bot)
        {
            _bot = bot;
            _botCursor = new int[bot != null ? bot.strokes.Count : 0];
            BotName = BotNames[UnityEngine.Random.Range(0, BotNames.Length)];
            _state.prompt = new DuelPrompt { id = prompt.id, vi = prompt.vi, emoji = prompt.emoji };
            _state.players.Add(new DuelPlayer { userId = MyUserId, name = myName, avatar = "user", isBot = false });
            _state.players.Add(new DuelPlayer { userId = _botId, name = BotName, avatar = Avatars[UnityEngine.Random.Range(0, Avatars.Length)], isBot = true });
            Enter(DuelPhase.Countdown, CountdownSec);
        }

        void Enter(string phase, float seconds)
        {
            _state.phase = phase;
            _phaseLeft = seconds;
            _lastSecond = -1;
            Emit();
        }

        void Emit()
        {
            _state.remainingMs = Mathf.Max(0f, _phaseLeft) * 1000f;
            StateChanged?.Invoke(_state);
        }

        public void Tick(float dt)
        {
            if (_finished) return;
            _phaseLeft -= dt;
            int sec = Mathf.CeilToInt(_phaseLeft);
            if (sec != _lastSecond) { _lastSecond = sec; Emit(); }
            if (_state.phase == DuelPhase.Countdown && _phaseLeft <= 0f) Enter(DuelPhase.Drawing, DrawingSec);
            else if (_state.phase == DuelPhase.Drawing)
            {
                _drawElapsed += dt;
                PlayBot(_drawElapsed * 1000f);
                if (_phaseLeft <= 0f) Score();
            }
        }

        void PlayBot(float ms)
        {
            if (_bot == null) return;
            for (int k = 0; k < _bot.strokes.Count; k++)
            {
                var s = _bot.strokes[k];
                int from = _botCursor[k], to = from;
                while (to < s.t.Count && s.t[to] <= ms) to++;
                if (to == from) continue;
                var pts = new List<Vector2>(to - from);
                for (int i = from; i < to; i++) pts.Add(new Vector2(s.x[i], s.y[i]));
                _botCursor[k] = to;
                OpponentPoints?.Invoke(_botId, k, pts);
            }
        }

        public void SendPoints(int strokeIndex, List<float> p)
        {
            if (_state.phase != DuelPhase.Drawing) return;
            while (_mine.Count <= strokeIndex) _mine.Add(new NetStroke());
            var s = _mine[strokeIndex];
            for (int i = 0; i + 2 < p.Count; i += 3) { s.x.Add(p[i]); s.y.Add(p[i + 1]); s.t.Add(p[i + 2]); }
        }

        public void SendClear() => _mine.Clear();

        void Score()
        {
            _finished = true;
            Enter(DuelPhase.Scoring, 0f);
            var clf = DrawingClassifier.Instance;
            int ci = AiCategories.IndexOf(_state.prompt.id);
            var me = DuelRules.ScoreTimeline(clf, ci, _mine);
            var botStrokes = _bot != null ? _bot.strokes : new List<NetStroke>();
            var bot = DuelRules.ScoreTimeline(clf, ci, botStrokes);
            int w = DuelRules.Decide(me, bot);
            var res = new DuelResultMsg
            {
                matchId = "offline-" + DateTime.Now.Ticks, prompt = _state.prompt, draw = w < 0, withBot = true, offline = true,
                winner = w == 0 ? MyUserId : w == 1 ? _botId : null, reason = w < 0 ? "draw" : "ai",
            };
            res.players.Add(Side(_state.players[0], me, _mine));
            res.players.Add(Side(_state.players[1], bot, botStrokes));
            _state.phase = DuelPhase.Result;
            Emit();
            ResultReceived?.Invoke(res);
        }

        static DuelResultPlayer Side(DuelPlayer p, SideScore s, List<NetStroke> strokes) => new DuelResultPlayer
        {
            userId = p.userId, name = p.name, avatar = p.avatar, isBot = p.isBot, finalProb = s.FinalProb,
            firstRecognizedMs = s.FirstRecognizedMs, recognized = s.Recognized, strokes = strokes,
        };

        public void Leave() => _finished = true;
    }
}
