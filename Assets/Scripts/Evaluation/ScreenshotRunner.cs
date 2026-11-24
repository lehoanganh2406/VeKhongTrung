using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VeCuChiTay.Account;
using VeCuChiTay.Core;
using VeCuChiTay.Levels;
using VeCuChiTay.ThreeD;
using VeCuChiTay.UI;

namespace VeCuChiTay.Evaluation
{
    /// <summary>
    /// Chụp ảnh kiểm chứng bố cục responsive: với mỗi thiết bị (độ phân giải + safe area + dpi) GIẢ LẬP qua ScreenInfo,
    /// chuyển hai canvas sang Screen Space - Camera, render camera vào RenderTexture đúng kích thước rồi lưu PNG:
    /// docs/screenshots/&lt;WxH&gt;/&lt;nn_màn&gt;.png. Màn: MainMenu, Settings, ThemeSelect, LevelSelect, Play, PlayResult,
    /// FreeDraw, AiGuess, Duel (trận), DuelResult, DuelLobby, Splash, Onboarding, Welcome, Login, Register,
    /// ParentGate, ForgotPassword, Profile, LinkAccount, Privacy, UpdateRequired.
    /// Chạy: menu AirDraw/Capture Screenshots (Editor, vào Play mode), PlayMode test ScreenshotCapture, hoặc
    /// bản build với tham số -airdrawShots &lt;thư mục&gt;.
    /// </summary>
    public class ScreenshotRunner : MonoBehaviour
    {
        public struct Device
        {
            public string Name;
            public int W, H;
            public float Left, Right, Bottom, Top;   // inset safe area (px)
            public float Dpi;
            public Device(int w, int h, float dpi, float left = 0, float right = 0, float bottom = 0, float top = 0)
            {
                W = w; H = h; Dpi = dpi; Left = left; Right = right; Bottom = bottom; Top = top;
                Name = $"{w}x{h}";
            }
            public Rect Safe => Rect.MinMaxRect(Left, Bottom, W - Right, H - Top);
        }

        /// <summary>
        /// Thiết bị kiểm chứng (ngang): iPad Pro 12.9 (home indicator 20pt @2x), iPad 9.7, Full HD, Android 19.5:9 / 20:9
        /// (lỗ camera bên trái ~100px), iPhone 12/13/14 (tai thỏ 47pt + home 21pt @3x), iPhone Pro Max.
        /// </summary>
        public static readonly Device[] Devices =
        {
            new Device(2732, 2048, 264, 0, 0, 40),
            new Device(2048, 1536, 264),
            new Device(1920, 1080, 96),
            new Device(2340, 1080, 400, 100),
            new Device(2400, 1080, 405, 100),
            new Device(2532, 1170, 460, 141, 141, 63),
            new Device(2778, 1284, 458, 141, 141, 63),
        };

        public static bool Running { get; private set; }
        public static int Errors { get; private set; }
        public static readonly List<string> Written = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            string dir = null;
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-airdrawShots");
            if (i >= 0 && i + 1 < args.Length) dir = args[i + 1];
#if UNITY_EDITOR
            if (dir == null)
            {
                dir = UnityEditor.SessionState.GetString("AirDraw.CaptureDir", "");
                if (dir.Length == 0) dir = null;
                else UnityEditor.SessionState.EraseString("AirDraw.CaptureDir");
            }
#endif
            if (dir == null || FindAnyObjectByType<ScreenshotRunner>() != null) return;
            var go = new GameObject("ScreenshotRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenshotRunner>().StartCoroutine(RunAndQuit(dir));
        }

        static IEnumerator RunAndQuit(string dir)
        {
            yield return Run(dir, null);
            Debug.Log($"[SHOTS] XONG — {Written.Count} ảnh, {Errors} lỗi → {dir}");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(Errors == 0 ? 0 : 1);
#endif
        }

