using System.IO;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Chuyển model.onnx (do pipeline ml/ xuất) sang định dạng runtime của Unity Inference Engine:
    ///   Assets/Resources/AI/model.onnx ──(Unity import thành ModelAsset)──► StreamingAssets/AI/model.sentis
    /// Lý do: trình chuyển ONNX chỉ có trong Editor; lúc chạy trên điện thoại, DrawingClassifier đọc file .sentis
    /// từ StreamingAssets (Android qua UnityWebRequest) bằng ModelLoader.Load(Stream).
    /// Tự chạy khi model.onnx được import lại; cũng có menu AirDraw/AI/Convert Model.
    /// </summary>
    public class AiModelConverter : AssetPostprocessor
    {
        const string OnnxPath = "Assets/Resources/AI/model.onnx";
        const string OutRelative = "AI/model.sentis";

        [MenuItem("AirDraw/AI/Convert Model")]
        public static void Convert()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ModelAsset>(OnnxPath);
            if (asset == null)
            {
                EditorUtility.DisplayDialog("AirDraw AI",
                    $"Không tìm thấy {OnnxPath}.\nChạy: bash ml/scripts/copy_to_targets.sh", "OK");
                return;
            }
            var model = ModelLoader.Load(asset);
            string outPath = Path.Combine(Application.streamingAssetsPath, OutRelative);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            ModelWriter.Save(outPath, model);
            AssetDatabase.Refresh();
            Debug.Log($"[AirDraw AI] Đã chuyển {OnnxPath} → StreamingAssets/{OutRelative} " +
                      $"(đầu vào {model.inputs[0].shape}, {model.outputs.Count} đầu ra)");
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var p in imported)
            {
                if (p != OnnxPath) continue;
                // Chạy sau khi import xong
                EditorApplication.delayCall += Convert;
                break;
            }
        }
    }
}
