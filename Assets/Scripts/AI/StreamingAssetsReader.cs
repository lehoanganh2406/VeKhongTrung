using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace VeCuChiTay.AI
{
    /// <summary>
    /// Đọc file trong StreamingAssets trên mọi nền tảng: Android (nằm trong APK, đường dẫn "jar:file://")
    /// và WebGL phải đọc qua UnityWebRequest; desktop / iOS đọc file trực tiếp.
    /// </summary>
    public static class StreamingAssetsReader
    {
        public static string PathOf(string relative) => Path.Combine(Application.streamingAssetsPath, relative);

        public static async Awaitable<byte[]> ReadBytesAsync(string relative)
        {
            string path = PathOf(relative);
            if (path.Contains("://"))
            {
                using (var req = UnityWebRequest.Get(path))
                {
                    await req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"[StreamingAssets] Không đọc được {relative}: {req.error}");
                        return null;
                    }
                    return req.downloadHandler.data;
                }
            }
            if (!File.Exists(path)) return null;
            return File.ReadAllBytes(path);
        }

        public static async Awaitable<string> ReadTextAsync(string relative)
        {
            var bytes = await ReadBytesAsync(relative);
            return bytes == null ? null : System.Text.Encoding.UTF8.GetString(bytes);
        }
    }
}
