using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;

namespace VeCuChiTay.Play
{
    /// <summary>
    /// Sticker con vật: mở khóa theo TỔNG số sao (GameConfig.StickerThresholds).
    /// Hình sticker lấy từ nét các màn trong chủ đề "Con vật" (vẽ bằng code).
    /// </summary>
    public static class Stickers
    {
        public struct Sticker
        {
            public string Id;
            public string Name;
            public int Required;
            public List<List<Vector2>> Strokes;
        }

        public static List<Sticker> All()
        {
            var list = new List<Sticker>();
            ThemeDefinition animals = null;
            foreach (var t in LevelRepository.Themes) if (t.Id == "animals") animals = t;
            if (animals == null) return list;
            for (int i = 0; i < animals.Levels.Count && i < GameConfig.StickerThresholds.Length; i++)
            {
                var l = animals.Levels[i];
                list.Add(new Sticker { Id = l.Id, Name = l.Name, Required = GameConfig.StickerThresholds[i], Strokes = l.Strokes });
            }
            return list;
        }

        /// <summary>Đã có sticker (đã mở, hoặc tổng sao đủ mốc).</summary>
        public static bool IsUnlocked(Sticker s, int totalStars) => ProgressData.HasSticker(s.Id) || totalStars >= s.Required;

        /// <summary>Màu sticker thứ i (Sổ sticker, nhãn dán ở Tự do dùng chung).</summary>
        public static Color ColorOf(int i) => UI.KidPalette.Darker(UI.KidPalette.Bright[i % 6], 0.9f);

        /// <summary>Hình sticker (nét trắng, tô màu bằng Image/SpriteRenderer.color).</summary>
        public static Sprite SpriteOf(Sticker s) => UI.IconFactory.FromStrokes("sticker_" + s.Id, s.Strokes, 0.09f);

        /// <summary>Mở các sticker vừa đủ sao; trả về các sticker MỚI mở.</summary>
        public static List<Sticker> UnlockNew()
        {
            var fresh = new List<Sticker>();
            int stars = ProgressData.TotalStars(LevelRepository.Themes);
            foreach (var s in All())
                if (stars >= s.Required && ProgressData.UnlockSticker(s.Id)) fresh.Add(s);
            return fresh;
        }
    }
}
