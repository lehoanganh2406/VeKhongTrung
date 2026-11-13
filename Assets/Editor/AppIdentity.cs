using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.UI;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Nhận diện app: tên, công ty, bundle id, icon (vẽ bằng code → Assets/Art/App/AppIcon.png, thay bằng hình của bạn được),
    /// splash (logo app trên nền tối, không logo Unity), phiên bản. Menu "AirDraw/Configure App Identity"
    /// (Configure Mobile Build tự gọi). Mỗi lần build: tăng build number (Android bundleVersionCode, iOS buildNumber)
    /// và ghi Assets/Resources/BuildInfo.json (Splash hiển thị "Phiên bản x (build n)").
    /// </summary>
    public class AppIdentity : IPreprocessBuildWithReport
    {
        public const string ProductName = "Vẽ Cử Chỉ Tay";
        public const string Company = "IUH";
        public const string BundleId = "com.iuh.vecuchitay";   // giữ bundle id cũ: không mất bản đã cài
        public const string DefaultVersion = "1.0.0";
        const string IconPath = "Assets/Art/App/AppIcon.png";
        const string BuildInfoPath = "Assets/Resources/BuildInfo.json";

        [MenuItem("AirDraw/Configure App Identity", false, 30)]
        public static void Configure()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = Company;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, BundleId);
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1" || PlayerSettings.bundleVersion == "1.0")
                PlayerSettings.bundleVersion = DefaultVersion;

            var icon = EnsureIcon();
            if (icon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                // Splash: logo app trên nền tối, bỏ logo Unity (Unity 6 cho phép với mọi gói)
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
                PlayerSettings.SplashScreen.show = true;
                try { PlayerSettings.SplashScreen.showUnityLogo = false; } catch (Exception) { }
                PlayerSettings.SplashScreen.backgroundColor = new Color(0.08f, 0.09f, 0.16f);
                PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
                if (sprite != null)
                    PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(1.5f, sprite) };
            }
            WriteBuildInfo(CurrentBuildNumber());
            AssetDatabase.SaveAssets();
            Debug.Log($"[AirDraw] App: {ProductName} · {BundleId} · v{PlayerSettings.bundleVersion} (build {CurrentBuildNumber()})");
        }

        /// <summary>Icon 1024 px: nền bo góc chuyển màu xanh → tím, bảng màu vẽ trắng ở giữa.</summary>
        static Texture2D EnsureIcon()
        {
            if (!File.Exists(IconPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
                const int n = 1024;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var glyph = IconFactory.Render("palette", 640);
                var top = new Color(0.25f, 0.62f, 1f); var bottom = new Color(0.55f, 0.35f, 0.95f);
                float r = n * 0.18f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Max(Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - r), 0f), cy = Mathf.Max(Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - r), 0f);
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(cx * cx + cy * cy) + 0.5f);
                    var c = Color.Lerp(bottom, top, y / (float)n);
                    int gx = x - (n - 640) / 2, gy = y - (n - 640) / 2 - 20;
                    if (gx >= 0 && gy >= 0 && gx < 640 && gy < 640)
                    {
                        float ga = glyph.GetPixel(gx, gy).a;
                        c = Color.Lerp(c, Color.white, ga);
                    }
                    c.a = a;
                    tex.SetPixel(x, y, c);
                }
                tex.Apply();
                File.WriteAllBytes(IconPath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(IconPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(IconPath);
                ti.textureType = TextureImporterType.Sprite;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        }

        static int CurrentBuildNumber() => Math.Max(PlayerSettings.Android.bundleVersionCode, int.TryParse(PlayerSettings.iOS.buildNumber, out var b) ? b : 0);

        static void WriteBuildInfo(int build)
        {
            var info = new BuildInfo { version = PlayerSettings.bundleVersion, build = build, date = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            Directory.CreateDirectory(Path.GetDirectoryName(BuildInfoPath));
            File.WriteAllText(BuildInfoPath, JsonUtility.ToJson(info, true));
            AssetDatabase.ImportAsset(BuildInfoPath);
        }

        // ------------------------------------------------------------------ tự tăng build number

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var t = report.summary.platform;
            if (t != BuildTarget.Android && t != BuildTarget.iOS) { WriteBuildInfo(CurrentBuildNumber()); return; }
            int next = CurrentBuildNumber() + 1;
            PlayerSettings.Android.bundleVersionCode = next;
            PlayerSettings.iOS.buildNumber = next.ToString();
            WriteBuildInfo(next);
            Debug.Log($"[AirDraw] Build {PlayerSettings.bundleVersion} ({next}) cho {t}");
        }
    }
}
