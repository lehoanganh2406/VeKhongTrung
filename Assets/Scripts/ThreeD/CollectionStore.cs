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
        public List<NetStroke> strokes = new List<NetStroke>();
    }

    /// <summary>
    /// Bộ sưu tập bức vẽ của bé (persistentDataPath/collection.json, tối đa MaxItems, mới nhất trước).
    /// Thêm tự động: bức vẽ trong trận Thách đấu, AI đoán đúng; thêm tay: nút Lưu ảnh ở chế độ Tự do.
    /// </summary>
    public static class CollectionStore
    {
        public const int MaxItems = 100;
        [Serializable] class FileData { public List<CollectionItem> items = new List<CollectionItem>(); }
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
