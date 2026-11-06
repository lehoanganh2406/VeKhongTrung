using System;
using System.Collections;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;
using VeCuChiTay.UI;

namespace VeCuChiTay.Evaluation
{
    /// <summary>
    /// Kiểm thử khói (smoke test) cho bản build: chạy game với tham số dòng lệnh <c>-airdrawSmoke</c> →
    /// tự lần lượt mở mọi màn hình / chế độ (Tự do, chọn chủ đề, chọn màn, chơi một màn, AI đoán hình,
    /// Thách đấu, Bộ sưu tập 3D, Cài đặt, Sổ sticker, hộp thoại), ghi "[SMOKE] ..." vào log rồi thoát.
    /// Mã thoát 0 = không có lỗi/ngoại lệ nào. Dùng để kiểm tra scene + prefab nối đúng với code.
    /// </summary>
    public class SmokeTest : MonoBehaviour
    {
        int _errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void MaybeStart()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-airdrawSmoke") < 0) return;
            if (FindAnyObjectByType<SmokeTest>() != null) return;
            var go = new GameObject("SmokeTest");
            DontDestroyOnLoad(go);
            go.AddComponent<SmokeTest>();
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) _errors++;
        }

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            while (GameScene.Instance == null || GameScene.Instance.Flow == null)
            {
                if (Time.realtimeSinceStartup - t0 > 30f) { Finish("không thấy GameScene sau 30s"); yield break; }
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            var gs = GameScene.Instance;
            var flow = gs.Flow;
            Debug.Log($"[SMOKE] GameScene sẵn sàng; UIRoot có {gs.UIRoot.childCount} màn hình; theme = {(UIThemeAsset.Active != null ? UIThemeAsset.Active.name : "mặc định")}");
            ReportDuplicates(gs.UIRoot);
            yield return Shot("menu");

            yield return Step("Tự do", () => flow.StartFreeDraw());
            yield return Step("Chọn chủ đề", () => flow.StartChallenge());
            var theme = LevelRepository.Themes.Count > 0 ? LevelRepository.Themes[0] : null;
            if (theme != null)
            {
                yield return Step("Chọn màn: " + theme.Name, () => flow.ShowLevelSelect(theme));
                yield return Step("Chơi màn đầu", () => flow.StartLevel(theme.Levels[0]));
                yield return Step("Về danh sách màn", () => flow.BackToLevels());
            }
            yield return Step("Sổ sticker", () => flow.StickerBook.Show());
            yield return Step("Menu chính", () => flow.ShowMainMenu());
            yield return Step("Cài đặt", () => flow.ShowSettings());
            yield return Step("Hộp thoại", () => ConfirmDialog.Show("Kiểm thử?", null));
            yield return Step("AI đoán hình", () => flow.StartMode("ai_guess"), 2f);
            yield return Step("Thách đấu (sảnh)", () => flow.StartMode("duel"), 2f);
            yield return Step("Bộ sưu tập 3D", () => flow.StartMode("collection"), 1.5f);
            yield return Step("Menu chính", () => flow.ShowMainMenu());
            Finish(null);
        }

        IEnumerator Step(string name, Action act, float wait = 0.8f)
        {
            int before = _errors;
            try { act(); }
            catch (Exception e) { Debug.LogException(e); }
            yield return new WaitForSeconds(wait);
            Debug.Log($"[SMOKE] {name}: {(_errors == before ? "OK" : "LỖI")}");
            yield return Shot(name);
        }

        /// <summary>
        /// Hai object anh em cùng tên = code không tìm thấy object có sẵn nên tạo thêm (gắn vào scene thất bại).
        /// </summary>
        static void ReportDuplicates(Transform root)
        {
            int dup = 0;
            var sb = new System.Text.StringBuilder();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var names = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < t.childCount; i++)
                {
                    var n = t.GetChild(i).name;
                    if (!names.Add(n)) { dup++; if (dup <= 10) sb.Append($" {t.name}/{n}"); }
                }
            }
            Debug.Log($"[SMOKE] Object trùng tên dưới UIRoot: {dup}{sb}");
        }

        int _shot;

        /// <summary>Chụp màn hình khi có tham số -airdrawShots &lt;thư mục&gt;.</summary>
        IEnumerator Shot(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-airdrawShots");
            if (i < 0 || i + 1 >= args.Length || Application.isBatchMode) yield break;   // batchmode không render
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex == null) yield break;
            var file = System.IO.Path.Combine(args[i + 1], $"{_shot++:00}_{name.Replace(' ', '_').Replace(':', '_')}.png");
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
        }

        void Finish(string fatal)
        {
            if (fatal != null) { Debug.LogError("[SMOKE] " + fatal); }
            Debug.Log($"[SMOKE] XONG — {_errors} lỗi");
            Application.Quit(_errors == 0 ? 0 : 1);
        }
    }
}
