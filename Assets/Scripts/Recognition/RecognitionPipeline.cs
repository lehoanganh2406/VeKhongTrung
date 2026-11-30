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
    ///  0) Nét được làm sạch trước (StrokeCleaner: nối nét đứt, bỏ chấm lạc, làm mượt, cắt móc, rút gọn).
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
        /// <summary>Làm sạch nét (StrokeCleaner) trước khi nhận dạng — tắt để so sánh trong test.</summary>
        public bool CleanInput = true;
        /// <summary>Nối các nét đứt (đầu mút gần nhau) thành một đường để nhận dạng hình học.</summary>
        public bool ChainGeometry = true;
        /// <summary>Chấp nhận $P dưới ngưỡng nếu bỏ xa ứng viên khác (xem GameConfig.PDollarAcceptLow).</summary>
        public bool AcceptByMargin = true;

        /// <summary>Thêm mẫu viết liền nét cho chữ/hình nhiều nét (đặt trước khi dựng — dùng ở constructor).</summary>
        public static bool JoinedTemplates = true;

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
            // Viết liền nét (không thả ngón giữa các nét — hay gặp khi vẽ bằng tay trước camera)
            if (JoinedTemplates && g.Strokes.Count > 1) _pdollar.AddTemplate(g.Id, Joined(g.Strokes));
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
            // Làm sạch nét vẽ tay (rung, móc đầu/cuối, đứt nét, chấm lạc) trước khi so khớp
            if (CleanInput) valid = StrokeCleaner.Clean(valid);

            // $P trên mọi template phù hợp (dùng cho bước 2 và để có danh sách top-3)
            var matches = _pdollar.Recognize(valid, id => KindAllowed(id, kind) && (extraFilter == null || extraFilter(id)), int.MaxValue);

            // 1) Một nét (hoặc nhiều nét ĐỨT nối được thành một đường liền) → nhận dạng hình học
            List<Vector2> single = valid.Count == 1 ? valid[0] : (ChainGeometry ? ChainStrokes(valid) : null);
            if (single != null && kind != RecognizeKind.Letters)
            {
                var geo = _geom.Recognize(single);
                r.Geometric = geo;
                string gid = GeometricId(geo.Type);
                if (geo.IsRecognized && geo.Confidence >= GameConfig.GeometricAccept && gid != null &&
                    (extraFilter == null || extraFilter(gid)) && !PDollarClearlyBetter(matches, gid, geo))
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
            if (best.Score < GameConfig.PDollarAccept && !(AcceptByMargin && ClearWinner(matches)))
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
        /// Điểm hơi thấp (≥ PDollarAcceptLow — nét vẽ tay nhiều nhiễu / nối liền các nét) nhưng ứng viên tốt nhất bỏ xa
        /// ứng viên KHÁC nhóm dễ nhầm ít nhất PDollarAcceptMargin → vẫn chấp nhận.
        /// </summary>
        static bool ClearWinner(List<PMatch> matches)
        {
            var best = matches[0];
            if (best.Score < GameConfig.PDollarAcceptLow) return false;
            foreach (var m in matches)
            {
                if (m.Label == best.Label || StrokeFont.AreConfusable(m.Label, best.Label)) continue;
                return best.Score - m.Score >= GameConfig.PDollarAcceptMargin;
            }
            return true;
        }

        /// <summary>
        /// NỐI NÉT ĐỨT: bắt đầu từ nét dài nhất, lần lượt nối nét có đầu mút gần đầu/cuối chuỗi nhất (được đảo chiều),
        /// khoảng hở &lt; GameConfig.ChainGapRatio · cạnh lớn nhất khung bao. Trả về null nếu không nối được TẤT CẢ thành một đường.
        /// (Hình vẽ bằng tay hay bị đứt do camera mất tay / thả ngón giữa chừng.)
        /// </summary>
        public static List<Vector2> ChainStrokes(IList<List<Vector2>> strokes)
        {
            if (strokes.Count < 2) return strokes.Count == 1 ? strokes[0] : null;
            Rect b = BoundsOf(strokes);
            float maxGap = GameConfig.ChainGapRatio * Mathf.Max(b.width, b.height);
            var rest = new List<List<Vector2>>();
            int longest = 0;
            for (int i = 0; i < strokes.Count; i++)
                if (StrokeMath.PathLength(strokes[i]) > StrokeMath.PathLength(strokes[longest])) longest = i;
            var chain = new List<Vector2>(strokes[longest]);
            for (int i = 0; i < strokes.Count; i++) if (i != longest) rest.Add(strokes[i]);
            while (rest.Count > 0)
            {
                int bi = -1; bool atEnd = true, reverse = false; float bd = maxGap;
                Vector2 head = chain[0], tail = chain[chain.Count - 1];
                for (int i = 0; i < rest.Count; i++)
                {
                    var s = rest[i];
                    Vector2 a = s[0], z = s[s.Count - 1];
                    float d;
                    if ((d = Vector2.Distance(tail, a)) < bd) { bd = d; bi = i; atEnd = true; reverse = false; }
                    if ((d = Vector2.Distance(tail, z)) < bd) { bd = d; bi = i; atEnd = true; reverse = true; }
                    if ((d = Vector2.Distance(head, z)) < bd) { bd = d; bi = i; atEnd = false; reverse = false; }
                    if ((d = Vector2.Distance(head, a)) < bd) { bd = d; bi = i; atEnd = false; reverse = true; }
                }
                if (bi < 0) return null;
                var seg = new List<Vector2>(rest[bi]);
                if (reverse) seg.Reverse();
                if (atEnd) chain.AddRange(seg); else chain.InsertRange(0, seg);
                rest.RemoveAt(bi);
            }
            return chain;
        }

        /// <summary>Nối các nét theo thứ tự viết thành MỘT nét (khi bé không thả ngón giữa các nét).</summary>
        public static List<List<Vector2>> Joined(IList<List<Vector2>> strokes)
        {
            var one = new List<Vector2>();
            foreach (var s in strokes) one.AddRange(s);
            return new List<List<Vector2>> { one };
        }

        /// <summary>
        /// Hình học chỉ biết các hình cơ bản: ngũ giác, lục giác bị coi là "tròn", hình thoi / giọt nước là "tứ giác"...
        /// Nếu $P tìm được một hình KHÁC có điểm cao hơn rõ rệt so với điểm $P của chính hình hình học → tin $P.
        /// </summary>
        static bool PDollarClearlyBetter(List<PMatch> matches, string geomId, ShapeResult geo = null)
        {
            if (matches.Count == 0 || matches[0].Label == geomId) return false;
            var best = matches[0];
            // Góc rõ + cạnh thẳng (bộ dò góc theo độ cong): chỉ cho $P thay bằng hình CÙNG số góc (hình thoi, bình hành…),
            // không bao giờ bằng hình tròn trịa (giọt nước, đám mây, nửa tròn, chữ o…) — lỗi "vẽ tam giác ra giọt nước".
            if (geo != null && geo.CornerPolygon && !PolygonAlternates.Contains(best.Label)) return false;
            if (best.Score < GameConfig.PDollarAccept) return false;
            float geomScore = 0f;
            foreach (var m in matches) if (m.Label == geomId) { geomScore = m.Score; break; }
            return best.Score >= geomScore + GameConfig.PDollarOverGeometricMargin;
        }

        /// <summary>Hình mở rộng có góc mà $P được phép thay cho tứ giác/tam giác của bộ dò góc.</summary>
        static readonly HashSet<string> PolygonAlternates = new HashSet<string> { "S:diamond", "S:parallelogram" };

        /// <summary>Khung bao nhiều nét (= StrokeMath.BoundsOf).</summary>
        public static Rect BoundsOf(IList<List<Vector2>> strokes) => StrokeMath.BoundsOf(strokes);

        /// <summary>Co đều nét chuẩn theo cạnh lớn nhất và đặt vào giữa khung bao đích (= StrokeMath.FitToBounds).</summary>
        public static List<List<Vector2>> FitToBounds(IList<List<Vector2>> strokes, Rect target) => StrokeMath.FitToBounds(strokes, target);
    }
}
