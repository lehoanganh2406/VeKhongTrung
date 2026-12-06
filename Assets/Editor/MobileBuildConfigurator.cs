using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Menu "AirDraw/Configure Mobile Build": cấu hình Player Settings cho Android (trước) và iOS (sau).
    /// Chỉ chỉnh thiết lập, KHÔNG tự build.
    /// </summary>
    public static class MobileBuildConfigurator
    {
        public const string CameraUsageVi =
            "Ứng dụng dùng camera trước để nhận diện cử chỉ bàn tay khi bé vẽ trên không trung. " +
            "Hình ảnh chỉ được xử lý trên máy, không lưu và không gửi đi đâu.";

        [MenuItem("AirDraw/Android: Build APK (cắm cáp)")]
        static void UseApk() { EditorUserBuildSettings.buildAppBundle = false; Debug.Log("[AirDraw] Android sẽ build APK"); }

        [MenuItem("AirDraw/Android: Build AAB (Google Play)")]
        static void UseAab() { EditorUserBuildSettings.buildAppBundle = true; Debug.Log("[AirDraw] Android sẽ build AAB (App Bundle)"); }

        [MenuItem("AirDraw/Configure Mobile Build")]
        public static void Configure()
        {
            // --- Chung --- (tên app, bundle id, icon, splash, phiên bản: AppIdentity — một chỗ duy nhất)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = true;

            // --- Android ---
            // Đặc tả yêu cầu API 24, nhưng Unity 6.3 chỉ hỗ trợ tối thiểu API 25 (Android 7.1);
            // AndroidApiLevel24 đã bị đánh dấu Obsolete và sẽ thành lỗi → dùng 25.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Quyền CAMERA được chèn vào AndroidManifest lúc build bởi AndroidCameraPermissionPostprocessor.
            // Quyền INTERNET (Thách đấu online qua Nakama) — luôn khai báo.
            PlayerSettings.Android.forceInternetPermission = true;
            // Máy chủ dev/EC2 chưa có HTTPS (http:// và ws://) → cho phép HTTP. Khi đã có tên miền + Caddy HTTPS
            // có thể đổi lại thành HTTPSOnly.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            // APK để cắm cáp Build And Run; menu AirDraw/Android: Build AAB để đưa lên Google Play.
            EditorUserBuildSettings.buildAppBundle = false;

            // --- iOS ---
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.cameraUsageDescription = CameraUsageVi;

            // AR: bật ARCore/ARKit/XR Simulation trong XR Management, AR "Optional", renderer cho camera AR
            bool ar = EditorApplication.ExecuteMenuItem("AirDraw/Configure AR");
            AppIdentity.Configure();   // tên app, bundle id, icon, splash, BuildInfo
            if (!ar) Debug.LogWarning("[AirDraw] Chưa có menu AirDraw/Configure AR (AR Foundation chưa được cài?)");

            AssetDatabase.SaveAssets();
            Debug.Log("[AirDraw] Đã cấu hình Player Settings cho mobile: Android min API 25, IL2CPP, ARM64, " +
                      "chỉ xoay ngang, quyền camera (Android) và mô tả quyền camera tiếng Việt (iOS). " +
                      "Vào File > Build Profiles để chọn Android rồi Build And Run.");
            EditorUtility.DisplayDialog("AirDraw",
                "Đã cấu hình Player Settings cho Android/iOS.\n\nAndroid: min API 25, IL2CPP, ARM64, xoay ngang, quyền camera.\n" +
                "iOS: mô tả quyền camera tiếng Việt.\n\nGame không tự build — hãy dùng File > Build Profiles.", "OK");
        }
    }

    /// <summary>
    /// Kiểm tra trước MỌI bản build (callbackOrder âm → chạy trước bước kiểm tra của ARKit):
    /// - Mô tả quyền camera iOS trống → điền câu tiếng Việt (ARKit bắt buộc: "ARKit requires a Camera Usage Description").
    /// - Máy chủ trong Resources/ServerConfig.json dùng http:// (máy chủ trong mạng nhà / EC2 chưa HTTPS) mà Player Settings đang
    ///   cấm HTTP → cho phép (iOS chặn http:// theo App Transport Security, Android chặn cleartext → app treo "đang kết nối").
    /// Không cần nhớ chạy AirDraw → Configure Mobile Build trước khi build.
    /// </summary>
    public class MobileBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            bool changed = false;
            if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.cameraUsageDescription))
            {
                PlayerSettings.iOS.cameraUsageDescription = MobileBuildConfigurator.CameraUsageVi;
                Debug.Log("[AirDraw] Đã điền Camera Usage Description (iOS) — ARKit yêu cầu.");
                changed = true;
            }
            var cfg = Resources.Load<TextAsset>("ServerConfig");
            bool http = cfg == null || cfg.text.Replace(" ", "").Contains("\"scheme\":\"http\"");
            if (http && PlayerSettings.insecureHttpOption != InsecureHttpOption.AlwaysAllowed)
            {
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                Debug.Log("[AirDraw] Máy chủ dùng http:// → đã cho phép HTTP (Player Settings > Allow downloads over HTTP).");
                changed = true;
            }
            if (changed) AssetDatabase.SaveAssets();
        }
    }

    /// <summary>
    /// iOS 14+: kết nối tới máy khác trong cùng Wi-Fi (máy chủ trên laptop, vd. 192.168.1.71) cần quyền "Mạng cục bộ" —
    /// thêm NSLocalNetworkUsageDescription vào Info.plist để iOS hiện hộp thoại xin quyền với lý do tiếng Việt.
    /// </summary>
    public class IosInfoPlistPostprocessor : IPostprocessBuildWithReport
    {
        public const string PhotoAddUsageVi =
            "Ứng dụng lưu tranh bé vẽ vào Ảnh của máy để bố mẹ xem lại và chia sẻ. Ứng dụng không đọc các ảnh khác.";
        public const string LocalNetworkUsageVi =
            "Ứng dụng kết nối tới máy chủ trò chơi trong mạng Wi-Fi của bạn để thi vẽ (Thách đấu) và lưu tài khoản.";

        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
            string plistPath = System.IO.Path.Combine(report.summary.outputPath, "Info.plist");
            if (!System.IO.File.Exists(plistPath)) return;
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSLocalNetworkUsageDescription", LocalNetworkUsageVi);
            plist.root.SetString("NSPhotoLibraryAddUsageDescription", PhotoAddUsageVi);   // GallerySaver: lưu tranh vào Ảnh
            plist.WriteToFile(plistPath);
            // VcctGallerySaver.mm dùng Photos.framework
            string projPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(report.summary.outputPath);
            var proj = new UnityEditor.iOS.Xcode.PBXProject();
            proj.ReadFromFile(projPath);
            proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "Photos.framework", false);
            proj.WriteToFile(projPath);
            Debug.Log("[AirDraw] iOS: Info.plist có quyền Mạng cục bộ + thêm ảnh; đã liên kết Photos.framework.");
        }
    }
}
