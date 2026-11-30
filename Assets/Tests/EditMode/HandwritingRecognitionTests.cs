using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Kiểm thử nhận dạng chữ viết tay / hình bằng $P với dữ liệu nhiễu sinh từ StrokeFont:
    /// xoay nhẹ (±10°), co giãn từng trục (0.85–1.15), rung tay (nhiễu + lắc lư), đổi thứ tự nét,
    /// đảo hướng ngẫu nhiên một số nét. In bảng độ chính xác theo từng ký tự (cửa sổ Test Runner / Console).
    /// Các ký tự thuộc cùng nhóm dễ nhầm (O/o/0, C/c, ...) được coi là tương đương.
    /// </summary>
    public class HandwritingRecognitionTests
    {
        const int SamplesPerGlyph = 12;
        static RecognitionPipeline _pipe;
        static RecognitionPipeline Pipe => _pipe ?? (_pipe = new RecognitionPipeline(includeCustom: false));

        /// <summary>Sinh một mẫu "viết tay" từ nét chuẩn.</summary>
        public static List<List<Vector2>> Noisy(Glyph g, int seed, float scale = 5f)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            float angle = (R() * 2f - 1f) * 10f * Mathf.Deg2Rad;
            float sx = 0.85f + R() * 0.3f, sy = 0.85f + R() * 0.3f;
            float jitter = 0.022f * scale, wobble = 0.018f * scale;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            var strokes = new List<List<Vector2>>();
            foreach (var st in g.Strokes)
            {
                // Lấy mẫu dày như điểm cảm biến (~0.05 đơn vị), thêm rung
                float len = StrokeMath.PathLength(st) * scale;
                int n = Mathf.Max(2, Mathf.CeilToInt(len / 0.05f));
                var dense = StrokeMath.Resample(st, n);
                float ph = R() * 6.28f;
                var outS = new List<Vector2>(n);
                for (int i = 0; i < dense.Count; i++)
                {
                    Vector2 p = new Vector2(dense[i].x * sx, dense[i].y * sy) * scale;
                    p = new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
                    float t = i / (float)Mathf.Max(1, dense.Count - 1);
                    p += new Vector2(Mathf.Sin(t * 7f + ph), Mathf.Cos(t * 5f + ph)) * wobble;
                    p += new Vector2(R() * 2f - 1f, R() * 2f - 1f) * jitter;
                    outS.Add(p);
                }
                if (R() < 0.3f) outS.Reverse();
                strokes.Add(outS);
            }
            // Đổi thứ tự nét
            for (int i = strokes.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                var tmp = strokes[i]; strokes[i] = strokes[j]; strokes[j] = tmp;
            }
            return strokes;
        }

        /// <summary>
        /// Mẫu "vẽ bằng bàn tay trên không": như Noisy + móc đầu/cuối nét (lúc chụm/thả ngón, 4–8% khung),
        /// đứt nét (camera mất tay) và chấm lạc — giống ml/quickdraw_ml/handnoise.py.
        /// </summary>
        public static List<List<Vector2>> HandNoisy(Glyph g, int seed, float scale = 5f)
        {
            var strokes = Noisy(g, seed, scale);
            var rnd = new System.Random(seed * 31 + 7);
            float R() => (float)rnd.NextDouble();
            Rect b = RecognitionPipeline.BoundsOf(strokes);
            float size = Mathf.Max(b.width, b.height);
            List<Vector2> Hook(Vector2 p)
            {
                float a = R() * 6.2832f, len = size * (0.04f + 0.04f * R());
                var h = new List<Vector2>();
                for (int j = 3; j >= 1; j--) h.Add(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len * j / 3f);
                return h;
            }
            var outp = new List<List<Vector2>>();
            foreach (var st in strokes)
            {
                var t = new List<Vector2>(st);
                if (t.Count > 1 && R() < 0.5f) t.InsertRange(0, Hook(t[0]));
                if (t.Count > 1 && R() < 0.5f) { var h = Hook(t[t.Count - 1]); h.Reverse(); t.AddRange(h); }
                if (t.Count > 12 && R() < 0.2f)
                {
                    int c = 4 + rnd.Next(t.Count - 9);
                    outp.Add(t.GetRange(0, c));
                    t = t.GetRange(c + 1, t.Count - c - 1);
                }
                outp.Add(t);
            }
            if (R() < 0.15f)
            {
                var d = new Vector2(b.xMin + R() * b.width, b.yMin + R() * b.height);
                outp.Add(new List<Vector2> { d, d + new Vector2(size * 0.005f, 0f) });
            }
            return outp;
        }

    // Nét đứt: mỗi nét bị cắt 1–2 chỗ, bỏ khoảng hở 3–8% khung; nét kín không khép (thiếu 5–12% cuối)
    public static List<List<Vector2>> Gapped(Glyph g, int seed)
    {
        var src = Noisy(g, seed);
        var rnd = new System.Random(seed * 13 + 5);
        var b = RecognitionPipeline.BoundsOf(src); float size = Mathf.Max(b.width, b.height);
        var outp = new List<List<Vector2>>();
        foreach (var st in src)
        {
            var t = new List<Vector2>(st);
            bool closed = Vector2.Distance(t[0], t[t.Count - 1]) < 0.1f * size;
            if (closed) { int cut = (int)(t.Count * (0.05 + 0.07 * rnd.NextDouble())); t = t.GetRange(0, t.Count - cut); }
            int pieces = t.Count > 30 ? 1 + rnd.Next(2) : 0;
            for (int k = 0; k < pieces && t.Count > 20; k++)
            {
                int c = 8 + rnd.Next(t.Count - 16);
                // bỏ các điểm trong khoảng hở
                float gap = size * (0.03f + 0.05f * (float)rnd.NextDouble());
                int e = c; float acc = 0; while (e + 1 < t.Count && acc < gap) { acc += Vector2.Distance(t[e], t[e + 1]); e++; }
                outp.Add(t.GetRange(0, c));
                t = t.GetRange(e, t.Count - e);
            }
            outp.Add(t);
        }
        return outp;
    }
    // Không thả ngón giữa các nét: các nét nối liền thành 1 nét (theo thứ tự đã xáo)
    public static List<List<Vector2>> Connected(Glyph g, int seed)
    {
        var src = Noisy(g, seed);
        var one = new List<Vector2>();
        foreach (var st in src) one.AddRange(st);
        return new List<List<Vector2>> { one };
    }

        static RecognitionPipeline _rawPipe;
        static RecognitionPipeline RawPipe => _rawPipe ?? (_rawPipe = new RecognitionPipeline(includeCustom: false) { CleanInput = false });

        /// <summary>Hash xác định (string.GetHashCode có thể khác nhau giữa các lần chạy).</summary>
        static int StableHash(string s)
        {
            int h = 17;
            foreach (char ch in s) h = h * 31 + ch;
            return h & 0x7fffffff;
        }

        static (float acc, string table) Evaluate(Func<Glyph, bool> which, RecognizeKind kind,
            RecognitionPipeline pipe = null, Func<Glyph, int, List<List<Vector2>>> gen = null)
        {
            pipe = pipe ?? Pipe;
            gen = gen ?? ((g, seed) => Noisy(g, seed));
            var sb = new StringBuilder();
            int total = 0, correct = 0;
            var line = new StringBuilder();
            int col = 0;
            foreach (var g in StrokeFont.All)
            {
                if (!which(g)) continue;
                int ok = 0;
                var wrong = new Dictionary<string, int>();
                for (int k = 0; k < SamplesPerGlyph; k++)
                {
                    var r = pipe.Recognize(gen(g, 1000 + k * 7919 + StableHash(g.Id) % 997), kind);
                    if (r.IsRecognized && StrokeFont.AreConfusable(r.Id, g.Id)) ok++;
                    else
                    {
                        string key = r.Id ?? "?";
                        wrong.TryGetValue(key, out int w);
                        wrong[key] = w + 1;
                    }
                }
                total += SamplesPerGlyph;
                correct += ok;
                string cell = $"{g.Symbol,-4}{100f * ok / SamplesPerGlyph,4:0}%";
                if (ok < SamplesPerGlyph)
                {
                    string worst = "";
                    int wc = 0;
                    foreach (var kv in wrong) if (kv.Value > wc) { wc = kv.Value; worst = kv.Key; }
                    cell += $"({worst})";
                }
                line.Append(cell.PadRight(22));
                if (++col % 6 == 0) { sb.AppendLine(line.ToString()); line.Clear(); }
            }
            if (line.Length > 0) sb.AppendLine(line.ToString());
            float acc = total > 0 ? correct / (float)total : 0f;
            sb.AppendLine($"Tổng: {correct}/{total} = {100f * acc:0.0}%");
            return (acc, sb.ToString());
        }

        [Test]
        public void Uppercase_Accuracy()
        {
            var (acc, table) = Evaluate(g => g.Kind == GlyphKind.Upper, RecognizeKind.Letters);
            Console.WriteLine("=== Chữ in hoa ===\n" + table);
            Assert.GreaterOrEqual(acc, 0.9f, table);
        }

        [Test]
        public void Lowercase_And_Vietnamese_Accuracy()
        {
            var (acc, table) = Evaluate(g => g.Kind == GlyphKind.Lower, RecognizeKind.Letters);
            Console.WriteLine("=== Chữ thường + tiếng Việt ===\n" + table);
            Assert.GreaterOrEqual(acc, 0.85f, table);
        }

        [Test]
        public void Digits_Accuracy()
        {
            var (acc, table) = Evaluate(g => g.Kind == GlyphKind.Digit, RecognizeKind.Letters);
            Console.WriteLine("=== Chữ số ===\n" + table);
            Assert.GreaterOrEqual(acc, 0.9f, table);
        }

        [Test]
        public void Shapes_Accuracy()
        {
            var (acc, table) = Evaluate(g => g.Kind == GlyphKind.Shape, RecognizeKind.Shapes);
            Console.WriteLine("=== Hình ===\n" + table);
            Assert.GreaterOrEqual(acc, 0.85f, table);
        }

        /// <summary>Nét vẽ tay (móc, đứt nét, chấm lạc): làm sạch nét (StrokeCleaner) phải giúp nhận dạng tốt hơn.</summary>
        [Test, Timeout(900000)]
        public void HandDrawn_CleaningImprovesAccuracy()
        {
            Func<Glyph, int, List<List<Vector2>>> hand = (g, seed) => HandNoisy(g, seed);
            var (raw, rawTable) = Evaluate(g => true, RecognizeKind.Both, RawPipe, hand);
            var (clean, cleanTable) = Evaluate(g => true, RecognizeKind.Both, Pipe, hand);
            Debug.Log($"[Nét vẽ tay] KHÔNG làm sạch: {100f * raw:0.0}%  →  làm sạch: {100f * clean:0.0}%\n" + cleanTable);
            Assert.Greater(clean, raw, "Không làm sạch:\n" + rawTable + "\nLàm sạch:\n" + cleanTable);
            Assert.GreaterOrEqual(clean, 0.85f, cleanTable);
        }

        static float Accuracy(RecognitionPipeline pipe, Func<Glyph, bool> which, RecognizeKind kind,
            Func<Glyph, int, List<List<Vector2>>> gen, int n = 4)
        {
            int tot = 0, ok = 0;
            foreach (var g in StrokeFont.All)
            {
                if (!which(g)) continue;
                for (int k = 0; k < n; k++)
                {
                    var r = pipe.Recognize(gen(g, 1000 + k * 7919 + g.Id.Length * 31), kind);
                    tot++;
                    if (r.IsRecognized && StrokeFont.AreConfusable(r.Id, g.Id)) ok++;
                }
            }
            return tot > 0 ? ok / (float)tot : 0f;
        }

        /// <summary>
        /// Hình vẽ ĐỨT NÉT / chưa khép kín (nối nét cho hình học) và chữ VIẾT LIỀN không thả ngón (mẫu liền nét + chấp nhận khi
        /// bỏ xa ứng viên khác): bản đầy đủ phải tốt hơn bản tắt các bước này.
        /// </summary>
        [Test, Timeout(900000)]
        public void BrokenShapes_And_ConnectedLetters_Improve()
        {
            RecognitionPipeline.JoinedTemplates = false;
            var off = new RecognitionPipeline(includeCustom: false) { ChainGeometry = false, AcceptByMargin = false };
            RecognitionPipeline.JoinedTemplates = true;
            var on = Pipe;
            float gapOff = Accuracy(off, g => !g.IsText, RecognizeKind.Shapes, Gapped);
            float gapOn = Accuracy(on, g => !g.IsText, RecognizeKind.Shapes, Gapped);
            float conOff = Accuracy(off, g => g.IsText, RecognizeKind.Letters, Connected);
            float conOn = Accuracy(on, g => g.IsText, RecognizeKind.Letters, Connected);
            Debug.Log($"[Nét đứt] hình {100f * gapOff:0.0}% → {100f * gapOn:0.0}%   [Viết liền] chữ {100f * conOff:0.0}% → {100f * conOn:0.0}%");
            Assert.Greater(gapOn, gapOff);
            Assert.Greater(conOn, conOff);
            Assert.GreaterOrEqual(gapOn, 0.85f);
            Assert.GreaterOrEqual(conOn, 0.85f);
        }

        [Test]
        public void ChainStrokes_JoinsBrokenSquare_AndRejectsFarStrokes()
        {
            var square = new List<List<Vector2>>
            {
                new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 9) },
                new List<Vector2> { new Vector2(0, 1), new Vector2(0, 10), new Vector2(9, 10) },   // đảo chiều, hở 1 đơn vị
            };
            var chain = RecognitionPipeline.ChainStrokes(square);
            Assert.IsNotNull(chain);
            Assert.AreEqual(6, chain.Count);
            var r = Pipe.Recognize(square, RecognizeKind.Shapes);
            Assert.IsTrue(r.Id == "S:square" || r.Id == "S:rectangle", r.ToString());
            var far = new List<List<Vector2>> { new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0) },
                                                new List<Vector2> { new Vector2(0, 8), new Vector2(10, 8) } };
            Assert.IsNull(RecognitionPipeline.ChainStrokes(far), "hai nét song song không nối thành một đường");
        }

        [Test]
        public void StrokeGrouping_NearGroupUsesBounds()
        {
            var b = new Rect(0, 0, 4, 4);
            Assert.IsTrue(VeCuChiTay.Drawing.FreeDrawMode.NearGroup(b, new Vector2(5, 2)));    // nới 0.35 × 4 = 1.4
            Assert.IsFalse(VeCuChiTay.Drawing.FreeDrawMode.NearGroup(b, new Vector2(7, 2)));
        }

        [Test]
        public void VietnameseAlphabet_IsComplete()
        {
            Assert.AreEqual(29, StrokeFont.VietnameseAlphabet.Length);
            foreach (var c in StrokeFont.VietnameseAlphabet) Assert.IsNotNull(StrokeFont.Char(c), c);
            for (char c = 'A'; c <= 'Z'; c++) Assert.IsNotNull(StrokeFont.Char(c.ToString()), c.ToString());
            for (char c = 'a'; c <= 'z'; c++) Assert.IsNotNull(StrokeFont.Char(c.ToString()), c.ToString());
            for (char c = '0'; c <= '9'; c++) Assert.IsNotNull(StrokeFont.Char(c.ToString()), c.ToString());
        }

        [Test]
        public void Scribble_IsNotRecognized()
        {
            var rnd = new System.Random(5);
            int recognized = 0;
            for (int k = 0; k < 20; k++)
            {
                var s = new List<Vector2>();
                Vector2 p = Vector2.zero;
                for (int i = 0; i < 60; i++)
                {
                    p += new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 1.5f;
                    s.Add(p);
                }
                var r = Pipe.Recognize(new List<List<Vector2>> { s, new List<Vector2> { p + Vector2.one, p + Vector2.one * 3 } },
                    RecognizeKind.Letters);
                if (r.IsRecognized) recognized++;
            }
            Assert.LessOrEqual(recognized, 6, "Nét nguệch ngoạc không nên được nhận thành chữ");
        }

        [Test]
        public void Canonical_IsPlacedInUserBounds()
        {
            var g = StrokeFont.Get("U:A");
            var sample = Noisy(g, 3);
            var r = Pipe.Recognize(sample, RecognizeKind.Letters);
            Assert.AreEqual("U:A", r.Id, r.ToString());
            // nét chuẩn đặt theo khung bao của nét ĐÃ LÀM SẠCH (móc/chấm lạc không làm phình khung)
            Rect u = RecognitionPipeline.BoundsOf(StrokeCleaner.Clean(sample)), c = RecognitionPipeline.BoundsOf(r.Canonical);
            Assert.AreEqual(u.center.x, c.center.x, 0.01f);
            Assert.AreEqual(u.center.y, c.center.y, 0.01f);
            Assert.AreEqual(Mathf.Max(u.width, u.height), Mathf.Max(c.width, c.height), 0.01f);
            Assert.LessOrEqual(r.Top.Count, 3);
        }
    }
}