        /// <summary>Chụp toàn bộ (gọi trong Play mode, sau khi scene Main đã nạp).</summary>
        public static IEnumerator Run(string outDir, Device[] devices)
        {
            Running = true;
            Errors = 0;
            Written.Clear();
            void OnLog(string m, string st, LogType t) { if (t == LogType.Exception || t == LogType.Error) Errors++; }
            Application.logMessageReceived += OnLog;
            float t0 = Time.realtimeSinceStartup;
            while (GameScene.Instance == null || GameScene.Instance.Flow == null)
            {
                if (Time.realtimeSinceStartup - t0 > 30f) { Debug.LogError("[SHOTS] Không thấy GameScene"); Running = false; yield break; }
                yield return null;
            }
            for (int k = 0; k < 10; k++) yield return null;
            var gs = GameScene.Instance;
            var flow = gs.Flow;
            var canvases = new List<Canvas>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) canvases.Add(c);
            var cursor = GameObject.Find("CursorScreen");
            if (cursor != null) cursor.SetActive(false);
            var debug = GameObject.Find("DebugPanel");
            if (debug != null) debug.SetActive(false);
            var stage = FindAnyObjectByType<Stage3D>();
            var theme = LevelRepository.Themes.Count > 0 ? LevelRepository.Themes[0] : null;
            var timed = FindAnyObjectByType<TimedDrawUI>();
            var play = FindAnyObjectByType<PlayUI>();

            var screens = new List<(string name, Action show)>
            {
                ("MainMenu", flow.ShowMainMenu),
                ("Settings", () => { flow.ShowMainMenu(); flow.ShowSettings(); }),
                ("ThemeSelect", () => { CloseSettings(); flow.StartChallenge(); }),
                ("LevelSelect", () => { if (theme != null) flow.ShowLevelSelect(theme); }),
                ("Play", () => { if (theme != null) flow.StartLevel(theme.Levels[0]); }),
                ("PlayResult", () => { if (play != null) play.ShowResult(3, "Giỏi quá!", "Độ chính xác 92% · 0 lần vẽ lại", true); }),
                ("FreeDraw", flow.StartFreeDraw),
                ("AiGuess", () => flow.StartMode("ai_guess")),
                ("Duel", () =>
                {
                    flow.ShowMainMenu();
                    var menu = FindAnyObjectByType<MainMenuUI>();
                    if (menu != null) menu.SetVisible(false);   // trong trận thật menu đã ẩn
                    if (timed == null) return;
                    timed.Show("Vẽ: con mèo", true, "Bé Na");
                    timed.OpponentLive.SetStrokes(new List<List<Vector2>> { Circle(new Vector2(500, 500), 300) });
                    timed.SetTimer(14f);
                    timed.SetStatus("Đối thủ đang vẽ…");
                }),
                ("DuelResult", () =>
                {
                    if (timed == null) return;
                    var a = new List<List<Vector2>> { Circle(new Vector2(500, 500), 300) };
                    var b = new List<List<Vector2>> { Circle(new Vector2(500, 450), 250), new List<Vector2> { new Vector2(300, 300), new Vector2(700, 700) } };
                    timed.ShowResult("Bé thắng rồi!", KidPalette.Green, "AI nhận ra bức của bé sau 3.2 giây (91%)\nĐối thủ: 5.8 giây",
                        a, "Bé — 91%", b, "Bé Na — 74%", "Chơi tiếp", "Menu", 0);
                }),
                ("DuelLobby", () => { if (timed != null) timed.Hide(); flow.StartMode("duel"); }),
                // Tài khoản + app (lớp phủ trên menu): hồ sơ là khách của máy chủ giả / thật đang dùng
                ("Splash", () => { flow.ShowMainMenu(); HideAccount(); Find<SplashUI>()?.Show("Đang kết nối máy chủ…"); }),
                ("Onboarding", () => { HideAccount(); Find<OnboardingUI>()?.Show(null); }),
                ("Welcome", () => { HideAccount(); Find<WelcomeUI>()?.Show(); }),
                ("Login", () => { HideAccount(); Find<LoginUI>()?.Show(null); }),
                ("Register", () => { HideAccount(); Find<RegisterUI>()?.Show(false); }),
                ("ParentGate", () => InputDialog.ShowParentGate(() => { })),
                ("ForgotPassword", () => { HideAccount(); Find<ForgotPasswordUI>()?.Show(""); }),
                ("Profile", () => { HideAccount(); Find<ProfileUI>()?.Show(); }),
                ("LinkAccount", () => { HideAccount(); Find<RegisterUI>()?.Show(true); }),
                ("Privacy", () => { HideAccount(); Find<PrivacyUI>()?.Show(); }),
                ("UpdateRequired", () => { HideAccount(); Find<UpdateRequiredUI>()?.Show(new AppConfig { min_version = "2.0.0" }); }),
            };

