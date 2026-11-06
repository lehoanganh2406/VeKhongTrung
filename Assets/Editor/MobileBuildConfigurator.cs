using UnityEditor;
using UnityEditor.Build;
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
            // --- Chung ---
            PlayerSettings.productName = "Vẽ Cử Chỉ Tay";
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
            if (string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)) ||
                PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android).StartsWith("com.DefaultCompany"))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.iuh.vecuchitay");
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
            if (string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS)) ||
                PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS).StartsWith("com.DefaultCompany"))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.iuh.vecuchitay");

            // AR: bật ARCore/ARKit/XR Simulation trong XR Management, AR "Optional", renderer cho camera AR
            bool ar = EditorApplication.ExecuteMenuItem("AirDraw/Configure AR");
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
}
