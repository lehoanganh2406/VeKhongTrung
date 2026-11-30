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

        public Rect Bounds => VeCuChiTay.Shapes.StrokeMath.BoundsOf(Strokes, new Rect(0, 0, 1, 1));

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
