using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Account;
using VeCuChiTay.Levels;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Bộ avatar (trùng danh sách AVATARS của máy chủ): vẽ từ nét các màn chủ đề "Con vật" (animal_cat, animal_fish...).
    /// Mỗi avatar có màu nền riêng. Có thể thay bằng PNG: thêm icon tên "avatar_&lt;id&gt;" vào UITheme.asset.
    /// </summary>
    public static class AvatarIcons
    {
        public static readonly string[] Ids = { "cat", "fish", "chick", "rabbit", "turtle", "snail", "butterfly", "bird", "crab", "caterpillar" };
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["cat"] = "Mèo", ["fish"] = "Cá", ["chick"] = "Gà con", ["rabbit"] = "Thỏ", ["turtle"] = "Rùa", ["snail"] = "Ốc sên",
            ["butterfly"] = "Bướm", ["bird"] = "Chim", ["crab"] = "Cua", ["caterpillar"] = "Sâu",
        };

        public static string Name(string id) => id != null && Names.TryGetValue(id, out var n) ? n : "Mèo";

        public static Color ColorOf(string id)
        {
            int i = System.Array.IndexOf(Ids, id);
            var b = UITheme.Bright;
            return b[(i < 0 ? 0 : i) % b.Length];
        }

        /// <summary>Avatar đang dùng của hồ sơ: ảnh tự tải lên (AvatarPhoto, trên máy) nếu có, không thì con vật.</summary>
        public static Sprite Current(PlayerProfile p)
        {
            var photo = p != null ? AvatarPhoto.Get(p.userId) : null;
            return photo != null ? photo : Get(p != null ? p.avatar : "cat");
        }

        /// <summary>Màu nền vòng avatar: ảnh tải lên → trắng.</summary>
        public static Color CurrentColor(PlayerProfile p) =>
            p != null && AvatarPhoto.Has(p.userId) ? Color.white : ColorOf(p != null ? p.avatar : "cat");

        /// <summary>Avatar con vật dễ thương vẽ bằng code (AvatarArt, ảnh màu); dự phòng: hình từ nét màn "Con vật".</summary>
        public static Sprite Get(string id)
        {
            if (System.Array.IndexOf(Ids, id) < 0) id = "cat";
            var art = AvatarArt.Get(id);
            if (art != null) return art;
            foreach (var t in LevelRepository.Themes)
                foreach (var l in t.Levels)
                    if (l.Id == "animal_" + id) return IconFactory.FromStrokes("avatar_" + id, l.Strokes, 0.09f);
            return IconFactory.Get("user");
        }
    }
}
