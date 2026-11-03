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

        /// <summary>Hash xác định (string.GetHashCode có thể khác nhau giữa các lần chạy).</summary>
        static int StableHash(string s)
        {
            int h = 17;
            foreach (char ch in s) h = h * 31 + ch;
            return h & 0x7fffffff;
        }

        static (float acc, string table) Evaluate(Func<Glyph, bool> which, RecognizeKind kind)
        {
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
                    var r = Pipe.Recognize(Noisy(g, 1000 + k * 7919 + StableHash(g.Id) % 997), kind);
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
            Rect u = RecognitionPipeline.BoundsOf(sample), c = RecognitionPipeline.BoundsOf(r.Canonical);
            Assert.AreEqual(u.center.x, c.center.x, 0.01f);
            Assert.AreEqual(u.center.y, c.center.y, 0.01f);
            Assert.AreEqual(Mathf.Max(u.width, u.height), Mathf.Max(c.width, c.height), 0.01f);
            Assert.LessOrEqual(r.Top.Count, 3);
        }
    }
}
