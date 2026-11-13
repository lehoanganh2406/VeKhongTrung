using UnityEngine;
using VeCuChiTay.Account;

namespace VeCuChiTay.UI
{
    /// <summary>Câu + màu cho trạng thái đồng bộ (huy hiệu ở menu chính, dòng trong Hồ sơ).</summary>
    public static class SyncBadge
    {
        public static string Describe(SyncStatus s)
        {
            switch (s)
            {
                case SyncStatus.Synced: return "Đã đồng bộ";
                case SyncStatus.Syncing: return "Đang đồng bộ…";
                case SyncStatus.Pending: return "Chờ đồng bộ";
                case SyncStatus.Offline: return "Ngoại tuyến — lưu trên máy";
                case SyncStatus.Error: return "Lỗi đồng bộ, sẽ thử lại";
                default: return "Chưa đăng nhập";
            }
        }

        public static Color ColorOf(SyncStatus s)
        {
            switch (s)
            {
                case SyncStatus.Synced: return new Color(0.4f, 0.9f, 0.5f);
                case SyncStatus.Syncing: case SyncStatus.Pending: return new Color(0.45f, 0.75f, 1f);
                case SyncStatus.Offline: return new Color(1f, 0.8f, 0.3f);
                case SyncStatus.Error: return new Color(1f, 0.45f, 0.4f);
                default: return new Color(0.7f, 0.7f, 0.75f);
            }
        }
    }
}
