using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VeCuChiTay.Online;

namespace VeCuChiTay.ThreeD
{
    /// <summary>Một bức vẽ trong Bộ sưu tập (tọa độ StrokeSpace 0..1000, y xuống).</summary>
    [Serializable]
    public class CollectionItem
    {
        public string id;
        public string title;      // "Con mèo"
        public string source;     // duel | ai_guess | free | kid
        public string note;       // "Thắng Bông — AI nhận ra lúc 4.2s"
        public long time;
        public long updated;      // lần sửa gần nhất (đồng bộ: bản mới hơn thắng); 0 = time
        public List<NetStroke> strokes = new List<NetStroke>();
        public long Updated => updated > 0 ? updated : time;
    }

    /// <summary>Bia mộ: bức đã xóa (để đồng bộ xóa sang máy khác).</summary>
    [Serializable] public class CollectionTombstone { public string id; public long time; }

    /// <summary>
    /// Bộ sưu tập bức vẽ của bé (persistentDataPath/collection.json, tối đa MaxItems, mới nhất trước).
    /// Thêm tự động: bức vẽ trong trận Thách đấu, AI đoán đúng; thêm tay: nút Lưu ảnh ở chế độ Tự do.
    /// </summary>
    public static class CollectionStore
    {
        public const int MaxItems = 100;
        [Serializable] class FileData
        {
            public List<CollectionItem> items = new List<CollectionItem>();
            public List<CollectionTombstone> deleted = new List<CollectionTombstone>();
            public List<string> synced = new List<string>();   // id đã có nét trên máy chủ
        }
        static FileData _data;
        public static event Action Changed;

        static string FilePath => Path.Combine(Application.persistentDataPath, "collection.json");

        public static IReadOnlyList<CollectionItem> Items { get { Ensure(); return _data.items; } }

        static void Ensure()
        {
            if (_data != null) return;
            _data = new FileData();
            try { if (File.Exists(FilePath)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(FilePath)) ?? new FileData(); }
            catch (Exception e) { Debug.LogWarning("[Collection] " + e.Message); }
        }

        /// <summary>Thêm bức vẽ (nét StrokeSpace, có thể không có t).</summary>
        public static CollectionItem Add(string title, string source, string note, List<List<Vector2>> strokes)
        {
            if (strokes == null || strokes.Count == 0) return null;
            Ensure();
            var item = new CollectionItem { id = Guid.NewGuid().ToString("N"), title = title, source = source, note = note, time = DateTimeOffset.Now.ToUnixTimeMilliseconds() };
            foreach (var s in strokes)
            {
                if (s.Count == 0) continue;
                var ns = new NetStroke();
                foreach (var p in s) { ns.x.Add(Mathf.Round(p.x)); ns.y.Add(Mathf.Round(p.y)); }
                item.strokes.Add(ns);
            }
            _data.items.Insert(0, item);
            if (_data.items.Count > MaxItems) _data.items.RemoveRange(MaxItems, _data.items.Count - MaxItems);
            Save();
            return item;
        }

        public static void Remove(string id)
        {
            Ensure();
            _data.items.RemoveAll(i => i.id == id);
            _data.deleted.RemoveAll(t => t.id == id);
            _data.deleted.Add(new CollectionTombstone { id = id, time = DateTimeOffset.Now.ToUnixTimeMilliseconds() });
            Save();
        }

        // ------------------------------------------------------------------ đồng bộ máy chủ (Account/ProgressSync)

        public static IReadOnlyList<CollectionTombstone> Tombstones { get { Ensure(); return _data.deleted; } }
        public static bool IsSynced(string id) { Ensure(); return _data.synced.Contains(id); }

        /// <summary>
        /// Áp bản gộp từ máy chủ: metas (id, title, source, note, createdAt, updatedAt, deleted) + nét các bức chưa có.
        /// Bức bị xóa ở máy khác (bia mộ mới hơn) → xóa ở đây; bức mới → thêm.
        /// </summary>
        public static void ApplyServer(List<(string id, string title, string source, string note, long created, long updated, bool deleted)> metas,
            Dictionary<string, List<NetStroke>> drawings)
        {
            Ensure();
            bool changed = false;
            foreach (var m in metas)
            {
                var local = _data.items.Find(i => i.id == m.id);
                if (m.deleted)
                {
                    if (local != null && local.Updated <= m.updated) { _data.items.Remove(local); changed = true; }
                    _data.deleted.RemoveAll(t => t.id == m.id);
                    _data.synced.Remove(m.id);
                    continue;
                }
                if (local != null)
                {
                    if (m.updated > local.Updated) { local.title = m.title; local.note = m.note; local.updated = m.updated; changed = true; }
                    if (!_data.synced.Contains(m.id)) _data.synced.Add(m.id);
                }
                else if (drawings != null && drawings.TryGetValue(m.id, out var strokes))
                {
                    _data.items.Add(new CollectionItem { id = m.id, title = m.title, source = m.source, note = m.note, time = m.created, updated = m.updated, strokes = strokes });
                    if (!_data.synced.Contains(m.id)) _data.synced.Add(m.id);
                    changed = true;
                }
            }
            _data.items.Sort((a, b) => b.time.CompareTo(a.time));
            if (_data.items.Count > MaxItems) _data.items.RemoveRange(MaxItems, _data.items.Count - MaxItems);
            if (changed) Save();
            else { try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data)); } catch (Exception) { } }
        }

        /// <summary>Đăng xuất / đổi tài khoản / xóa tài khoản: xóa bộ sưu tập cục bộ.</summary>
        public static void ClearLocal()
        {
            _data = new FileData();
            Save();
        }

        static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data)); }
            catch (Exception e) { Debug.LogWarning("[Collection] Không lưu được: " + e.Message); }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _data = null; Changed = null; }
    }
}
