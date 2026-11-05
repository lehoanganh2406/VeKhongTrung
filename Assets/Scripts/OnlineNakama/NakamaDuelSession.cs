#if NAKAMA_SDK
using System;
using System.Collections.Generic;
using System.Text;
using Nakama;
using UnityEngine;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Một trận Thách đấu ONLINE: nghe thông điệp từ match handler của server (STATE, STROKE_BATCH, RESULT, CLEAR)
    /// và gửi lô nét vẽ của mình. Kết quả do SERVER chấm (client không quyết định thắng thua).
    /// </summary>
    public class NakamaDuelSession : IDuelSession
    {
        readonly ISocket _socket;
        string _matchId;
        bool _attached;

        public string MyUserId { get; }
        public bool IsOffline => false;
        public event Action<DuelStateMsg> StateChanged;
        public event Action<string, int, List<Vector2>> OpponentPoints;
        public event Action<string> OpponentCleared;
        public event Action<DuelResultMsg> ResultReceived;
        public event Action<string> Disconnected;

        public NakamaDuelSession(ISocket socket, string myUserId)
        {
            _socket = socket;
            MyUserId = myUserId;
            _socket.ReceivedMatchState += OnState;
            _socket.Closed += OnClosed;
        }

        public void Attach(string matchId)
        {
            _matchId = matchId;
            _attached = true;
        }

        public void Detach()
        {
            _socket.ReceivedMatchState -= OnState;
            _socket.Closed -= OnClosed;
            _attached = false;
        }

        void OnClosed(string reason) => Disconnected?.Invoke(reason);

        void OnState(IMatchState m)
        {
            if (_matchId != null && m.MatchId != _matchId) return;
            string json = Encoding.UTF8.GetString(m.State);
            try
            {
                switch (m.OpCode)
                {
                    case DuelOp.State:
                        StateChanged?.Invoke(JsonUtility.FromJson<DuelStateMsg>(json));
                        break;
                    case DuelOp.StrokeBatch:
                        var b = JsonUtility.FromJson<StrokeBatchMsg>(json);
                        if (b.u == MyUserId) break;
                        var pts = new List<Vector2>(b.p.Count / 3);
                        for (int i = 0; i + 2 < b.p.Count; i += 3) pts.Add(new Vector2(b.p[i], b.p[i + 1]));
                        OpponentPoints?.Invoke(b.u, b.s, pts);
                        break;
                    case DuelOp.Clear:
                        var c = JsonUtility.FromJson<StrokeBatchMsg>(json);
                        if (c.u != MyUserId) OpponentCleared?.Invoke(c.u);
                        break;
                    case DuelOp.Result:
                        ResultReceived?.Invoke(DuelJson.ParseResult(json));
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Nakama] Thông điệp trận lỗi: " + e.Message);
            }
        }

        public void SendPoints(int strokeIndex, List<float> p)
        {
            if (!_attached || p.Count == 0) return;
            var msg = new StrokeBatchMsg { s = strokeIndex, p = p };
            _ = _socket.SendMatchStateAsync(_matchId, DuelOp.StrokeBatch, JsonUtility.ToJson(msg));
        }

        public void SendClear()
        {
            if (_attached) _ = _socket.SendMatchStateAsync(_matchId, DuelOp.Clear, "{}");
        }

        public void Leave()
        {
            if (_attached && _socket.IsConnected) _ = _socket.LeaveMatchAsync(_matchId);
            Detach();
        }

        public void Tick(float deltaTime) { }
    }
}
#endif
