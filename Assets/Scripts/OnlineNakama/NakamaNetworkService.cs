#if NAKAMA_SDK
// =====================================================================================================
// Kết nối Nakama (Nakama Unity SDK, cài qua UPM git URL — xem Packages/manifest.json).
// Assembly VeCuChiTay.Online: define NAKAMA_SDK tự bật khi có package com.heroiclabs.nakama-unity
// (versionDefines). Không có SDK → không biên dịch, game dùng trận BOT OFFLINE.
// =====================================================================================================
#pragma warning disable 0649   // lớp DTO được JsonUtility điền giá trị
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nakama;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Dịch vụ mạng: đăng nhập bằng device id, đặt tên hiển thị, kết nối socket realtime, tự kết nối lại,
    /// ghép trận (matchmaker 10 giây → hết giờ thì RPC find_bot_match), bảng xếp hạng, lịch sử, ping.
    /// Host/port/server key lấy từ ServerConfig (bản build; Development cho đổi trong Cài đặt). Phiên = phiên tài khoản.
    /// </summary>
    public class NakamaNetworkService : INetworkService
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register() => NetworkServiceFactory.Factory = () => new NakamaNetworkService();

        IClient _client;
        ISession _session;
        ISocket _socket;
        string _displayName;
        bool _shuttingDown;
        int _reconnectAttempt;

        public bool IsConnected => _socket != null && _socket.IsConnected;
        public string UserId => _session?.UserId;
        public string Status { get; private set; } = "Chưa kết nối";
        public ISocket Socket => _socket;

        public async Task<bool> ConnectAsync(string displayName)
        {
            _displayName = displayName;
            if (IsConnected) return true;
            var cfg = Account.ServerConfig.Current;
            try
            {
                Status = $"Đang kết nối {cfg.host}:{cfg.port}...";
                _client = NakamaShared.Client;
                // Dùng phiên của TÀI KHOẢN (khách / email); chưa đăng nhập máy chủ → đăng nhập khách bằng device id
                var acc = Account.AccountService.Instance;
                if (acc != null && (acc.HasServerSession || await acc.UpgradeOfflineGuestAsync()))
                {
                    await acc.EnsureFreshAsync();
                    _session = NakamaShared.SessionFrom(acc.Session);
                    if (_session == null)
                    {
                        Status = "Phiên đăng nhập không dùng được cho Thách đấu — hãy đăng nhập lại";
                        Debug.LogWarning("[Nakama] " + Status);
                        return false;
                    }
                }
                else
                {
                    _session = await _client.AuthenticateDeviceAsync(Account.DeviceIds.Get(), null, true);
                }
                _socket = _client.NewSocket(true);   // sự kiện socket chạy trên main thread
                _socket.Closed += OnClosed;
                await _socket.ConnectAsync(_session, true, cfg.timeoutSeconds);
                _reconnectAttempt = 0;
                Status = "Đã kết nối";
                return true;
            }
            catch (Exception e)
            {
                Status = "Không kết nối được máy chủ: " + e.Message;
                Debug.LogWarning("[Nakama] " + Status);
                return false;
            }
        }

        /// <summary>Tự kết nối lại với thời gian chờ tăng dần 1, 2, 4, 8, 16 giây.</summary>
        async void OnClosed(string reason)
        {
            if (_shuttingDown || _session == null) return;
            Status = "Mất kết nối, đang thử lại...";
            while (!_shuttingDown && _reconnectAttempt < 5)
            {
                await Task.Delay(1000 * (1 << _reconnectAttempt));
                _reconnectAttempt++;
                try
                {
                    var acc = Account.AccountService.Instance;
                    if (acc != null && acc.HasServerSession) { await acc.EnsureFreshAsync(); _session = NakamaShared.SessionFrom(acc.Session); }
                    else if (_session.IsExpired) _session = await _client.SessionRefreshAsync(_session);
                    await _socket.ConnectAsync(_session, true, Account.ServerConfig.Current.timeoutSeconds);
                    Status = "Đã kết nối lại";
                    _reconnectAttempt = 0;
                    return;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Nakama] Kết nối lại lần {_reconnectAttempt} thất bại: {e.Message}");
                }
            }
            Status = "Mất kết nối máy chủ";
        }

        public async Task<IDuelSession> FindMatchAsync(float humanWaitSeconds, string botDifficulty,
            Action<float> progress, Func<bool> cancelled)
        {
            if (!IsConnected && !await ConnectAsync(_displayName)) return null;
            IMatchmakerMatched matched = null;
            void OnMatched(IMatchmakerMatched m) => matched = m;
            _socket.ReceivedMatchmakerMatched += OnMatched;
            var session = new NakamaDuelSession(_socket, _session.UserId);   // nghe sự kiện trận từ trước khi vào
            try
            {
                var ticket = await _socket.AddMatchmakerAsync("*", 2, 2);
                float waited = 0f;
                while (matched == null && waited < humanWaitSeconds)
                {
                    if (cancelled()) { await SafeRemove(ticket); session.Detach(); return null; }
                    await Task.Delay(100);
                    waited += 0.1f;
                    progress?.Invoke(waited);
                }
                IMatch match;
                if (matched != null)
                {
                    match = await _socket.JoinMatchAsync(matched);
                }
                else
                {
                    // Hết thời gian chờ người → hủy vé, tạo trận với BOT phía server
                    await SafeRemove(ticket);
                    if (cancelled()) { session.Detach(); return null; }
                    var rpc = await _socket.RpcAsync("find_bot_match", "{\"difficulty\":\"" + botDifficulty + "\"}");
                    string matchId = JsonUtility.FromJson<BotMatchReply>(rpc.Payload).match_id;
                    match = await _socket.JoinMatchAsync(matchId);
                }
                session.Attach(match.Id);
                return session;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Nakama] Ghép trận thất bại: " + e.Message);
                session.Detach();
                return null;
            }
            finally
            {
                _socket.ReceivedMatchmakerMatched -= OnMatched;
            }
        }

        [Serializable] class BotMatchReply { public string match_id; }

        async Task SafeRemove(IMatchmakerTicket ticket)
        {
            try { await _socket.RemoveMatchmakerAsync(ticket); } catch (Exception) { /* vé đã hết hạn */ }
        }

        public async Task<List<LeaderboardEntry>> GetLeaderboardAsync(int limit)
        {
            var list = new List<LeaderboardEntry>();
            if (_session == null && !await ConnectAsync(_displayName)) return list;
            var res = await _client.ListLeaderboardRecordsAsync(_session, "rank_points", null, null, limit);
            // Tên trên bảng = TÊN TÀI KHOẢN (display name, bé đặt ở Hồ sơ) — không dùng username máy chủ tự sinh.
            // Bản ghi cũ lưu username → tra display name hiện tại của từng chủ bản ghi (đổi tên cũng cập nhật ngay).
            var names = new Dictionary<string, string>();
            try
            {
                var ids = new List<string>();
                foreach (var r in res.Records) if (!string.IsNullOrEmpty(r.OwnerId)) ids.Add(r.OwnerId);
                if (ids.Count > 0)
                {
                    var users = await _client.GetUsersAsync(_session, ids);
                    foreach (var u in users.Users)
                        if (!string.IsNullOrEmpty(u.DisplayName)) names[u.Id] = u.DisplayName;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Nakama] Không lấy được tên hiển thị: " + e.Message); }
            string myName = Account.AccountService.Instance?.Profile?.displayName;
            foreach (var r in res.Records)
            {
                bool me = r.OwnerId == _session.UserId;
                string name = me && !string.IsNullOrEmpty(myName) ? myName
                    : names.TryGetValue(r.OwnerId ?? "", out var dn) ? dn
                    : string.IsNullOrEmpty(r.Username) ? "?" : r.Username;
                list.Add(new LeaderboardEntry
                {
                    Rank = int.TryParse(r.Rank, out int rk) ? rk : 0,
                    Name = name,
                    Score = long.TryParse(r.Score, out long sc) ? sc : 0,
                    IsMe = me,
                });
            }
            return list;
        }

        [Serializable] class HistoryReply { public List<HistoryItem> items = new List<HistoryItem>(); }
        [Serializable] class HistoryItem { public double time; public string promptVi; public string result; public string opponent; public bool opponentIsBot; public int delta; public int rankAfter; }

        public async Task<List<HistoryEntry>> GetHistoryAsync()
        {
            var list = new List<HistoryEntry>();
            if (_session == null && !await ConnectAsync(_displayName)) return list;
            var rpc = await _client.RpcAsync(_session, "match_history", "{}");
            var reply = JsonUtility.FromJson<HistoryReply>(rpc.Payload);
            if (reply?.items == null) return list;
            foreach (var h in reply.items)
                list.Add(new HistoryEntry
                {
                    Time = DateTimeOffset.FromUnixTimeMilliseconds((long)h.time).LocalDateTime,
                    Prompt = h.promptVi, Result = h.result, Opponent = h.opponent, OpponentIsBot = h.opponentIsBot,
                    Delta = h.delta, RankAfter = h.rankAfter,
                });
            return list;
        }

        public async Task<float> PingAsync()
        {
            if (!IsConnected) return -1f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                await _socket.RpcAsync("ping", "{}");
                return (float)sw.Elapsed.TotalMilliseconds;
            }
            catch (Exception) { return -1f; }
        }

        public void Shutdown()
        {
            _shuttingDown = true;
            try { _socket?.CloseAsync(); } catch (Exception) { }
        }
    }
}
#endif
