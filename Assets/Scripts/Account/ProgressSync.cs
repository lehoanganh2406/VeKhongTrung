using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using VeCuChiTay.Levels;
using VeCuChiTay.Online;
using VeCuChiTay.ThreeD;

namespace VeCuChiTay.Account
{
    public enum SyncStatus { Off, Pending, Syncing, Synced, Offline, Error }

    /// <summary>
    /// Đồng bộ tiến độ OFFLINE-FIRST: mọi thay đổi lưu cục bộ ngay (progress.json, collection.json); có phiên máy chủ thì
    /// gửi RPC progress_sync (sao từng màn, sticker, bộ sưu tập + nét bức mới) và áp bản gộp trả về.
    /// Kích hoạt: đăng nhập, dữ liệu đổi (gom 3 giây), app quay lại foreground, mỗi 60 giây khi còn việc / đang offline.
    /// Status hiển thị biểu tượng ở menu chính (SyncBadge).
    /// </summary>
    public class ProgressSync : MonoBehaviour
    {
        public static ProgressSync Instance { get; private set; }
        public SyncStatus Status { get; private set; } = SyncStatus.Off;
        public DateTime LastSynced { get; private set; }
        public event Action<SyncStatus> StatusChanged;

        const float Debounce = 3f, RetryEvery = 60f;
        AccountService _account;
        bool _dirty, _running, _applying;
        float _dirtyAt, _lastAttempt = -999f;

