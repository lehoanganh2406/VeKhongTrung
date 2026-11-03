using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Lưu tranh thành PNG: render camera vào RenderTexture (không gồm giao diện overlay),
    /// đọc pixel, mã hóa PNG và ghi vào Application.persistentDataPath/Drawings.
    /// </summary>
    public static class PngExporter
    {
        public static string SaveCameraView(Camera cam)
        {
            int w = Mathf.Max(16, Screen.width), h = Mathf.Max(16, Screen.height);
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                RenderToTexture(cam, rt);
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();

                string dir = Path.Combine(Application.persistentDataPath, "Drawings");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"tranh_{DateTime.Now:yyyyMMdd_HHmmss}.png");
                File.WriteAllBytes(path, png);
                return path;
            }
            catch (Exception e)
            {
                Debug.LogError("[PngExporter] Lỗi lưu ảnh: " + e);
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>
        /// URP: dùng RenderPipeline.SubmitRenderRequest nếu được hỗ trợ; nếu không thì Camera.Render().
        /// </summary>
        static void RenderToTexture(Camera cam, RenderTexture rt)
        {
            var request = new RenderPipeline.StandardRequest();
            if (RenderPipeline.SupportsRenderRequest(cam, request))
            {
                request.destination = rt;
                RenderPipeline.SubmitRenderRequest(cam, request);
                return;
            }
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
        }
    }
}
