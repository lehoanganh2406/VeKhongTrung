using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Build file APK Android để chia sẻ (gửi link tải cho người khác cài).
    /// - Trong Unity: menu AirDraw → Android: Build APK ngay → file ở Builds/LopVeCuaBe.apk.
    /// - Dòng lệnh (Unity đang đóng):
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod VeCuChiTay.EditorTools.ApkBuilder.BuildCli
    /// Máy chủ mà app kết nối lấy từ Assets/Resources/ServerConfig.json (server/scripts/set_app_server.sh).
    /// </summary>
    public static class ApkBuilder
    {
        const string Output = "Builds/LopVeCuaBe.apk";

        [MenuItem("AirDraw/Android: Build APK ngay", false, 40)]
        static void BuildMenu()
        {
            var report = Build();
            if (report == null) return;
            bool ok = report.summary.result == BuildResult.Succeeded;
            string full = Path.GetFullPath(Output);
            if (ok) EditorUtility.RevealInFinder(full);
            EditorUtility.DisplayDialog("AirDraw",
                ok ? $"Đã build xong APK ({report.summary.totalSize / (1024 * 1024)} MB):\n{full}\n\nTải file này lên Google Drive và chia sẻ link."
                   : "Build APK lỗi — xem cửa sổ Console để biết chi tiết.", "OK");
        }

        /// <summary>Gọi từ dòng lệnh; thoát với mã 1 nếu lỗi.</summary>
        public static void BuildCli()
        {
            var report = Build();
            if (report == null || report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static BuildReport Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { Debug.LogError("[AirDraw] Build Settings chưa có scene nào."); return null; }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[AirDraw] Không chuyển được sang nền tảng Android (đã cài Android Build Support chưa?).");
                return null;
            }
            EditorUserBuildSettings.buildAppBundle = false;   // APK, không phải AAB
            // Vulkan gây chớp nháy màn hình trên một số điện thoại Android (lỗi driver) → chỉ dùng OpenGL ES 3
            // (ARCore hỗ trợ đầy đủ OpenGL ES 3).
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            Debug.Log("[AirDraw] Build APK, máy chủ: " + VeCuChiTay.Account.ServerConfig.Build);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Output,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log($"[AirDraw] Build APK: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB → {Path.GetFullPath(Output)}");
            return report;
        }
    }
}