        public void Init(AccountService account)
        {
            Instance = this;
            _account = account;
            account.StateChanged += () => { if (account.SignedIn) MarkDirty(0f); else SetStatus(SyncStatus.Off); };
            ProgressData.Changed += () => MarkDirty(Debounce);
            CollectionStore.Changed += () => MarkDirty(Debounce);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnApplicationPause(bool paused) { if (!paused) MarkDirty(0f); }

        void MarkDirty(float delay)
        {
            if (_applying) return;   // thay đổi do chính bản gộp từ máy chủ → không cần gửi lại
            _dirty = true;
            _dirtyAt = Time.unscaledTime + delay;
            if (_account != null && _account.SignedIn && Status != SyncStatus.Syncing) SetStatus(SyncStatus.Pending);
        }

        void SetStatus(SyncStatus s)
        {
            if (Status == s) return;
            Status = s;
            StatusChanged?.Invoke(s);
        }

        void Update()
        {
            if (_account == null || !_account.SignedIn || _running) return;
            bool due = _dirty && Time.unscaledTime >= _dirtyAt;
            bool retry = (Status == SyncStatus.Offline || Status == SyncStatus.Error) && Time.unscaledTime - _lastAttempt > RetryEvery;
            if (due || retry) _ = SyncNowAsync();
        }

        /// <summary>Đồng bộ ngay (trả về true nếu thành công).</summary>
        public async Task<bool> SyncNowAsync()
        {
            if (_running || _account == null || !_account.SignedIn) return false;
            _running = true;
            _dirty = false;
            _lastAttempt = Time.unscaledTime;
            SetStatus(SyncStatus.Syncing);
            try
            {
                if (!_account.HasServerSession && !await _account.UpgradeOfflineGuestAsync()) { SetStatus(SyncStatus.Offline); return false; }
                var json = await _account.CallAsync("progress_sync", MiniJson.Serialize(BuildPayload()));
                _applying = true;
                try { Apply(MiniJson.ParseObject(json)); }
                finally { _applying = false; }
                LastSynced = DateTime.Now;
                SetStatus(_dirty ? SyncStatus.Pending : SyncStatus.Synced);
                return true;
            }
            catch (AccountException e) when (e.Status == 0 || e.Key == "NETWORK" || e.Key == "NOT_AVAILABLE") { SetStatus(SyncStatus.Offline); return false; }
            catch (Exception e)
            {
                Debug.LogWarning("[ProgressSync] " + e.Message);
                SetStatus(e is TimeoutException ? SyncStatus.Offline : SyncStatus.Error);
                return false;
            }
            finally { _running = false; }
        }

        /// <summary>Payload progress_sync từ dữ liệu cục bộ (public để test).</summary>
        public static Dictionary<string, object> BuildPayload()
        {
            var stars = new Dictionary<string, object>();
            foreach (var kv in ProgressData.StarsSnapshot()) stars[kv.Key] = kv.Value;
            var collection = new List<object>();
            var drawings = new Dictionary<string, object>();
            var known = new List<object>();
            foreach (var it in CollectionStore.Items)
            {
                collection.Add(new Dictionary<string, object>
                {
                    ["id"] = it.id, ["title"] = it.title ?? "", ["source"] = it.source ?? "", ["note"] = it.note ?? "",
                    ["createdAt"] = it.time, ["updatedAt"] = it.Updated, ["deleted"] = false,
                });
                known.Add(it.id);
                if (!CollectionStore.IsSynced(it.id)) drawings[it.id] = StrokesToJson(it.strokes);
            }
            foreach (var t in CollectionStore.Tombstones)
                collection.Add(new Dictionary<string, object> { ["id"] = t.id, ["updatedAt"] = t.time, ["createdAt"] = t.time, ["deleted"] = true });
            return new Dictionary<string, object>
            {
                ["version"] = ProgressData.SyncVersion, ["stars"] = stars, ["stickers"] = ProgressData.StickersSnapshot(),
                ["collection"] = collection, ["drawings"] = drawings, ["knownDrawingIds"] = known,
            };
        }

        static List<object> StrokesToJson(List<NetStroke> strokes)
        {
            var list = new List<object>();
            foreach (var s in strokes)
                list.Add(new Dictionary<string, object> { ["x"] = s.x, ["y"] = s.y });
            return list;
        }

        /// <summary>Áp phản hồi {progress, drawings} của máy chủ vào dữ liệu cục bộ.</summary>
        public static void Apply(Dictionary<string, object> resp)
        {
            var p = MiniJson.Obj(resp, "progress");
            if (p == null) return;
            var stars = new Dictionary<string, int>();
            var so = MiniJson.Obj(p, "stars");
            if (so != null) foreach (var kv in so) if (kv.Value is double d) stars[kv.Key] = (int)d;
            var stickers = new List<string>();
            var sa = MiniJson.Arr(p, "stickers");
            if (sa != null) foreach (var x in sa) if (x is string s) stickers.Add(s);
            ProgressData.ApplyServer(stars, stickers, MiniJson.Int(p, "version"));

            var metas = new List<(string, string, string, string, long, long, bool)>();
            var ca = MiniJson.Arr(p, "collection");
            if (ca != null)
                foreach (var o in ca)
                    if (o is Dictionary<string, object> m)
                        metas.Add((MiniJson.Str(m, "id"), MiniJson.Str(m, "title"), MiniJson.Str(m, "source"), MiniJson.Str(m, "note"),
                            MiniJson.Long(m, "createdAt"), MiniJson.Long(m, "updatedAt"), MiniJson.Bool(m, "deleted")));
            var drawings = new Dictionary<string, List<NetStroke>>();
            var dr = MiniJson.Obj(resp, "drawings");
            if (dr != null)
                foreach (var kv in dr)
                {
                    var strokes = new List<NetStroke>();
                    if (kv.Value is List<object> arr)
                        foreach (var so2 in arr)
                            if (so2 is Dictionary<string, object> sd)
                            {
                                var ns = new NetStroke();
                                foreach (var v in MiniJson.Arr(sd, "x") ?? new List<object>()) if (v is double dx) ns.x.Add((float)dx);
                                foreach (var v in MiniJson.Arr(sd, "y") ?? new List<object>()) if (v is double dy) ns.y.Add((float)dy);
                                strokes.Add(ns);
                            }
                    drawings[kv.Key] = strokes;
                }
            CollectionStore.ApplyServer(metas, drawings);
        }
    }
}
