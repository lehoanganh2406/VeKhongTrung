using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace VeCuChiTay.Online
{
    /// <summary>
    /// Một trận Thách đấu đang diễn ra (online qua Nakama hoặc offline với BOT trên máy).
    /// Mọi sự kiện được gọi trên main thread.
    /// </summary>
    public interface IDuelSession
    {
        string MyUserId { get; }
        bool IsOffline { get; }
        event Action<DuelStateMsg> StateChanged;
        /// <summary>(userId, chỉ số nét, điểm x,y — StrokeSpace)</summary>
        event Action<string, int, List<Vector2>> OpponentPoints;
        event Action<string> OpponentCleared;
        event Action<DuelResultMsg> ResultReceived;
        event Action<string> Disconnected;

        /// <summary>Gửi lô điểm: p = [x, y, t, ...].</summary>
        void SendPoints(int strokeIndex, List<float> p);
        void SendClear();
        void Leave();
        /// <summary>Gọi mỗi frame (phiên offline dùng để chạy đồng hồ, bot).</summary>
        void Tick(float deltaTime);
    }

    public class LeaderboardEntry { public int Rank; public string Name; public long Score; public bool IsMe; }

    public class HistoryEntry
    {
        public DateTime Time;
        public string Prompt;
        public string Result;      // win | lose | draw
        public string Opponent;
        public bool OpponentIsBot;
        public int Delta;
        public int RankAfter;
    }

    /// <summary>Dịch vụ mạng (Nakama). Không có SDK → null, game dùng bot offline.</summary>
    public interface INetworkService
    {
        bool IsConnected { get; }
        string UserId { get; }
        string Status { get; }
        Task<bool> ConnectAsync(string displayName);
        /// <summary>
        /// Tìm người chơi trong humanWaitSeconds; hết giờ → hủy vé và tạo trận với BOT (find_bot_match).
        /// progress(t) báo số giây đã chờ. Trả về null nếu thất bại / bị hủy.
        /// </summary>
        Task<IDuelSession> FindMatchAsync(float humanWaitSeconds, string botDifficulty, Action<float> progress, Func<bool> cancelled);
        Task<List<LeaderboardEntry>> GetLeaderboardAsync(int limit);
        Task<List<HistoryEntry>> GetHistoryAsync();
        /// <summary>Độ trễ khứ hồi (ms) qua RPC ping; -1 nếu lỗi.</summary>
        Task<float> PingAsync();
        void Shutdown();
    }

    /// <summary>Điểm nối: assembly VeCuChiTay.Online (khi có Nakama SDK) đăng ký Factory lúc khởi động.</summary>
    public static class NetworkServiceFactory
    {
        public static Func<INetworkService> Factory;
        public static INetworkService Create() => Factory?.Invoke();
    }
}
