using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VeCuChiTay.Levels
{
    /// <summary>
    /// Tiến độ người chơi (JSON tại persistentDataPath/progress.json): số sao cao nhất từng màn, sticker đã mở.
    /// Quy tắc mở màn: màn đầu mỗi chủ đề luôn mở; màn i mở khi màn i−1 đạt ≥ 1 sao.
    /// </summary>
    public static class ProgressData
    {
        [Serializable] class Entry { public string id; public int stars; }
        [Serializable] class FileData
        {
            public List<Entry> levels = new List<Entry>();
            public List<string> stickers = new List<string>();
            public int version;   // version máy chủ lần đồng bộ gần nhất (progress_sync)
        }

        static FileData _data;
        static Dictionary<string, int> _stars;
        public static event Action Changed;

        static string FilePath => Path.Combine(Application.persistentDataPath, "progress.json");

        static void Ensure()
        {
            if (_data != null) return;
            _data = new FileData();
            try
            {
                if (File.Exists(FilePath)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(FilePath)) ?? new FileData();
            }
            catch (Exception e) { Debug.LogWarning("[ProgressData] " + e.Message); }
            _stars = new Dictionary<string, int>();
            foreach (var e in _data.levels) if (e != null && e.id != null) _stars[e.id] = e.stars;
        }

        public static int GetStars(string levelId)
        {
            Ensure();
            return levelId != null && _stars.TryGetValue(levelId, out int s) ? s : 0;
        }

        /// <summary>Lưu nếu tốt hơn. Trả về true nếu là kỷ lục mới.</summary>
        public static bool SaveIfBetter(string levelId, int stars)
        {
            Ensure();
            if (stars <= GetStars(levelId)) return false;
            _stars[levelId] = stars;
            Save();
            return true;
        }

        public static bool IsUnlocked(LevelDefinition l)
        {
            if (l == null) return false;
            if (l.Index <= 0 || l.Theme == null) return true;
            return GetStars(l.Theme.Levels[l.Index - 1].Id) >= 1;
        }

        public static int ThemeStars(ThemeDefinition t)
        {
            int s = 0;
            foreach (var l in t.Levels) s += GetStars(l.Id);
            return s;
        }

        public static int TotalStars(IEnumerable<ThemeDefinition> themes)
        {
            int s = 0;
            foreach (var t in themes) s += ThemeStars(t);
            return s;
        }

        public static bool HasSticker(string id)
        {
            Ensure();
            return _data.stickers.Contains(id);
        }

        public static bool UnlockSticker(string id)
        {
            Ensure();
            if (_data.stickers.Contains(id)) return false;
            _data.stickers.Add(id);
            Save();
            return true;
        }

        // ------------------------------------------------------------------ đồng bộ máy chủ (Account/ProgressSync)

        public static int SyncVersion { get { Ensure(); return _data.version; } }

        public static Dictionary<string, int> StarsSnapshot()
        {
            Ensure();
            return new Dictionary<string, int>(_stars);
        }

        public static List<string> StickersSnapshot()
        {
            Ensure();
            return new List<string>(_data.stickers);
        }

        /// <summary>Áp bản đã gộp từ máy chủ (đã gồm cả dữ liệu cục bộ — sao max, sticker hợp).</summary>
        public static void ApplyServer(Dictionary<string, int> stars, List<string> stickers, int version)
        {
            Ensure();
            bool changed = false;
            foreach (var kv in stars)
                if (!_stars.TryGetValue(kv.Key, out int cur) || kv.Value > cur) { _stars[kv.Key] = kv.Value; changed = true; }
            foreach (var s in stickers)
                if (!_data.stickers.Contains(s)) { _data.stickers.Add(s); changed = true; }
            _data.version = version;
            if (changed) Save();
            else SaveQuiet();
        }

        static void SaveQuiet()
        {
            _data.levels.Clear();
            foreach (var kv in _stars) _data.levels.Add(new Entry { id = kv.Key, stars = kv.Value });
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data, true)); } catch (Exception) { }
        }

        public static void ResetAll()
        {
            _data = new FileData();
            _stars = new Dictionary<string, int>();
            Save();
        }

        static void Save()
        {
            _data.levels.Clear();
            foreach (var kv in _stars) _data.levels.Add(new Entry { id = kv.Key, stars = kv.Value });
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data, true)); }
            catch (Exception e) { Debug.LogWarning("[ProgressData] Không lưu được: " + e.Message); }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _data = null;
            _stars = null;
            Changed = null;
        }
    }
}
