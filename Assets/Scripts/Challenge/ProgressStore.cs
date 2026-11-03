using UnityEngine;

namespace VeCuChiTay.Challenge
{
    /// <summary>Lưu số sao cao nhất từng màn bằng PlayerPrefs. Màn i mở khi màn i-1 đạt ≥ 1 sao.</summary>
    public static class ProgressStore
    {
        const string Prefix = "VeCuChiTay.Stars.";

        public static int GetStars(int level) => PlayerPrefs.GetInt(Prefix + level, 0);

        /// <summary>Lưu nếu tốt hơn kết quả cũ. Trả về true nếu là kỷ lục mới.</summary>
        public static bool SaveIfBetter(int level, int stars)
        {
            if (stars <= GetStars(level)) return false;
            PlayerPrefs.SetInt(Prefix + level, stars);
            PlayerPrefs.Save();
            return true;
        }

        public static bool IsUnlocked(int level) => level <= 0 || GetStars(level - 1) >= 1;

        public static void ResetAll(int levelCount)
        {
            for (int i = 0; i < levelCount; i++) PlayerPrefs.DeleteKey(Prefix + i);
            PlayerPrefs.Save();
        }
    }
}
