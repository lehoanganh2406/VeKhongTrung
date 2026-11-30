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
                ("ColorPalette", () =>
                {
                    flow.StartFreeDraw();
                    var tb = FindAnyObjectByType<ToolbarUI>();
                    if (tb != null) tb.SetColorPanelOpen(true);
                }),
                ("BackgroundPicker", () =>
                {
                    var tb = FindAnyObjectByType<ToolbarUI>();
                    if (tb != null) { tb.SetColorPanelOpen(false); tb.SetBackgroundPanelOpen(true); }
                }),
                ("EraserSizes", () =>
                {
                    var tb = FindAnyObjectByType<ToolbarUI>();
                    if (tb != null) tb.SetBackgroundPanelOpen(false);
                    var fd = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fd != null) fd.SetEraser(true);
                    if (tb != null) tb.SetEraserSizePanelOpen(true);
                }),
                ("FreeDrawSky", () =>
                {
                    var tb = FindAnyObjectByType<ToolbarUI>();
                    var fd0 = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fd0 != null) fd0.SetEraser(false);
                    if (tb != null) tb.SetBackgroundPanelOpen(false);
                    var fd = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fd != null && fd.Background != null) fd.Background.Set("sky", save: false);
                }),
                ("FreeDrawFill", () =>
                {
                    // Nhà đơn giản (thân vuông + mái tam giác) đã tô màu bằng thùng sơn
                    var fdf = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fdf == null) return;
                    if (fdf.Background != null) fdf.Background.Set(VeCuChiTay.Drawing.DrawingBackground.None, save: false);
                    var dm = fdf.Drawing;
                    dm.ClearAll();
                    var c = PlayArea.Instance.ContentRect.center;
                    float h = PlayArea.Instance.ContentRect.height * 0.22f;
                    dm.AddStroke(new List<Vector2> { c + new Vector2(-h, -h), c + new Vector2(-h, h * 0.6f), c + new Vector2(h, h * 0.6f), c + new Vector2(h, -h), c + new Vector2(-h, -h) }, GameConfig.Palette[0], 0.14f);
                    dm.AddStroke(new List<Vector2> { c + new Vector2(-h * 1.2f, h * 0.6f), c + new Vector2(0f, h * 1.6f), c + new Vector2(h * 1.2f, h * 0.6f) }, GameConfig.Palette[0], 0.14f);
                    dm.AddStroke(new List<Vector2> { c + new Vector2(-h * 0.3f, -h), c + new Vector2(-h * 0.3f, -h * 0.2f), c + new Vector2(h * 0.3f, -h * 0.2f), c + new Vector2(h * 0.3f, -h) }, GameConfig.Palette[0], 0.14f);
                    fdf.SetFill(true);
                    dm.FillColor = new Color(1f, 0.82f, 0.35f); dm.FillAt(c + new Vector2(-h * 0.6f, 0f));
                    dm.FillColor = new Color(0.93f, 0.36f, 0.33f); dm.FillAt(c + new Vector2(0f, h * 1f));
                    dm.FillColor = new Color(0.55f, 0.36f, 0.2f); dm.FillAt(c + new Vector2(0f, -h * 0.6f));
                    fdf.Toolbar.SetFillColor(dm.FillColor);
                    fdf.Toolbar.SetFillSelected(true);
                }),
                ("FillPalette", () =>
                {
                    var fdp = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fdp != null) fdp.Toolbar.SetFillPanelOpen(true);   // bảng màu tô riêng (có "Không màu")
                }),
                ("Stickers", () =>
                {
                    var fds = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fds == null) return;
                    fds.Toolbar.SetFillPanelOpen(false);
                    var all = VeCuChiTay.Play.Stickers.All();
                    for (int i = 0; i < all.Count && i < 4; i++) ProgressData.UnlockSticker(all[i].Id);   // 4 nhãn đã mở, còn lại khóa
                    var r = PlayArea.Instance.ContentRect;
                    fds.PickSticker(0); fds.Drawing.PlaceSticker(new Vector2(r.xMin + r.width * 0.2f, r.yMax - r.height * 0.25f));
                    fds.PickSticker(2); fds.Drawing.PlaceSticker(new Vector2(r.xMax - r.width * 0.15f, r.yMin + r.height * 0.25f));
                    fds.Toolbar.SetStickerPanelOpen(true);
                }),
                ("Quiz", () =>
                {
                    var fdq = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fdq != null) { fdq.Toolbar.SetFillPanelOpen(false); fdq.SetFill(false); }
                    var kid = FindAnyObjectByType<VeCuChiTay.Play.KidPlayController>();
                    if (theme != null) flow.StartLevel(theme.Levels[0]);   // ẩn Tự do như khi vào từ menu
                    if (theme != null && kid != null) kid.StartQuiz(new List<LevelDefinition> { theme.Levels[2], theme.Levels[0], theme.Levels[1] });
                }),
                ("CameraMode", () =>
                {
                    var tbc = FindAnyObjectByType<ToolbarUI>();
                    if (tbc != null) { tbc.SetColorPanelOpen(false); tbc.SetBackgroundPanelOpen(false); }
                    var fdc = FindAnyObjectByType<VeCuChiTay.Drawing.FreeDrawMode>();
                    if (fdc != null && fdc.Background != null) fdc.Background.Set(GameSettings.Current.freeBackground, save: false);
                    // Điều khiển bằng camera: khung camera góc dưới phải (không lưu cài đặt)
                    GameSettings.Current.inputMode = Inputs.InputMode.Camera;
                    flow.StartFreeDraw();
                }),
                ("AiGuess", () => { GameSettings.Current.inputMode = Inputs.InputMode.Auto; flow.StartMode("ai_guess"); }),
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
                    // Thẻ hình mẫu (mặt mèo: đầu tròn + 2 tai) + nút cục tẩy
                    timed.SetEraserVisible(true);
                    timed.SetEraserSelected(true);          // đang dùng Tẩy, bảng cỡ tẩy mở
                    timed.SetSelectedEraserSize(1);
                    timed.SetEraserSizePanelOpen(true);
                    timed.ShowSample(Resources.Load<Texture2D>("AI/Samples/cat"));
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
                ("DuelSearching", () =>
                {
                    var lobby = FindAnyObjectByType<DuelLobbyUI>();
                    if (lobby == null) return;
                    lobby.ShowSearching();
                    lobby.SetSearchProgress(6.4f);   // "Đang tìm bạn… 7s" (đếm lên)
                }),
                // Tài khoản + app (lớp phủ trên menu): hồ sơ là khách của máy chủ giả / thật đang dùng
                ("Splash", () => { flow.ShowMainMenu(); HideAccount(); Find<SplashUI>()?.Show("Đang kết nối máy chủ…"); }),
                ("Onboarding", () => { HideAccount(); Find<OnboardingUI>()?.Show(null); }),
                ("CameraGuide", () => { HideAccount(); Find<OnboardingUI>()?.ShowCameraGuide(); }),
                ("Welcome", () => { HideAccount(); Find<WelcomeUI>()?.Show(); }),
                ("Login", () => { HideAccount(); Find<LoginUI>()?.Show(null); }),
                ("Register", () => { HideAccount(); Find<RegisterUI>()?.Show(false); }),
                ("RegisterConsent", () => { HideAccount(); var r = Find<RegisterUI>(); if (r != null) { r.Show(false); r.StartCoroutine(ScrollBottomTicked(r)); } }),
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
        /// <summary>Màn Tạo tài khoản cuộn xuống cuối + ô "Bố mẹ đồng ý" đã tích (sau khi Show tự cuộn về đầu).</summary>
        static System.Collections.IEnumerator ScrollBottomTicked(RegisterUI r)
        {
            yield return null;
            yield return null;
            r.Consent = true;
            var sc = r.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            if (sc != null) sc.verticalNormalizedPosition = 0f;
        }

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
            File.WriteAllBytes(file, RenderUtil.ReadPng(rt));
        }
    }
}
