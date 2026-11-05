using UnityEngine;
using VeCuChiTay.AI;
using VeCuChiTay.Audio;
using VeCuChiTay.Challenge;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.Evaluation;
using VeCuChiTay.Inputs;
using VeCuChiTay.Online;
using VeCuChiTay.Play;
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
        public DuelController Duel { get; private set; }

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
            var mp = MobileCameraSourceFactory.Create(go);
            Hand = go.AddComponent<HandInput>();
            Hand.Init(MainCamera, receiver, mp);
            // Điện thoại: bật camera khi chế độ điều khiển không phải "Chạm" (kể cả khi đổi trong Cài đặt)
            void MaybeStartCamera()
            {
                if (Application.isMobilePlatform && mp.IsAvailable && GameSettings.Current.inputMode != InputMode.Pointer)
                    mp.StartCamera();
            }
            MaybeStartCamera();
            GameSettings.Changed += MaybeStartCamera;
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

            // --- Bé tập vẽ (chủ đề / màn) ---
            var playGo = new GameObject("Play");
            playGo.transform.SetParent(transform, false);
            var playUI = gameObject.AddComponent<PlayUI>();
            playUI.Build(UIRoot);
            Area.RegisterOccluder(playUI.Hud);
            var guide = playGo.AddComponent<GuideRenderer>();
            guide.Init(MainCamera, playUI.LabelLayer);
            var demo = playGo.AddComponent<DemoAnimator>();
            var confetti = playGo.AddComponent<Confetti>();
            var burst = playGo.AddComponent<StarBurst>();
            var challenge = playGo.AddComponent<KidPlayController>();

            // --- Menu, cài đặt + điều phối ---
            Flow = gameObject.AddComponent<GameFlow>();
            var menu = gameObject.AddComponent<MainMenuUI>();
            var settings = gameObject.AddComponent<SettingsUI>();
            menu.Build(UIRoot, Flow.ShowSettings);
            free.Init(drawing, toolbar, toast, shapeLabel, beautifier, MainCamera, Flow.ShowMainMenu);
            challenge.Init(drawing, guide, demo, playUI, beautifier, confetti, burst, toast, Flow.BackToLevels);
            var themes = gameObject.AddComponent<ThemeSelectUI>();
            themes.Build(UIRoot);
            var levels = gameObject.AddComponent<LevelSelectUI>();
            levels.Build(UIRoot);
            settings.Build(UIRoot);
            Flow.Init(menu, free, challenge, settings, themes, levels);
            settings.AddChoiceRow("Độ khó", new[] { "Dễ", "Vừa", "Khó" },
                () => (int)GameSettings.Current.difficulty,
                i => { GameSettings.Current.difficulty = (Difficulty)i; GameSettings.Current.Save(); });
            settings.AddActionRow("Tiến độ",
                ("Xóa tiến độ", () => ConfirmDialog.Show("Xóa toàn bộ sao và màn đã mở?\nKhông thể hoàn tác!",
                    () => Levels.ProgressData.ResetAll())));
            var teach = gameObject.AddComponent<TeachPanel>();
            teach.Init(UIRoot, free, () => { if (!free.Active) Flow.StartFreeDraw(); });
            free.FinishToolbar(() => { if (teach.Visible) teach.Hide(); else teach.Show(); }, () =>
            {
                GameSettings.Current.aiGuess = !GameSettings.Current.aiGuess;
                GameSettings.Current.Save();
                toast.Show(GameSettings.Current.aiGuess ? "AI đoán: BẬT" : "AI đoán: TẮT", 1.2f);
            });
            settings.AddActionRow("Dạy mẫu chữ",
                ("Mở bảng Dạy mẫu", () => { settings.Hide(); teach.Show(); }),
                ("Xóa mẫu đã dạy", () => ConfirmDialog.Show("Xóa tất cả mẫu chữ/hình đã dạy?",
                    () => Recognition.CustomTemplateStore.Remove(null))));

            // --- Hoàn thiện: âm thanh, hiệu ứng, ghi log đánh giá, bảng kiểm thử F1 ---
            var sfx = gameObject.AddComponent<SoundFX>();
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
            challenge.LevelCompleted += (level, stars, score, retries, time) => logger.LogChallenge(level, stars, score, retries, time);
            var stickerBook = gameObject.AddComponent<StickerBookUI>();
            stickerBook.Build(UIRoot);
            themes.StickersClicked += stickerBook.Show;
            Flow.StickerBook = stickerBook;

            // --- AI nhận dạng bức vẽ (CNN trên thiết bị) ---
            var aiGo = new GameObject("AI");
            aiGo.transform.SetParent(transform, false);
            var classifier = aiGo.AddComponent<DrawingClassifier>();
            classifier.MaxRatePerSecond = GameConfig.AiMaxRatePerSecond;
            var liveGuess = aiGo.AddComponent<AiLiveGuess>();
            liveGuess.Init(UIRoot, free);
            var timedUI = gameObject.AddComponent<TimedDrawUI>();
            timedUI.Build(UIRoot);
            Area.RegisterOccluder(timedUI.TopBar);
            Area.RegisterOccluder(timedUI.SidePanel);
            var aiGuess = aiGo.AddComponent<AiGuessController>();
            aiGuess.Init(drawing, timedUI, toast, confetti, Flow.ShowMainMenu);
            Flow.RegisterMode("ai_guess", aiGuess.Enter, aiGuess.Exit, () => aiGuess.Current != AiGuessController.State.Inactive);
            aiGuess.RoundFinished += (cat, won, ms, strokes) => logger.LogAiGuess(cat, won, ms, classifier.AverageMs);
            settings.AddChoiceRow("AI đoán khi vẽ tự do", new[] { "Bật", "Tắt" },
                () => GameSettings.Current.aiGuess ? 0 : 1,
                i => { GameSettings.Current.aiGuess = i == 0; GameSettings.Current.Save(); });

            // --- Thách đấu (Nakama / bot offline) ---
            var lobby = gameObject.AddComponent<DuelLobbyUI>();
            lobby.Build(UIRoot);
            var duel = aiGo.AddComponent<DuelController>();
            duel.Init(drawing, timedUI, lobby, toast, confetti, Flow.ShowMainMenu);
            if (duel.Network != null)
            {
                lobby.LoadLeaderboard = () => duel.Network.GetLeaderboardAsync(20);
                lobby.LoadHistory = duel.Network.GetHistoryAsync;
            }
            Flow.RegisterMode("duel", duel.Enter, duel.Exit, () => duel.Current != DuelController.State.Inactive);
            duel.MatchFinished += (r, myId, ping) => logger.LogDuel(r, myId, ping, classifier.AverageMs);
            Duel = duel;
            settings.AddTextRow("Máy chủ Thách đấu",
                () => $"{GameSettings.Current.serverHost}:{GameSettings.Current.serverPort}",
                v =>
                {
                    var parts = v.Trim().Split(':');
                    if (parts.Length >= 1 && parts[0].Length > 0) GameSettings.Current.serverHost = parts[0];
                    if (parts.Length >= 2 && int.TryParse(parts[1], out int port)) GameSettings.Current.serverPort = port;
                    GameSettings.Current.Save();
                });
            settings.AddChoiceRow("Độ khó bot", new[] { "Dễ", "Vừa", "Khó" },
                () => GameSettings.Current.botDifficulty == "easy" ? 0 : GameSettings.Current.botDifficulty == "hard" ? 2 : 1,
                i => { GameSettings.Current.botDifficulty = i == 0 ? "easy" : i == 2 ? "hard" : "normal"; GameSettings.Current.Save(); });



            // --- Menu chính: các chế độ chơi ---
            BuildMenuEntries(menu, aiGuess);

            ConfirmDialog.Init(OverlayRoot);

            // --- Debug + con trỏ (luôn nằm trên cùng) ---
            var debug = gameObject.AddComponent<DebugOverlay>();
            debug.Build(OverlayRoot);
            var cursor = gameObject.AddComponent<CursorView>();
            cursor.Build(CursorCanvas);
        }

        /// <summary>Thẻ chế độ chơi ở menu chính (Phase sau thêm Thách đấu, Bộ sưu tập 3D, AR).</summary>
        void BuildMenuEntries(MainMenuUI menu, AiGuessController aiGuess)
        {
            menu.AddEntry("Tự do", "palette", UITheme.Bright[4], Flow.StartFreeDraw);
            menu.AddEntry("Bé tập vẽ", "letter", UITheme.Bright[3], Flow.StartChallenge);
            menu.AddEntry("AI đoán hình", "ai", UITheme.Bright[5], () => Flow.StartMode("ai_guess"));
            menu.AddEntry("Thách đấu", "duel", UITheme.Bright[1], () => Flow.StartMode("duel"));
            ExtraMenuEntries?.Invoke(menu);
            // iOS không cho ứng dụng tự thoát
            if (Application.platform != RuntimePlatform.IPhonePlayer)
                menu.AddEntry("Thoát", "close", UITheme.Bright[0], Flow.Quit);
        }

        /// <summary>Điểm nối cho các phần thêm thẻ menu.</summary>
        public static System.Action<MainMenuUI> ExtraMenuEntries;
    }
}
