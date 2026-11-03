using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Levels;

namespace VeCuChiTay.Tests
{
    public class LevelRepositoryTests
    {
        static ThemeData MakeTheme(params LevelData[] levels) =>
            new ThemeData { id = "t", name = "Test", color = "#FF0000", order = 1, levels = levels };

        static SegmentData Poly(params float[] p) => new SegmentData { type = "polyline", points = p };

        [Test]
        public void GlyphSource_IsResolved()
        {
            var errors = new List<string>();
            var themes = LevelRepository.Build(new List<ThemeData> { MakeTheme(
                new LevelData { id = "a", name = "A", source = "glyph:U:A" },
                new LevelData { id = "s", name = "Sao", source = "shape:S:star" }) }, errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.AreEqual(3, themes[0].Levels[0].Strokes.Count, "Chữ A có 3 nét");
            Assert.AreEqual(1, themes[0].Levels[1].Index);
            Assert.AreEqual(themes[0].Levels[1], themes[0].Levels[0].Next);
            Assert.AreEqual(Color.red, themes[0].Color);
        }

        [Test]
        public void ExplicitStrokes_AreJoined()
        {
            var errors = new List<string>();
            var lvl = new LevelData
            {
                id = "x", name = "X",
                strokes = new[]
                {
                    new StrokeData { hint = "Vẽ thân", segments = new[] { Poly(0, 0, 1, 0), Poly(1, 0, 1, 1) } },
                    new StrokeData { segments = new[] { new SegmentData { type = "arc", cx = 0, cy = 0, rx = 1, start = 90, end = 450 } } },
                    new StrokeData { segments = new[] { new SegmentData { type = "bezier", points = new float[] { 0, 0, 1, 2, 2, 0 } } } },
                },
            };
            var t = LevelRepository.Build(new List<ThemeData> { MakeTheme(lvl) }, errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            var l = t[0].Levels[0];
            Assert.AreEqual(3, l.Strokes.Count);
            Assert.AreEqual(3, l.Strokes[0].Count, "Điểm nối trùng bị bỏ");
            Assert.AreEqual("Vẽ thân", l.StrokeHints[0]);
            Assert.AreEqual("Nét 2", l.StrokeHints[1]);
        }

        [Test]
        public void InvalidLevels_AreSkippedWithErrors()
        {
            var errors = new List<string>();
            var t = LevelRepository.Build(new List<ThemeData> { MakeTheme(
                new LevelData { id = "ok", name = "OK", source = "glyph:D:5" },
                new LevelData { id = "ok", name = "Trùng id", source = "glyph:D:6" },
                new LevelData { id = "bad", name = "Sai nguồn", source = "glyph:U:@" },
                new LevelData { id = "free", name = "Tự viết", type = "free", target = "nope" },
                new LevelData { id = "empty", name = "Rỗng" }) }, errors);
            Assert.AreEqual(1, t[0].Levels.Count);
            Assert.AreEqual(4, errors.Count, string.Join("\n", errors));
        }

        [Test]
        public void FreeLevel_HasTargetAndReferenceStrokes()
        {
            var errors = new List<string>();
            var t = LevelRepository.Build(new List<ThemeData> { MakeTheme(
                new LevelData { id = "f", name = "Tự viết ă", type = "free", target = "L:ă" }) }, errors);
            var l = t[0].Levels[0];
            Assert.AreEqual(LevelType.FreeCheck, l.Type);
            Assert.AreEqual("L:ă", l.TargetId);
            Assert.AreEqual(3, l.Strokes.Count);
        }

        /// <summary>Đọc các file JSON thật trong Assets/Resources/Levels (cần JsonUtility → chỉ chạy trong Unity).</summary>
        [Test, Category("UnityOnly")]
        public void ShippedLevelFiles_AreValid()
        {
            var datas = new List<ThemeData>();
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Resources", "Levels"), "*.json"))
                datas.Add(JsonUtility.FromJson<ThemeData>(File.ReadAllText(f)));
            var errors = new List<string>();
            var themes = LevelRepository.Build(datas, errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.AreEqual(6, themes.Count);
            int[] minLevels = { 26, 29, 10, 10, 10, 10 };
            for (int i = 0; i < themes.Count; i++) Assert.GreaterOrEqual(themes[i].Levels.Count, minLevels[i], themes[i].Name);
        }
    }
}
