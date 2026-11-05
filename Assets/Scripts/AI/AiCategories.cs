using System;
using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.AI
{
    /// <summary>Một đề / lớp của CNN (khớp ml/categories.json; thứ tự = thứ tự đầu ra của model).</summary>
    [Serializable]
    public class AiCategory
    {
        public string id;
        public string en;
        public string vi;
        public string emoji;
    }

    /// <summary>Danh sách đề đọc từ StreamingAssets/AI/categories.json.</summary>
    public static class AiCategories
    {
        [Serializable] class FileData { public List<AiCategory> categories = new List<AiCategory>(); }

        static List<AiCategory> _all;
        public static IReadOnlyList<AiCategory> All => _all ?? (IReadOnlyList<AiCategory>)Array.Empty<AiCategory>();
        public static bool Loaded => _all != null && _all.Count > 0;

        public static async Awaitable<bool> LoadAsync()
        {
            if (Loaded) return true;
            string json = await StreamingAssetsReader.ReadTextAsync("AI/categories.json");
            if (string.IsNullOrEmpty(json)) return false;
            _all = JsonUtility.FromJson<FileData>(json)?.categories;
            return Loaded;
        }

        public static int IndexOf(string id)
        {
            if (_all == null) return -1;
            for (int i = 0; i < _all.Count; i++) if (_all[i].id == id) return i;
            return -1;
        }

        public static AiCategory Get(string id)
        {
            int i = IndexOf(id);
            return i >= 0 ? _all[i] : null;
        }

        public static string Vi(string id) => Get(id)?.vi ?? id;

        public static AiCategory Random() => Loaded ? _all[UnityEngine.Random.Range(0, _all.Count)] : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all = null;
    }
}
