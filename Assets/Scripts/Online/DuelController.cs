using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;
using VeCuChiTay.Audio;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.UI;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Chế độ "THÁCH ĐẤU": ghép ngẫu nhiên 2 người vẽ thi cùng một đề trong 40 giây; không tìm thấy người
    /// trong 10 giây thì ghép với BOT AI (server). Mất mạng / không có server → trận với BOT OFFLINE trên máy.
    ///
    /// Luồng: Sảnh (tên, Tìm trận, Bảng xếp hạng, Lịch sử) → "Đang tìm đối thủ..." (10s, Hủy) → trận:
    /// đề lớn, đồng hồ 40s, bảng vẽ của mình + khung nhỏ hiện nét đối thủ realtime, thanh "AI đoán" (trên máy)
    /// → kết quả do SERVER chấm: thắng/thua/hòa, điểm hạng, hai bức vẽ cạnh nhau, AI nhận ra lúc mấy giây.
    /// Nét của mình gửi theo lô ~100 ms (StrokeBatchInterval), tọa độ StrokeSpace 0..1000 (y xuống), t (ms).
    /// </summary>
    public class DuelController : MonoBehaviour
    {
        public enum State { Inactive, Lobby, Searching, Playing, Result }
        public State Current { get; private set; } = State.Inactive;

        /// <summary>(kết quả, tôi thắng?, ping TB ms) — log đánh giá, Bộ sưu tập, sảnh 3D.</summary>
        public event Action<DuelResultMsg, string, float> MatchFinished;
        public event Action<State> StateChanged;

        DrawingManager _drawing;
        TimedDrawUI _ui;
        DuelLobbyUI _lobby;
        ToastUI _toast;
        Confetti _confetti;
        Action _onExit;
        INetworkService _net;

        IDuelSession _session;
        string _phase;
        DuelStateMsg _lastState;
        Rect _area;
        float _drawStart, _batchTimer, _pingTimer;
        int _seenVersion = -1;
        readonly List<int> _sent = new List<int>();          // số điểm đã gửi của từng nét
        readonly List<float> _pings = new List<float>();
        bool _cancelSearch;
        string _opponentId;
        DuelResultMsg _lastResult;

        public INetworkService Network => _net;

        /// <summary>
        /// Màn ăn mừng (ví dụ sảnh 3D: người thắng nhảy, cúp xoay) chạy TRƯỚC bảng kết quả 2D.
        /// Nhận (kết quả, id của tôi, hàm hiện bảng kết quả); trả về true nếu sẽ tự gọi hàm đó.
        /// </summary>
        public Func<DuelResultMsg, string, Action, bool> Celebrate;
        public float LastPingMs { get; private set; } = -1f;

        public void Init(DrawingManager drawing, TimedDrawUI ui, DuelLobbyUI lobby, ToastUI toast, Confetti confetti, Action onExit)
        {
            _drawing = drawing;
            _ui = ui;
            _lobby = lobby;
            _toast = toast;
            _confetti = confetti;
            _onExit = onExit;
            _net = NetworkServiceFactory.Create();
            _lobby.FindClicked += () => StartSearch(false);
            _lobby.OfflineClicked += () => StartSearch(true);
            _lobby.BackClicked += OnBack;
            _lobby.CancelClicked += () => _cancelSearch = true;
        }

        void SetState(State s)
        {
            Current = s;
            StateChanged?.Invoke(s);
        }

        void WireUI(bool on)
        {
            _ui.BackClicked -= OnBack; _ui.ClearClicked -= OnClear; _ui.PrimaryClicked -= OnAgain; _ui.SecondaryClicked -= OnLobby;
            if (!on) return;
            _ui.BackClicked += OnBack; _ui.ClearClicked += OnClear; _ui.PrimaryClicked += OnAgain; _ui.SecondaryClicked += OnLobby;
        }

        // ------------------------------------------------------------------ sảnh

        public bool Enter()
        {
            if (string.IsNullOrEmpty(GameSettings.Current.playerName))
            {
                GameSettings.Current.playerName = NameGenerator.Random();
                GameSettings.Current.Save();
            }
            ShowLobby();
            return true;
        }

        void ShowLobby()
        {
            CloseSession();
            WireUI(false);
            _ui.Hide();
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            _lobby.Show(_net != null ? _net.Status : "Chưa cài Nakama SDK — chỉ chơi được với bot offline", _net != null);
            SetState(State.Lobby);
            if (_net != null && !_net.IsConnected) ConnectQuietly();
        }

        async void ConnectQuietly()
        {
            await _net.ConnectAsync(GameSettings.Current.playerName);
            if (Current == State.Lobby) _lobby.SetStatus(_net.Status);
        }

        public void Exit()
        {
            CloseSession();
            WireUI(false);
            _ui.Hide();
            _lobby.Hide();
            _drawing.InputEnabled = false;
            _drawing.ClearAll();
            SetState(State.Inactive);
        }

        void OnBack()
        {
            if (Current == State.Playing || Current == State.Result) { ShowLobby(); return; }
            Exit();
            _onExit?.Invoke();
        }

        void OnLobby() => ShowLobby();
        void OnAgain() => StartSearch(_session != null && _session.IsOffline && _net == null);

        void OnClear()
        {
            if (Current != State.Playing || _phase != DuelPhase.Drawing) return;
            _drawing.ClearAll();
            _sent.Clear();
            _session?.SendClear();
        }

        // ------------------------------------------------------------------ tìm trận

        async void StartSearch(bool forceOffline)
        {
            CloseSession();
            _ui.Hide();
            _cancelSearch = false;
            SetState(State.Searching);
            _lobby.ShowSearching(GameConfig.MatchmakingWaitSeconds);
            IDuelSession session = null;
            if (!forceOffline && _net != null)
            {
                if (await _net.ConnectAsync(GameSettings.Current.playerName))
                {
                    session = await _net.FindMatchAsync(GameConfig.MatchmakingWaitSeconds, GameSettings.Current.botDifficulty,
                        t => _lobby.SetSearchProgress(t), () => _cancelSearch);
                }
                if (_cancelSearch) { ShowLobby(); return; }
                if (session == null)
                    _toast.Show("Không kết nối được máy chủ — chuyển sang đấu với BOT offline", 3f, new Color(1f, 0.8f, 0.5f));
            }
            if (session == null) session = await CreateOfflineSession();
            if (_cancelSearch) { ShowLobby(); return; }
            if (session == null)
            {
                _toast.Show("Chưa có model AI / dữ liệu bot — không thể chơi offline", 3f, new Color(1f, 0.6f, 0.5f));
                ShowLobby();
                return;
            }
            BeginMatch(session);
        }

        async Awaitable<IDuelSession> CreateOfflineSession()
        {
            var clf = DrawingClassifier.Instance;
            if (clf == null || !clf.IsReady) return null;
            var prompt = AiCategories.Random();
            if (prompt == null) return null;
            var bot = await BotStrokeLibrary.PickAsync(prompt.id, GameSettings.Current.botDifficulty);
            // Giả lập thời gian tìm đối thủ ngắn cho tự nhiên
            await Awaitable.WaitForSecondsAsync(1.0f);
            return new OfflineBotSession(GameSettings.Current.playerName, prompt, bot);
        }

        // ------------------------------------------------------------------ trong trận

        void BeginMatch(IDuelSession session)
        {
            _session = session;
            _session.StateChanged += OnState;
            _session.OpponentPoints += OnOpponentPoints;
            _session.OpponentCleared += _ => _ui.OpponentLive.Clear();
            _session.ResultReceived += OnResult;
            _session.Disconnected += OnDisconnected;
            _lobby.Hide();
            _drawing.ClearAll();
            _drawing.InputEnabled = false;
            _drawing.CurrentColor = KidPalette.Blue;
            _drawing.CurrentWidth = 0.14f;
            _sent.Clear();
            _pings.Clear();
            _phase = null;
            _opponentId = null;
            WireUI(true);
            _ui.Show("Đang chờ đối thủ…", true, "");
            _ui.Guess.SetTitle("AI đoán (trên máy):");
            if (session.IsOffline) _ui.SetStatus("<size=28>Chế độ offline: đấu với bot, chấm bằng AI trên máy</size>");
            SetState(State.Playing);
        }

        void OnState(DuelStateMsg s)
        {
            _lastState = s;
            if (s.players != null)
                foreach (var p in s.players)
                    if (p.userId != _session.MyUserId) { _opponentId = p.userId; _ui.SetOpponentName("Đối thủ: " + p.name); }
            if (s.prompt != null && !string.IsNullOrEmpty(s.prompt.vi)) _ui.SetPrompt($"Vẽ: {s.prompt.vi}");
            _ui.SetTimer(s.phase == DuelPhase.Drawing ? s.remainingMs / 1000f : -1f);
            if (s.phase == _phase) return;
            _phase = s.phase;
            switch (s.phase)
            {
                case DuelPhase.Countdown:
                    _ui.SetCenter("3", 0f);
                    SoundFX.Instance?.Beep();
                    break;
                case DuelPhase.Drawing:
                    _ui.SetCenter("Vẽ nào!", 0.8f);
                    SoundFX.Instance?.Go();
                    _area = PlayArea.Instance != null ? PlayArea.Instance.ContentRect : new Rect(-8, -5, 16, 10);
                    _drawStart = Time.time;
                    _drawing.EnableInputImmediately();
                    break;
                case DuelPhase.Scoring:
                    FlushBatch();
                    _drawing.InputEnabled = false;
                    _ui.SetCenter("", 0f);
                    _ui.SetStatus("AI đang chấm điểm…");
                    break;
            }
        }

        void OnOpponentPoints(string userId, int stroke, List<Vector2> pts) => _ui.OpponentLive.AddPoints(stroke, pts);

        void OnDisconnected(string reason)
        {
            if (Current != State.Playing) return;
            _toast.Show("Mất kết nối với máy chủ…", 2f, new Color(1f, 0.6f, 0.5f));
        }

        void Update()
        {
            if (Current == State.Searching || Current == State.Playing) _session?.Tick(Time.deltaTime);
            if (Current != State.Playing) return;
            if (_phase == DuelPhase.Countdown && _lastState != null)
                _ui.SetCenter(Mathf.Max(1, Mathf.CeilToInt(_lastState.remainingMs / 1000f)).ToString(), 0f);
            if (_phase != DuelPhase.Drawing) return;

            _batchTimer += Time.deltaTime;
            if (_batchTimer >= GameConfig.StrokeBatchInterval) { _batchTimer = 0f; FlushBatch(); }
            UpdateAiGuess();
            if (!_session.IsOffline && _net != null && (_pingTimer += Time.deltaTime) >= GameConfig.PingInterval)
            {
                _pingTimer = 0f;
                MeasurePing();
            }
        }

        async void MeasurePing()
        {
            float ms = await _net.PingAsync();
            if (ms >= 0) { LastPingMs = ms; _pings.Add(ms); }
        }

        /// <summary>Gửi các điểm mới (theo từng nét) kể từ lần gửi trước, kèm thời gian t (ms) từ lúc bắt đầu vẽ.</summary>
        void FlushBatch()
        {
            if (_session == null) return;
            var strokes = _drawing.Strokes;
            float t = (Time.time - _drawStart) * 1000f;
            for (int i = 0; i < strokes.Count; i++)
            {
                while (_sent.Count <= i) _sent.Add(0);
                var pts = strokes[i].Points;
                if (pts.Count <= _sent[i]) continue;
                var p = new List<float>((pts.Count - _sent[i]) * 3);
                for (int k = _sent[i]; k < pts.Count; k++)
                {
                    var n = StrokeSpace.ToNet(pts[k], _area);
                    p.Add(Mathf.Round(n.x * 10f) / 10f);
                    p.Add(Mathf.Round(n.y * 10f) / 10f);
                    p.Add(Mathf.Round(t));
                }
                _sent[i] = pts.Count;
                _session.SendPoints(i, p);
            }
        }

        void UpdateAiGuess()
        {
            var clf = DrawingClassifier.Instance;
            if (clf == null || !clf.IsReady || _drawing.Version == _seenVersion || _drawing.Strokes.Count == 0) return;
            _seenVersion = _drawing.Version;
            string target = _lastState?.prompt?.id;
            clf.Request(DrawingRasterizer.FromWorld(FreeDrawMode.CollectPoints(_drawing.Strokes)), preds =>
            {
                if (Current == State.Playing) _ui.Guess.Set(preds, target);
            });
        }

        // ------------------------------------------------------------------ kết quả

        void OnResult(DuelResultMsg r)
        {
            if (r == null) return;
            _lastResult = r;
            _drawing.InputEnabled = false;
            SetState(State.Result);
            var me = r.Find(_session.MyUserId) ?? (r.players.Count > 0 ? r.players[0] : null);
            var opp = me != null ? r.Other(me.userId) : null;
            bool won = !r.draw && me != null && r.winner == me.userId;
            // Lời với trẻ: luôn động viên, không bao giờ "Thua"
            string title = r.draw ? "Hòa nhau rồi!" : won ? "Bé thắng rồi!" : "Gần được rồi! Thử lại nhé!";
            Color color = r.draw ? KidPalette.Yellow : won ? KidPalette.Green : KidPalette.Orange;
            string Recog(DuelResultPlayer p) => p == null ? "—" : p.recognized ? $"AI nhận ra lúc {p.firstRecognizedMs / 1000f:0.0}s" : "AI chưa nhận ra";
            string detail = r.reason == "opponent_left" ? "Đối thủ đã rời trận.\n" : r.reason == "ai_unavailable" ? "Máy chủ AI gặp sự cố — tính hòa.\n" : "";
            detail += $"Đề: {r.prompt?.vi}   ·   Bé: {Recog(me)} ({(me?.finalProb ?? 0) * 100f:0}%)   ·   {opp?.name}: {Recog(opp)} ({(opp?.finalProb ?? 0) * 100f:0}%)";
            if (me != null && !r.offline)
                detail += $"\nĐiểm hạng: {me.rankBefore} thành <b>{me.rankAfter}</b> ({(me.delta >= 0 ? "+" : "")}{me.delta})";
            if (r.offline) detail += "\n<size=26>(Trận offline với bot — không tính điểm hạng)</size>";

            var mine = me != null && me.strokes.Count > 0 ? DuelJson.ToPoints(me.strokes) : StrokeSpace.ToNet(FreeDrawMode.CollectPoints(_drawing.Strokes), _area);
            var theirs = opp != null ? DuelJson.ToPoints(opp.strokes) : new List<List<Vector2>>();
            _ui.SetStatus("");
            int winner = r.draw ? -1 : won ? 0 : 1;   // bục + vương miện cho người thắng
            void ShowUi() => _ui.ShowResult(title, color, detail, mine, me?.name ?? "Bé", theirs, opp != null ? opp.name : "Đối thủ", "Đấu tiếp", "Sảnh", winner);
            if (Celebrate == null || !Celebrate(r, me?.userId, ShowUi)) ShowUi();
            if (won) { _confetti.Play(); SoundFX.Instance?.Stars(3); }
            else if (r.draw) SoundFX.Instance?.Stars(1);
            else SoundFX.Instance?.Fail();
            float avgPing = 0f;
            foreach (var p in _pings) avgPing += p;
            avgPing = _pings.Count > 0 ? avgPing / _pings.Count : -1f;
            MatchFinished?.Invoke(r, me?.userId, avgPing);
        }

        public DuelResultMsg LastResult => _lastResult;

        void CloseSession()
        {
            if (_session == null) return;
            _session.StateChanged -= OnState;
            _session.OpponentPoints -= OnOpponentPoints;
            _session.ResultReceived -= OnResult;
            _session.Disconnected -= OnDisconnected;
            _session.Leave();
            _session = null;
        }

        void OnDestroy() => _net?.Shutdown();
    }

    /// <summary>Tên ngẫu nhiên vui nhộn cho bé (có thể đổi trong sảnh).</summary>
    public static class NameGenerator
    {
        static readonly string[] A = { "Mèo", "Thỏ", "Gấu", "Cá", "Chim", "Cún", "Vịt", "Sóc", "Hổ", "Voi" };
        static readonly string[] B = { "Xanh", "Vàng", "Hồng", "Nhanh", "Vui", "Tí Hon", "Siêu", "Ngộ Nghĩnh" };
        public static string Random() => $"{A[UnityEngine.Random.Range(0, A.Length)]} {B[UnityEngine.Random.Range(0, B.Length)]} {UnityEngine.Random.Range(10, 100)}";
    }
}
