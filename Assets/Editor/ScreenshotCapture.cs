using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Menu "AirDraw/Capture Screenshots": mở scene Main, vào Play mode và chạy ScreenshotRunner → ảnh từng màn chính ở
    /// 7 độ phân giải (giả lập safe area/dpi) trong docs/screenshots/&lt;WxH&gt;/. Tự thoát Play mode khi xong.
    /// Batchmode: PlayMode test "ScreenshotCapture" (Test Runner, hoặc -runTests -testPlatform PlayMode -testFilter ScreenshotCapture).
    /// </summary>
    public static class ScreenshotCapture
    {
        public static string OutputDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "screenshots"));

        [MenuItem("AirDraw/Capture Screenshots (7 resolutions)", false, 20)]
        public static void Capture()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Hãy thoát Play mode trước."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(SceneGenerator.MainScene);
            SessionState.SetString("AirDraw.CaptureDir", OutputDir);
            EditorApplication.isPlaying = true;
        }
    }
}
