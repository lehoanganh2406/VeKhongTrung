using UnityEngine;
using VeCuChiTay.Audio;
using VeCuChiTay.Challenge;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.Evaluation;
using VeCuChiTay.Inputs;
using VeCuChiTay.Shapes;
using VeCuChiTay.UI;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Component DUY NHẤT cần gắn vào scene (vào một GameObject rỗng).
    /// Lúc chạy tự dựng: camera orthographic, vùng chơi (PlayArea), các nguồn input, manager và toàn bộ giao diện
    /// (đặt trong SafeArea để tránh tai thỏ trên điện thoại).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        public Camera MainCamera { get; private set; }
        public Canvas UICanvas { get; private set; }
        public Canvas CursorCanvas { get; private set; }
        /// <summary>Gốc giao diện nằm trong Screen.safeArea.</summary>
        public RectTransform UIRoot { get; private set; }
        public RectTransform OverlayRoot { get; private set; }
        public HandInput Hand { get; private set; }
        public PlayArea Area { get; private set; }
        public GameFlow Flow { get; private set; }

        void Awake()
        {
            Application.runInBackground = true;   // vẫn nhận UDP khi cửa sổ Unity mất focus
            Application.targetFrameRate = GameConfig.TargetFrameRate;
            QualitySettings.vSyncCount = 0;       // để targetFrameRate có hiệu lực (mobile luôn theo vsync)
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LockLandscape();
            GameConfig.HoldDuration = GameSettings.Current.holdDuration;

            MainCamera = SetupCamera();
            Area = gameObject.AddComponent<PlayArea>();
            Area.Init(MainCamera);
            SetupInput();
            SetupCanvases();
            SetupGame();
        }

        void Start()
        {
            Flow.ShowMainMenu();
        }

        /// <summary>Điện thoại/tablet: chỉ cho phép xoay ngang (LandscapeLeft/Right).</summary>
        static void LockLandscape()
        {
            if (!Application.isMobilePlatform) return;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        /// <summary>Dùng lại camera có sẵn trong scene (nếu có) hoặc tạo mới; ép về orthographic.</summary>
        Camera SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = GameConfig.CameraSize;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameConfig.BackgroundColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }

        void SetupInput()
        {
            var go = new GameObject("Input");
            go.transform.SetParent(transform, false);
            UDPReceiver receiver = null;
            if (!Application.isMobilePlatform)
            {
                receiver = go.AddComponent<UDPReceiver>();
                receiver.StartListening(GameConfig.UdpPort);
            }
            // Nguồn camera trên điện thoại (cần MediaPipeUnityPlugin + define MEDIAPIPE_PLUGIN)
            var mp = go.AddComponent<MediaPipePluginSource>();
            Hand = go.AddComponent<HandInput>();
            Hand.Init(MainCamera, receiver, mp);
            if (Application.isMobilePlatform && mp.IsAvailable && GameSettings.Current.inputMode != InputMode.Pointer)
                mp.StartCamera();
        }

        void SetupCanvases()
        {
            UICanvas = UIFactory.CreateCanvas("UICanvas", 10);
            UICanvas.transform.SetParent(transform, false);
            UIRoot = SafeAreaPanel.Create(UICanvas.transform);
            CursorCanvas = UIFactory.CreateCanvas("CursorCanvas", 1000);
            CursorCanvas.transform.SetParent(transform, false);
            OverlayRoot = SafeAreaPanel.Create(CursorCanvas.transform);
        }

        void SetupGame()
        {
            // --- Thông báo ---
            var toast = ToastUI.Create(OverlayRoot, "Toast", new Vector2(0.5f, 0f), new Vector2(0, 40),
                GameConfig.FontSizeNormal, true);
            var shapeLabel = ToastUI.Create(CursorCanvas.transform, "ShapeLabel", new Vector2(0.5f, 0.5f), Vector2.zero,
                GameConfig.FontSizeLarge, false);

            // --- Vẽ ---
            var drawGo = new GameObject("Drawing");
            drawGo.transform.SetParent(transform, false);
            var drawing = drawGo.AddComponent<DrawingManager>();
            var beautifier = drawGo.AddComponent<ShapeBeautifier>();

            // --- Chế độ Tự do ---
            var toolbar = gameObject.AddComponent<ToolbarUI>();
            toolbar.Build(UIRoot);
            Area.RegisterOccluder(toolbar.Panel);
            var free = drawGo.AddComponent<FreeDrawMode>();

            // --- Vẽ theo mẫu ---
            var challengeGo = new GameObject("Challenge");
            challengeGo.transform.SetParent(transform, false);
            var templateRenderer = challengeGo.AddComponent<TemplateRenderer>();
            var heatmap = challengeGo.AddComponent<HeatmapRenderer>();
            var challengeUI = gameObject.AddComponent<ChallengeUI>();
            challengeUI.Build(UIRoot);
            Area.RegisterOccluder(challengeUI.Hud);
            var challenge = challengeGo.AddComponent<ChallengeManager>();

            // --- Menu, cài đặt + điều phối ---
            Flow = gameObject.AddComponent<GameFlow>();
            var menu = gameObject.AddComponent<MainMenuUI>();
            var settings = gameObject.AddComponent<SettingsUI>();
            menu.Build(UIRoot, Flow.StartFreeDraw, Flow.StartChallenge, Flow.ShowSettings, Flow.Quit);
            free.Init(drawing, toolbar, toast, shapeLabel, beautifier, MainCamera, Flow.ShowMainMenu);
            free.FinishToolbar();
            challenge.Init(drawing, templateRenderer, heatmap, challengeUI, Flow.BackToLevels);
            var themes = gameObject.AddComponent<ThemeSelectUI>();
            themes.Build(UIRoot);
            var levels = gameObject.AddComponent<LevelSelectUI>();
            levels.Build(UIRoot);
            settings.Build(UIRoot);
            Flow.Init(menu, free, challenge, settings, themes, levels);
            settings.AddActionRow("Tiến độ",
                ("Xóa tiến độ", () => ConfirmDialog.Show("Xóa toàn bộ sao và màn đã mở?\nKhông thể hoàn tác!",
                    () => Levels.ProgressData.ResetAll())));
            var teach = gameObject.AddComponent<TeachPanel>();
            teach.Init(UIRoot, free, () => { if (!free.Active) Flow.StartFreeDraw(); });
            settings.AddActionRow("Dạy mẫu chữ",
                ("Mở bảng Dạy mẫu", () => { settings.Hide(); teach.Show(); }),
                ("Xóa mẫu đã dạy", () => ConfirmDialog.Show("Xóa tất cả mẫu chữ/hình đã dạy?",
                    () => Recognition.CustomTemplateStore.Remove(null))));

            // --- Hoàn thiện: âm thanh, hiệu ứng, ghi log đánh giá, bảng kiểm thử F1 ---
            var sfx = gameObject.AddComponent<SoundFX>();
            var burst = challengeGo.AddComponent<StarBurst>();
            var logger = gameObject.AddComponent<EvalLogger>();
            logger.Init(Hand);
            var testPanel = gameObject.AddComponent<RecognitionTestPanel>();
            testPanel.Init(UIRoot, free, Flow, toast);

            DwellButton.AnyClicked += _ => sfx.Click();
            free.GroupRecognized += (r, viaHold) =>
            {
                if (!viaHold) return;
                if (r.IsRecognized) sfx.Ding(); else sfx.Fail();
            };
            challenge.CountdownTick += n => { if (n > 0) sfx.Beep(); else sfx.Go(); };
            challenge.LevelFinished += (level, result, timeUsed) =>
            {
                sfx.Stars(result.Stars);
                if (result.Stars >= 3) burst.Play(StrokeMath.BoundingBox(level.AllPoints()).center);
                logger.LogChallenge(level, result, timeUsed);
            };

            ConfirmDialog.Init(OverlayRoot);

            // --- Debug + con trỏ (luôn nằm trên cùng) ---
            var debug = gameObject.AddComponent<DebugOverlay>();
            debug.Build(OverlayRoot);
            var cursor = gameObject.AddComponent<CursorView>();
            cursor.Build(CursorCanvas);
        }
    }
}
