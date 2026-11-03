using System;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Recognition;

namespace VeCuChiTay.Levels
{
    /// <summary>
    /// Nạp + kiểm tra + giải nét các chủ đề / màn chơi từ JSON trong Assets/Resources/Levels/.
    /// Màn lỗi bị bỏ qua (ghi cảnh báo), chủ đề sắp theo "order".
    /// </summary>
    public static class LevelRepository
    {
        static List<ThemeDefinition> _themes;
        public static readonly List<string> LastErrors = new List<string>();

        public static IReadOnlyList<ThemeDefinition> Themes
        {
            get
            {
                if (_themes == null) LoadFromResources();
                return _themes;
            }
        }

        public static LevelDefinition FindLevel(string id)
        {
            foreach (var t in Themes) foreach (var l in t.Levels) if (l.Id == id) return l;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _themes = null;

        public static void LoadFromResources()
        {
            var datas = new List<ThemeData>();
            foreach (var asset in Resources.LoadAll<TextAsset>("Levels"))
            {
                try
                {
                    var t = JsonUtility.FromJson<ThemeData>(asset.text);
                    if (t != null) datas.Add(t);
                }
                catch (Exception e)
                {
                    LastErrors.Add($"{asset.name}: JSON lỗi: {e.Message}");
                }
            }
            _themes = Build(datas, LastErrors);
            foreach (var e in LastErrors) Debug.LogWarning("[LevelRepository] " + e);
            int levels = 0;
            foreach (var t in _themes) levels += t.Levels.Count;
            Debug.Log($"[LevelRepository] Đã nạp {_themes.Count} chủ đề, {levels} màn.");
        }

        /// <summary>Kiểm tra và giải nét danh sách chủ đề (không dùng API native → unit test được).</summary>
        public static List<ThemeDefinition> Build(List<ThemeData> datas, List<string> errors)
        {
            var result = new List<ThemeDefinition>();
            var ids = new HashSet<string>();
            datas.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var td in datas)
            {
                if (string.IsNullOrEmpty(td.id) || string.IsNullOrEmpty(td.name))
                {
                    errors.Add("Chủ đề thiếu id hoặc tên");
                    continue;
                }
                var theme = new ThemeDefinition
                {
                    Id = td.id,
                    Name = td.name,
                    Order = td.order,
                    Sticker = td.sticker,
                    Color = ParseColor(td.color, errors, td.id),
                };
                if (td.levels != null)
                {
                    foreach (var ld in td.levels)
                    {
                        var lvl = BuildLevel(ld, theme, ids, errors);
                        if (lvl == null) continue;
                        lvl.Index = theme.Levels.Count;
                        theme.Levels.Add(lvl);
                    }
                }
                if (theme.Levels.Count == 0)
                {
                    errors.Add($"Chủ đề {td.id} không có màn hợp lệ");
                    continue;
                }
                theme.IconStrokes.AddRange(ResolveIcon(td.icon, theme));
                result.Add(theme);
            }
            return result;
        }

        static LevelDefinition BuildLevel(LevelData ld, ThemeDefinition theme, HashSet<string> ids, List<string> errors)
        {
            string where = $"{theme.Id}/{ld?.id}";
            if (ld == null || string.IsNullOrEmpty(ld.id)) { errors.Add($"{theme.Id}: màn thiếu id"); return null; }
            if (!ids.Add(ld.id)) { errors.Add($"{where}: trùng id"); return null; }
            if (string.IsNullOrEmpty(ld.name)) { errors.Add($"{where}: thiếu tên"); return null; }

            var lvl = new LevelDefinition
            {
                Id = ld.id,
                Name = ld.name,
                Theme = theme,
                Hint = ld.hint,
                Difficulty = Mathf.Clamp(ld.difficulty <= 0 ? 1 : ld.difficulty, 1, 3),
            };
            string type = string.IsNullOrEmpty(ld.type) ? "trace" : ld.type;
            if (type == "free")
            {
                lvl.Type = LevelType.FreeCheck;
                var g = StrokeFont.Get(ld.target);
                if (g == null) { errors.Add($"{where}: màn free cần target hợp lệ (ví dụ U:A)"); return null; }
                lvl.TargetId = g.Id;
                AddGlyph(lvl, g);    // nét chuẩn: dùng để "Xem mẫu" và vẽ lại sau khi đúng
                return lvl;
            }
            if (type != "trace") { errors.Add($"{where}: type phải là trace hoặc free"); return null; }
            lvl.Type = LevelType.Trace;

            if (!string.IsNullOrEmpty(ld.source))
            {
                var g = ResolveSource(ld.source);
                if (g == null) { errors.Add($"{where}: source không tồn tại: {ld.source}"); return null; }
                lvl.TargetId = g.Id;
                AddGlyph(lvl, g);
            }
            else if (ld.strokes != null)
            {
                for (int i = 0; i < ld.strokes.Length; i++)
                {
                    var pts = BuildStroke(ld.strokes[i], errors, $"{where} nét {i + 1}");
                    if (pts == null) return null;
                    lvl.Strokes.Add(pts);
                    lvl.StrokeHints.Add(string.IsNullOrEmpty(ld.strokes[i].hint) ? $"Nét {i + 1}" : ld.strokes[i].hint);
                }
            }
            if (lvl.Strokes.Count == 0) { errors.Add($"{where}: không có nét nào"); return null; }
            return lvl;
        }

