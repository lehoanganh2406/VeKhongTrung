using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEditor;
using VeCuChiTay.AI;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// Chạy model.onnx bằng Unity Inference Engine (CPU) trên các bức vẽ golden và so với xác suất của
    /// onnxruntime (ml/golden/model_reference.txt) → kiểm chứng TOÀN BỘ đường suy luận trên thiết bị:
    /// rasterizer C# + model + Inference Engine cho kết quả như lúc train. Cần Unity (Category UnityOnly).
    /// </summary>
    public class ModelInferenceTests
    {
        [Test, Category("UnityOnly")]
        public void InferenceEngine_MatchesOnnxRuntime()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ModelAsset>("Assets/Resources/AI/model.onnx");
            Assert.IsNotNull(asset, "Thiếu Assets/Resources/AI/model.onnx — chạy ml/scripts/copy_to_targets.sh");
            var refs = new Dictionary<string, float[]>();
            foreach (var line in File.ReadAllLines("ml/golden/model_reference.txt"))
            {
                if (!line.StartsWith("probs ")) continue;
                var parts = line.Split(' ');
                var p = new float[parts.Length - 2];
                for (int i = 2; i < parts.Length; i++) p[i - 2] = float.Parse(parts[i], CultureInfo.InvariantCulture);
                refs[parts[1]] = p;
            }
            var golden = DrawingRasterizerTestsAccess.Read();
            using (var worker = new Worker(ModelLoader.Load(asset), BackendType.CPU))
            {
                foreach (var it in golden)
                {
                    var img = DrawingRasterizer.Rasterize(DrawingRasterizer.Clean(it.strokes));   // như DrawingClassifier + OnnxScorer (làm sạch nét)
                    using (var input = new Tensor<float>(new TensorShape(1, 1, 28, 28), img))
                    {
                        worker.Schedule(input);
                        using (var outT = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone())
                        {
                            var probs = outT.DownloadToArray();
                            var expected = refs[it.name];
                            for (int k = 0; k < probs.Length; k++)
                                Assert.AreEqual(expected[k], probs[k], 2e-3f, $"{it.name} lớp {k}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>Đọc file golden (dùng lại cho test model).</summary>
    public static class DrawingRasterizerTestsAccess
    {
        public class Item { public string name; public List<DrawingRasterizer.ImageStroke> strokes = new List<DrawingRasterizer.ImageStroke>(); }

        public static List<Item> Read()
        {
            var items = new List<Item>();
            Item cur = null;
            foreach (var line in File.ReadAllLines("ml/golden/rasterizer_golden.txt"))
            {
                var parts = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts[0].StartsWith("#")) continue;
                if (parts[0] == "drawing") cur = new Item { name = parts[1] };
                else if (parts[0] == "stroke")
                {
                    int n = (parts.Length - 1) / 2;
                    var x = new double[n];
                    var y = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        x[i] = double.Parse(parts[1 + 2 * i], CultureInfo.InvariantCulture);
                        y[i] = double.Parse(parts[2 + 2 * i], CultureInfo.InvariantCulture);
                    }
                    cur.strokes.Add(new DrawingRasterizer.ImageStroke(x, y));
                }
                else if (parts[0] == "end") items.Add(cur);
            }
            return items;
        }
    }
}
