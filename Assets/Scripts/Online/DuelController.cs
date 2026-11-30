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
    /// Chế độ "THÁCH ĐẤU": ghép ngẫu nhiên 2 người vẽ thi cùng một đề trong 40 giây. Màn tìm trận chỉ ĐẾM LÊN 1, 2, 3…
    /// giây; ngầm chọn một mốc ngẫu nhiên 10–20 s (GameConfig.RandomBotWait) — có người thật trước mốc thì ghép người,
    /// tới mốc thì ghép với BOT AI (server). Mất mạng / không có server → trận với BOT OFFLINE trên máy.
    ///
    /// Luồng: Sảnh (tên, Tìm trận, Bảng xếp hạng, Lịch sử) → "Đang tìm bạn… Ns" (đếm lên, Hủy) → trận:
    /// đề lớn, đồng hồ 40s, bảng vẽ của mình + khung nhỏ hiện nét đối thủ realtime, thanh "AI đoán" (trên máy),
    /// thẻ "Hình mẫu" ở góc (một bức vẽ mẫu của đề — bé nhìn để vẽ lại), cục tẩy như Vẽ tự do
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
        float _searchTime;          // số giây đã tìm (đếm lên trên màn hình)
        bool _resync;               // vừa tẩy → gửi lại toàn bộ nét (chỉ số nét đã đổi)
        string _samplePrompt;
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
            _drawing.StrokeRemoved += _ => { if (Current == State.Playing) _resync = true; };
        }

        void SetState(State s)
        {
            Current = s;
            StateChanged?.Invoke(s);
        }

        void WireUI(bool on)
        {
            _ui.BackClicked -= OnBack; _ui.ClearClicked -= OnClear; _ui.PrimaryClicked -= OnAgain; _ui.SecondaryClicked -= OnLobby;
            _ui.EraserClicked -= OnEraserClicked; _ui.PenClicked -= OnPenClicked; _ui.EraserSizeSelected -= SetEraserSize;
            SetEraser(false);
            if (!on) return;
            _ui.BackClicked += OnBack; _ui.ClearClicked += OnClear; _ui.PrimaryClicked += OnAgain; _ui.SecondaryClicked += OnLobby;
            _ui.EraserClicked += OnEraserClicked; _ui.PenClicked += OnPenClicked; _ui.EraserSizeSelected += SetEraserSize;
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
            RefreshRank();
            if (_net != null && !_net.IsConnected) ConnectQuietly();
        }

        /// <summary>Điểm hạng hiện có: hiện ngay từ hồ sơ đã lưu, rồi hỏi máy chủ số mới nhất (sau trận điểm đã đổi).</summary>
        async void RefreshRank()
        {
            var acc = Account.AccountService.Instance;
            _lobby.SetRank(acc?.Profile);
            if (acc == null || !acc.HasServerSession) return;
            try
            {
                var p = await acc.RefreshProfileAsync();
                if (this != null && Current == State.Lobby) _lobby.SetRank(p);
            }
            catch (Exception e) { Debug.LogWarning("[Duel] Không lấy được điểm hạng: " + e.Message); }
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
            _resync = false;
            _session?.SendClear();
        }

        /// <summary>Bấm Tẩy: luôn chuyển sang tẩy (không bật/tắt) + mở/đóng bảng cỡ tẩy.</summary>
        void OnEraserClicked()
        {
            bool already = _drawing.Eraser;
            SetEraser(true);
            if (_drawing.Eraser) _ui.SetEraserSizePanelOpen(!already || !_ui.EraserSizePanelOpen);
        }

        /// <summary>Bấm Bút: quay về vẽ.</summary>
        void OnPenClicked() => SetEraser(false);

        /// <summary>Chọn cỡ tẩy (dùng chung với Vẽ tự do — GameSettings.eraserSize) → đóng bảng.</summary>
        public void SetEraserSize(int idx)
        {
            _ui.SetSelectedEraserSize(_drawing.SetEraserSize(idx));
            _ui.SetEraserSizePanelOpen(false);
        }

        EraserCursor _eraserCursor;

        /// <summary>Vòng tròn đầu tẩy bám con trỏ (bé thấy cỡ tẩy); bắt đầu tẩy → thu bảng cỡ tẩy.</summary>
        void UpdateEraserRing()
        {
            if (_drawing == null || _ui == null) return;
            if (_drawing.IsErasing && _ui.EraserSizePanelOpen) _ui.SetEraserSizePanelOpen(false);
            _eraserCursor ??= new EraserCursor(transform, "DuelEraserRing");
            _eraserCursor.Update(_drawing, Current == State.Playing);
        }

        /// <summary>Cục tẩy (như Vẽ tự do): chụm/chạm kéo qua nét để xóa một phần.</summary>
        public void SetEraser(bool on)
        {
            if (_drawing == null) return;
            if (on && (Current != State.Playing || _phase != DuelPhase.Drawing)) return;
            _drawing.Eraser = on;
            _ui.SetEraserSelected(on);
        }

        // ------------------------------------------------------------------ tìm trận

        /// <summary>Mốc ghép BOT của lần tìm hiện tại (ngầm, không hiện lên màn hình).</summary>
        public float BotWaitSeconds { get; private set; }
        public float SearchTime => _searchTime;

        async void StartSearch(bool forceOffline)
        {
            CloseSession();
            _ui.Hide();
            _cancelSearch = false;
            _searchTime = 0f;
            BotWaitSeconds = forceOffline || _net == null
                ? UnityEngine.Random.Range(GameConfig.OfflineSearchMin, GameConfig.OfflineSearchMax)
                : GameConfig.RandomBotWait();
            SetState(State.Searching);
            _lobby.ShowSearching();
            IDuelSession session = null;
            if (!forceOffline && _net != null)
            {
                if (await _net.ConnectAsync(GameSettings.Current.playerName))
                {
                    // Matchmaker tìm người thật tới mốc BotWaitSeconds (trừ thời gian đã kết nối) → hết giờ: BOT phía server
                    session = await _net.FindMatchAsync(Mathf.Max(0.5f, BotWaitSeconds - _searchTime), GameSettings.Current.botDifficulty,
                        null, () => _cancelSearch);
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
            // Giả lập thời gian tìm đối thủ: đồng hồ vẫn đếm lên tới mốc ngẫu nhiên rồi mới vào trận
            while (_searchTime < BotWaitSeconds && !_cancelSearch && this != null) await Awaitable.NextFrameAsync();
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
            _ui.SetEraserVisible(true);
            SetEraser(false);   // bắt đầu bằng Bút (nút Bút sáng)
            SetEraserSize(GameSettings.Current.eraserSize);
            _samplePrompt = null;
            _resync = false;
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
            if (s.prompt != null && !string.IsNullOrEmpty(s.prompt.id) && s.prompt.id != _samplePrompt) LoadSample(s.prompt.id);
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
                    SetEraser(false);
                    FlushBatch();
                    _drawing.InputEnabled = false;
                    _ui.SetCenter("", 0f);
                    _ui.SetStatus("AI đang chấm điểm…");
                    break;
            }
        }

        void OnOpponentPoints(string userId, int stroke, List<Vector2> pts) => _ui.OpponentLive.AddPoints(stroke, pts);

        /// <summary>
        /// Thẻ "Hình mẫu" ở góc để bé nhìn và vẽ lại: ẢNH MINH HỌA MÀU của đề (Resources/AI/Samples/&lt;id&gt;.png — Noto Emoji,
        /// Apache-2.0); không có ảnh → một bức vẽ thật của đề (dữ liệu bot trên máy, nhóm "khó"). Không có gì → ẩn thẻ.
        /// </summary>
        async void LoadSample(string promptId)
        {
            _samplePrompt = promptId;
            var photo = Resources.Load<Texture2D>("AI/Samples/" + promptId);
            if (photo != null) { _ui.ShowSample(photo); return; }
            var d = await BotStrokeLibrary.PickAsync(promptId, "hard");
            if (this == null || _samplePrompt != promptId || Current != State.Playing) return;
            _ui.ShowSample(d != null ? DuelJson.ToPoints(d.strokes) : null);
        }

        void OnDisconnected(string reason)
        {
            if (Current != State.Playing) return;
            _toast.Show("Mất kết nối với máy chủ…", 2f, new Color(1f, 0.6f, 0.5f));
        }

        void Update()
        {
            if (Current == State.Searching)
            {
                _searchTime += Time.unscaledDeltaTime;
                _lobby.SetSearchProgress(_searchTime);
            }
            if (Current == State.Searching || Current == State.Playing) _session?.Tick(Time.deltaTime);
            UpdateEraserRing();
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
            if (_resync)
            {
                // Cục tẩy cắt/xóa nét → chỉ số nét thay đổi: xóa bức bên kia rồi gửi lại toàn bộ nét hiện có
                _resync = false;
                _session.SendClear();
                _sent.Clear();
            }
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
            SetEraser(false);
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
