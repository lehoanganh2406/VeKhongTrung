#if AR_FOUNDATION && XR_MANAGEMENT
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Menu "AirDraw/Configure AR" — cấu hình AR một lần:
    /// 1) XR Plug-in Management: bật ARCore (Android), ARKit (iOS), XR Simulation (Editor/Standalone để test).
    /// 2) ARCore / ARKit "Optional" (máy không hỗ trợ AR vẫn cài được game; nút AR tự ẩn).
    /// 3) Tạo Universal Renderer có AR Background Renderer Feature và thêm vào URP Asset (renderer thứ 2):
    ///    Renderer2D của dự án không vẽ được ảnh camera; camera AR tự chọn renderer này lúc chạy.
    /// </summary>
    public static class ArConfigurator
    {
        const string RendererPath = "Assets/Settings/AR_UniversalRenderer.asset";

        [MenuItem("AirDraw/Configure AR")]
        public static void Configure()
        {
            var log = new System.Text.StringBuilder();
            try { ConfigureLoaders(log); } catch (Exception e) { log.AppendLine("XR Management: LỖI " + e.Message); }
            try { SetOptional("UnityEditor.XR.ARCore.ARCoreSettings, Unity.XR.ARCore.Editor", log); } catch (Exception e) { log.AppendLine("ARCore: " + e.Message); }
            try { SetOptional("UnityEditor.XR.ARKit.ARKitSettings, Unity.XR.ARKit.Editor", log); } catch (Exception e) { log.AppendLine("ARKit: " + e.Message); }
            try { ConfigureRenderer(log); } catch (Exception e) { log.AppendLine("URP renderer: LỖI " + e.Message); }
            AssetDatabase.SaveAssets();
            Debug.Log("[AirDraw AR]\n" + log);
            EditorUtility.DisplayDialog("AirDraw AR", log.ToString(), "OK");
        }

        static void ConfigureLoaders(System.Text.StringBuilder log)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            (BuildTargetGroup group, string loader)[] wanted =
            {
                (BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader"),
                (BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader"),
                (BuildTargetGroup.Standalone, "UnityEngine.XR.Simulation.SimulationLoader"),
            };
            foreach (var (group, loader) in wanted)
            {
                if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                var gs = perTarget.SettingsForBuildTarget(group);
                gs.InitManagerOnStart = true;
                var manager = perTarget.ManagerSettingsForBuildTarget(group);
                bool ok = XRPackageMetadataStore.AssignLoader(manager, loader, group);
                log.AppendLine($"XR loader {loader.Split('.').Last()} cho {group}: {(ok ? "đã bật" : "không bật được (đã cài package?)")}");
            }
        }

        /// <summary>Đặt requirement = Optional qua reflection (không phụ thuộc biên dịch vào assembly editor ARCore/ARKit).</summary>
        static void SetOptional(string typeName, System.Text.StringBuilder log)
        {
            var t = Type.GetType(typeName);
            if (t == null) { log.AppendLine($"Không tìm thấy {typeName.Split(',')[0]} (chưa cài package)"); return; }
            var settings = t.GetMethod("GetOrCreateSettings", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
            var prop = t.GetProperty("requirement");
            if (settings == null || prop == null) return;
            var optional = Enum.Parse(prop.PropertyType, "Optional");
            prop.SetValue(settings, optional);
            EditorUtility.SetDirty((UnityEngine.Object)settings);
            log.AppendLine($"{t.Name}: requirement = Optional");
        }

        static void ConfigureRenderer(System.Text.StringBuilder log)
        {
            // Dự án gán URP Asset trong Quality Settings (Graphics Settings để trống) → tìm cả hai chỗ
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset
                      ?? QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                      ?? GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
                foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
                    if ((urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid))) != null) break;
            if (urp == null) { log.AppendLine("Không tìm thấy URP Asset"); return; }
            var list = urp.rendererDataList.ToArray();
            foreach (var rd in list)
                if (rd is UniversalRendererData u && u.rendererFeatures.Any(f => f is ARBackgroundRendererFeature))
                {
                    log.AppendLine("URP: đã có Universal Renderer cho AR");
                    return;
                }
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null)
            {
                // Dùng hàm nội bộ của URP để tạo renderer đầy đủ tài nguyên mặc định
                var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
                data = create != null
                    ? (UniversalRendererData)create.Invoke(null, new object[] { RendererPath, RendererType.UniversalRenderer, false, "Renderer" })
                    : CreateFallback();
            }
            var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
            feature.name = "ARBackgroundRendererFeature";
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            // Đồng bộ bản đồ feature nội bộ (m_RendererFeatureMap) như khi thêm bằng Inspector
            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            if (map != null)
            {
                map.arraySize++;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(data);

            var soUrp = new SerializedObject(urp);
            var arr = soUrp.FindProperty("m_RendererDataList");
            arr.arraySize++;
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = data;
            soUrp.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            log.AppendLine($"URP: thêm {RendererPath} (AR Background) làm renderer #{arr.arraySize - 1}");
        }

        static UniversalRendererData CreateFallback()
        {
            var d = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(d, RendererPath);
            return d;
        }
    }
}
#endif
