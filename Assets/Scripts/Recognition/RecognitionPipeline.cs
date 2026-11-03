using System.Collections.Generic;
using System.Text;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Recognition
{
    /// <summary>Kết quả nhận dạng một nhóm nét.</summary>
    public class RecognitionResult
    {
        public bool IsRecognized;
        public string Id;            // "U:A", "S:star", ... (null nếu không nhận ra)
        public string Display;       // "Chữ A", "Ngôi sao", "Chưa nhận ra"
        public float Score;          // 0..1
        public string Method;        // "Hình học" hoặc "$P"
        /// <summary>Nét chuẩn (world) đã đặt vào đúng vị trí / kích thước khung bao của nét gốc.</summary>
        public List<List<Vector2>> Canonical = new List<List<Vector2>>();
        /// <summary>Tối đa 3 ứng viên tốt nhất.</summary>
        public readonly List<PMatch> Top = new List<PMatch>();
        public ShapeResult Geometric;

        public string TopText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Top.Count; i++)
            {
                if (i > 0) sb.Append("   ");
                sb.Append($"{i + 1}) {RecognitionPipeline.DisplayOf(Top[i].Label)} {Top[i].Score:0.00}");
            }
            return sb.ToString();
        }

        public override string ToString() => $"{Id ?? "-"} ({Score:0.00}, {Method}) [{TopText()}]";
    }

    /// <summary>
    /// Đường ống nhận dạng một NHÓM NÉT (một chữ / một hình có thể gồm nhiều nét):
    ///  1) Nhóm chỉ có 1 nét (và không chỉ nhận chữ) → ShapeRecognizer hình học
    ///     (thẳng, tròn, ellipse, tam giác, tứ giác, chữ nhật, vuông). Độ tin cậy đủ cao → dùng luôn.
    ///  2) Còn lại → PDollarRecognizer (đa nét, không phụ thuộc thứ tự/hướng nét) trên các template
    ///     từ StrokeFont + ShapeLibrary + mẫu người dùng đã dạy, lọc theo loại (Hình / Chữ / Cả hai).
    ///  3) Điểm thấp hơn ngưỡng → không nhận ra (giữ nét gốc).
    /// Nét chuẩn được co đều theo cạnh lớn nhất và đặt vào giữa khung bao của nét gốc.
    /// </summary>
    public class RecognitionPipeline
    {
        static RecognitionPipeline _shared;
        public static RecognitionPipeline Shared => _shared ?? (_shared = new RecognitionPipeline());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _shared = null;

        readonly ShapeRecognizer _geom = new ShapeRecognizer();
        readonly PDollarRecognizer _pdollar = new PDollarRecognizer();
        public PDollarRecognizer PDollar => _pdollar;

        public RecognitionPipeline(bool includeCustom = true)
        {
            foreach (var g in StrokeFont.All) AddBuiltIn(g);
            if (includeCustom)
            {
                LoadCustom();
                CustomTemplateStore.Changed += () => { _pdollar.RemoveCustomTemplates(); LoadCustom(); };
            }
        }

        /// <summary>
        /// Template có sẵn: nét chuẩn + các cách viết khác + biến thể co giãn ngang (chữ viết tay của trẻ
        /// thường to/nhỏ, béo/gầy khác nhau mà $P giữ tỉ lệ khung).
        /// </summary>
        void AddBuiltIn(Glyph g)
        {
            _pdollar.AddTemplate(g.Id, g.Strokes);
            foreach (var alt in g.Alternates) _pdollar.AddTemplate(g.Id, alt);
            if (!g.IsText) return;
            _pdollar.AddTemplate(g.Id, Transform(g.Strokes, 0.75f, 0f));
            _pdollar.AddTemplate(g.Id, Transform(g.Strokes, 1.3f, 0f));
            _pdollar.AddTemplate(g.Id, Transform(g.Strokes, 1f, 0.25f));   // viết nghiêng
        }

        void LoadCustom()
        {
            foreach (var (label, strokes) in CustomTemplateStore.All())
                if (StrokeFont.Get(label) != null) _pdollar.AddTemplate(label, strokes, true);
        }

        /// <summary>Co giãn ngang sx và nghiêng (shear) x += k·y.</summary>
        public static List<List<Vector2>> Transform(IList<List<Vector2>> strokes, float sx, float shear)
        {
            var r = new List<List<Vector2>>();
            foreach (var s in strokes)
            {
                var t = new List<Vector2>(s.Count);
                foreach (var p in s) t.Add(new Vector2(p.x * sx + shear * p.y, p.y));
                r.Add(t);
            }
            return r;
        }

        public static string DisplayOf(string id)
        {
            var g = StrokeFont.Get(id);
            return g != null ? g.Display : id;
        }

        static bool KindAllowed(string id, RecognizeKind kind)
        {
            var g = StrokeFont.Get(id);
            if (g == null) return false;
            switch (kind)
            {
                case RecognizeKind.Shapes: return !g.IsText;
                case RecognizeKind.Letters: return g.IsText;
                default: return true;
            }
        }

        /// <summary>Id hình trong ShapeLibrary tương ứng với kết quả hình học.</summary>
        public static string GeometricId(ShapeType t)
        {
            switch (t)
            {
                case ShapeType.Line: return "S:line";
                case ShapeType.Circle: return "S:circle";
                case ShapeType.Ellipse: return "S:ellipse";
                case ShapeType.Triangle: return "S:triangle";
                case ShapeType.Rectangle: return "S:rectangle";
                case ShapeType.Square: return "S:square";
                case ShapeType.Quadrilateral: return "S:quad";
                default: return null;
            }
        }

        public RecognitionResult Recognize(IList<List<Vector2>> strokes, RecognizeKind kind, System.Func<string, bool> extraFilter = null)
        {
            var r = new RecognitionResult { Display = "Chưa nhận ra" };
            var valid = new List<List<Vector2>>();
            float total = 0f;
            foreach (var s in strokes)
            {
                if (s == null || s.Count == 0) continue;
                valid.Add(s);
                total += StrokeMath.PathLength(s);
            }
            if (valid.Count == 0 || total < 1e-3f) return r;

            // $P trên mọi template phù hợp (dùng cho bước 2 và để có danh sách top-3)
            var matches = _pdollar.Recognize(valid, id => KindAllowed(id, kind) && (extraFilter == null || extraFilter(id)), int.MaxValue);

            // 1) Một nét → nhận dạng hình học
            if (valid.Count == 1 && kind != RecognizeKind.Letters)
            {
                var geo = _geom.Recognize(valid[0]);
                r.Geometric = geo;
                string gid = GeometricId(geo.Type);
                if (geo.IsRecognized && geo.Confidence >= GameConfig.GeometricAccept && gid != null &&
                    (extraFilter == null || extraFilter(gid)) && !PDollarClearlyBetter(matches, gid))
                {
                    r.IsRecognized = true;
                    r.Id = gid;
                    r.Display = geo.DisplayName;
                    r.Score = geo.Confidence;
                    r.Method = "Hình học";
                    r.Canonical.Add(geo.CleanPoints);
                    r.Top.Add(new PMatch { Label = gid, Score = geo.Confidence });
                }
            }

            foreach (var m in matches)
            {
                if (r.Top.Count >= 3) break;
                if (r.Top.Exists(t => t.Label == m.Label)) continue;
                r.Top.Add(m);
            }
            if (r.IsRecognized || matches.Count == 0) return r;

            var best = matches[0];
            if (best.Score < GameConfig.PDollarAccept)
            {
                r.Score = best.Score;
                return r;   // 3) chưa nhận ra
            }
            var glyph = StrokeFont.Get(best.Label);
            r.IsRecognized = true;
            r.Id = best.Label;
            r.Display = glyph.Display;
            r.Score = best.Score;
            r.Method = "$P";
            r.Canonical = FitToBounds(glyph.Strokes, BoundsOf(valid));
            return r;
        }

        /// <summary>
        /// Hình học chỉ biết các hình cơ bản: ngũ giác, lục giác bị coi là "tròn", hình thoi / giọt nước là "tứ giác"...
        /// Nếu $P tìm được một hình KHÁC có điểm cao hơn rõ rệt so với điểm $P của chính hình hình học → tin $P.
        /// </summary>
        static bool PDollarClearlyBetter(List<PMatch> matches, string geomId)
        {
            if (matches.Count == 0 || matches[0].Label == geomId) return false;
            var best = matches[0];
            if (best.Score < GameConfig.PDollarAccept) return false;
            float geomScore = 0f;
            foreach (var m in matches) if (m.Label == geomId) { geomScore = m.Score; break; }
            return best.Score >= geomScore + GameConfig.PDollarOverGeometricMargin;
        }

        public static Rect BoundsOf(IList<List<Vector2>> strokes)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (var s in strokes) foreach (var p in s) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Co đều nét chuẩn theo cạnh lớn nhất và đặt vào giữa khung bao đích.</summary>
        public static List<List<Vector2>> FitToBounds(IList<List<Vector2>> strokes, Rect target)
        {
            Rect src = BoundsOf(strokes);
            float s = Mathf.Max(target.width, target.height) / Mathf.Max(1e-4f, Mathf.Max(src.width, src.height));
            var r = new List<List<Vector2>>();
            foreach (var st in strokes)
            {
                var t = new List<Vector2>(st.Count);
                foreach (var p in st) t.Add((p - src.center) * s + target.center);
                r.Add(t);
            }
            return r;
        }
    }
}
