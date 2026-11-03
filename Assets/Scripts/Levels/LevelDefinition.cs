using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Levels
{
    public enum LevelType { Trace, FreeCheck }

    /// <summary>Màn chơi đã giải nét (tọa độ thiết kế) — dùng lúc chạy.</summary>
    public class LevelDefinition
    {
        public string Id;
        public string Name;
        public LevelType Type;
        public string TargetId;
        public int Difficulty;
        public string Hint;
        public int Index;                 // vị trí trong chủ đề
        public ThemeDefinition Theme;
        public readonly List<List<Vector2>> Strokes = new List<List<Vector2>>();
        public readonly List<string> StrokeHints = new List<string>();

        public Rect Bounds
        {
            get
            {
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
                foreach (var s in Strokes) foreach (var p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                if (min.x > max.x) return new Rect(0, 0, 1, 1);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        public LevelDefinition Next => Theme != null && Index + 1 < Theme.Levels.Count ? Theme.Levels[Index + 1] : null;
    }

    public class ThemeDefinition
    {
        public string Id;
        public string Name;
        public Color Color;
        public string Sticker;
        public int Order;
        public readonly List<List<Vector2>> IconStrokes = new List<List<Vector2>>();
        public readonly List<LevelDefinition> Levels = new List<LevelDefinition>();
    }
}
