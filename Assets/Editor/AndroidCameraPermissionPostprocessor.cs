using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Sau khi Unity sinh project Gradle cho Android: chèn quyền CAMERA và khai báo camera trước
    /// (không bắt buộc) vào AndroidManifest.xml của unityLibrary, nếu chưa có.
    /// (Game vẫn chạy bằng chạm khi người dùng từ chối quyền camera.)
    /// </summary>
    public class AndroidCameraPermissionPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest))
            {
                Debug.LogWarning("[AirDraw] Không tìm thấy AndroidManifest.xml tại " + manifest);
                return;
            }
            string xml = File.ReadAllText(manifest);
            string add = "";
            if (!xml.Contains("android.permission.CAMERA"))
                add += "\n    <uses-permission android:name=\"android.permission.CAMERA\" />";
            if (!xml.Contains("android.hardware.camera.front"))
                add += "\n    <uses-feature android:name=\"android.hardware.camera.front\" android:required=\"false\" />";
            // Lưu tranh vào Ảnh (GallerySaver): Android 7–9 cần quyền ghi bộ nhớ; Android 10+ dùng MediaStore, không cần
            if (!xml.Contains("android.permission.WRITE_EXTERNAL_STORAGE"))
                add += "\n    <uses-permission android:name=\"android.permission.WRITE_EXTERNAL_STORAGE\" android:maxSdkVersion=\"28\" />";
            if (add.Length == 0) return;
            int idx = xml.IndexOf("<application", System.StringComparison.Ordinal);
            if (idx < 0) idx = xml.LastIndexOf("</manifest>", System.StringComparison.Ordinal);
            if (idx < 0) return;
            xml = xml.Insert(idx, add.TrimStart('\n') + "\n    ");
            File.WriteAllText(manifest, xml);
            Debug.Log("[AirDraw] AndroidManifest.xml: đã thêm quyền CAMERA / WRITE_EXTERNAL_STORAGE (≤ Android 9)");
        }
    }
}