            // Lọc thiết bị khi xem nhanh: biến môi trường AIRDRAW_SHOT_DEVICES="1920x1080,2048x1536"
            if (devices == null)
            {
                var only = Environment.GetEnvironmentVariable("AIRDRAW_SHOT_DEVICES");
                if (!string.IsNullOrEmpty(only))
                    devices = Array.FindAll(Devices, d => Array.IndexOf(only.Split(','), d.Name) >= 0);
            }
            foreach (var dev in devices ?? Devices)
            {
                ScreenInfo.Simulate(dev.W, dev.H, dev.Safe, dev.Dpi);
                HideAccount();   // màn cuối của thiết bị trước (Cần cập nhật) không được che màn đầu của thiết bị này
                string dir = Path.Combine(outDir, dev.Name);
                Directory.CreateDirectory(dir);
                var rt = new RenderTexture(dev.W, dev.H, 24, RenderTextureFormat.ARGB32);
                for (int s = 0; s < screens.Count; s++)
                {
                    try { screens[s].show(); }
                    catch (Exception e) { Debug.LogException(e); }
                    // Đợi fade 2D↔3D (0.25s ×2) + layout
                    // Đợi hiệu ứng xuất hiện (tween bật ra 0.3s + lần lượt 0.05s), logo Splash vẽ xong, sao bay vào
                    string sn = screens[s].name;
                    float wait = sn == "Splash" ? 2.4f : sn == "PlayResult" || sn == "DuelResult" ? 2.2f : sn == "DuelLobby" ? 1.4f : 1.0f;
                    float tw = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - tw < wait) yield return null;
                    var cam = stage != null && stage.Cam != null && stage.Cam.enabled ? stage.Cam : gs.MainCamera;
                    Bind(canvases, cam, rt);
                    for (int f = 0; f < 3; f++) yield return null;   // SafeArea, CanvasScaler, LayoutGroup, PlayArea cập nhật
                    string file = Path.Combine(dir, $"{s:00}_{screens[s].name}.png");
                    Capture(cam, rt, file);
                    Written.Add(file);
                    Unbind(canvases, cam);
                }
                rt.Release();
                Destroy(rt);
            }
            ScreenInfo.StopSimulation();
            HideAccount();
            CloseSettings();
            if (timed != null) timed.Hide();
            flow.ShowMainMenu();
            if (cursor != null) cursor.SetActive(true);
            Application.logMessageReceived -= OnLog;
            Running = false;
        }

        static T Find<T>() where T : UnityEngine.Object => FindAnyObjectByType<T>(FindObjectsInactive.Include);

        /// <summary>Ẩn mọi màn tài khoản / app / hộp thoại nhập trước khi chụp màn kế.</summary>
        static void HideAccount()
        {
            InputDialog.Close();
            foreach (var s in FindObjectsByType<AccountScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.Hide();
            Find<SplashUI>()?.Hide();
            Find<OnboardingUI>()?.Hide();
            Find<UpdateRequiredUI>()?.Hide();
        }

        static void CloseSettings()
        {
            var s = FindAnyObjectByType<SettingsUI>();
            if (s != null && s.Visible) s.Hide();
        }

        static List<Vector2> Circle(Vector2 c, float r)
        {
            var p = new List<Vector2>();
            for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.PI * 2f; p.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            return p;
        }

        static readonly Dictionary<Canvas, int> SavedOrder = new Dictionary<Canvas, int>();

        static void Bind(List<Canvas> canvases, Camera cam, RenderTexture rt)
        {
            cam.targetTexture = rt;
            foreach (var c in canvases)
            {
                if (c == null) continue;
                SavedOrder[c] = c.sortingOrder;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.5f;
                c.sortingOrder = 5000 + c.sortingOrder;   // trên nét vẽ (2D renderer sắp theo sorting order)
            }
        }

        static void Unbind(List<Canvas> canvases, Camera cam)
        {
            cam.targetTexture = null;
            foreach (var c in canvases)
            {
                if (c == null) continue;
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                if (SavedOrder.TryGetValue(c, out int o)) c.sortingOrder = o;
            }
        }

        static void Capture(Camera cam, RenderTexture rt, string file)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