        static void AddGlyph(LevelDefinition lvl, Glyph g)
        {
            for (int i = 0; i < g.Strokes.Count; i++)
            {
                lvl.Strokes.Add(new List<Vector2>(g.Strokes[i]));
                lvl.StrokeHints.Add($"Nét {i + 1}");
            }
        }

        /// <summary>"glyph:U:A" / "shape:S:star" → Glyph.</summary>
        public static Glyph ResolveSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return null;
            int c = source.IndexOf(':');
            if (c < 0) return null;
            string kind = source.Substring(0, c), id = source.Substring(c + 1);
            if (kind != "glyph" && kind != "shape") return null;
            return StrokeFont.Get(id);
        }

        static List<List<Vector2>> ResolveIcon(string icon, ThemeDefinition theme)
        {
            if (!string.IsNullOrEmpty(icon))
            {
                if (icon.StartsWith("level:"))
                {
                    string id = icon.Substring(6);
                    foreach (var l in theme.Levels) if (l.Id == id) return l.Strokes;
                }
                var g = ResolveSource(icon);
                if (g != null) return g.Strokes;
            }
            return theme.Levels[0].Strokes;
        }

        /// <summary>Ghép các đoạn (polyline / arc / bezier) thành một nét.</summary>
        public static List<Vector2> BuildStroke(StrokeData sd, List<string> errors, string where)
        {
            if (sd?.segments == null || sd.segments.Length == 0) { errors.Add($"{where}: không có đoạn"); return null; }
            var parts = new List<List<Vector2>>();
            foreach (var seg in sd.segments)
            {
                var pts = BuildSegment(seg);
                if (pts == null || pts.Count < 2) { errors.Add($"{where}: đoạn '{seg?.type}' không hợp lệ"); return null; }
                parts.Add(pts);
            }
            var stroke = StrokeFont.J(parts.ToArray());
            return stroke.Count >= 2 ? stroke : null;
        }

        static List<Vector2> BuildSegment(SegmentData s)
        {
            if (s == null) return null;
            switch (s.type)
            {
                case "polyline":
                case "line":
                    return s.points != null && s.points.Length >= 4 ? StrokeFont.L(s.points) : null;
                case "arc":
                case "circle":
                case "ellipse":
                {
                    float ry = s.ry > 0 ? s.ry : s.rx;
                    if (s.rx <= 0) return null;
                    float a0 = s.start, a1 = s.end;
                    if (s.type != "arc" && Mathf.Approximately(a0, a1)) { a0 = 90f; a1 = 450f; }
                    return StrokeFont.Arc(s.cx, s.cy, s.rx, ry, a0, a1);
                }
                case "bezier":
                    if (s.points == null) return null;
                    if (s.points.Length == 6)
                        return StrokeFont.Q(s.points[0], s.points[1], s.points[2], s.points[3], s.points[4], s.points[5], 16);
                    if (s.points.Length == 8) return Cubic(s.points, 20);
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>Bézier bậc 3: B(t) = (1−t)³P0 + 3(1−t)²tP1 + 3(1−t)t²P2 + t³P3.</summary>
        static List<Vector2> Cubic(float[] p, int n)
        {
            var r = new List<Vector2>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                float a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                r.Add(new Vector2(a * p[0] + b * p[2] + c * p[4] + d * p[6], a * p[1] + b * p[3] + c * p[5] + d * p[7]));
            }
            return r;
        }

        static Color ParseColor(string hex, List<string> errors, string where)
        {
            if (!string.IsNullOrEmpty(hex) && hex.Length == 7 && hex[0] == '#')
            {
                try
                {
                    int v = Convert.ToInt32(hex.Substring(1), 16);
                    return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
                }
                catch (FormatException) { }
            }
            errors.Add($"{where}: màu không hợp lệ '{hex}'");
            return new Color(0.3f, 0.6f, 1f);
        }
    }
}
