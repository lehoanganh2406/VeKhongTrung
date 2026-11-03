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

            // --- iOS ---
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.cameraUsageDescription = CameraUsageVi;
            if (string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS)) ||
                PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS).StartsWith("com.DefaultCompany"))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.iuh.vecuchitay");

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
