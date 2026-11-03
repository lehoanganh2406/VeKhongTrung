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
    /// Lúc chạy tự dựng: camera orthographic, bộ nhận UDP, HandInput, các manager và toàn bộ giao diện.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        public Camera MainCamera { get; private set; }
        public Canvas UICanvas { get; private set; }
        public Canvas CursorCanvas { get; private set; }
        public HandInput Hand { get; private set; }
        public GameFlow Flow { get; private set; }

        void Awake()
        {
            Application.runInBackground = true;   // vẫn nhận UDP khi cửa sổ Unity mất focus
            Application.targetFrameRate = GameConfig.TargetFrameRate;

            MainCamera = SetupCamera();
            SetupInput();
            SetupCanvases();
            SetupGame();
        }

        void Start()
        {
            Flow.ShowMainMenu();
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
            var receiver = go.AddComponent<UDPReceiver>();
            receiver.StartListening(GameConfig.UdpPort);
            Hand = go.AddComponent<HandInput>();
            Hand.Init(MainCamera, receiver);
        }

        void SetupCanvases()
        {
            UICanvas = UIFactory.CreateCanvas("UICanvas", 10);
            UICanvas.transform.SetParent(transform, false);
            CursorCanvas = UIFactory.CreateCanvas("CursorCanvas", 1000);
            CursorCanvas.transform.SetParent(transform, false);
        }

        void SetupGame()
        {
            // --- Thông báo ---
            var toast = ToastUI.Create(CursorCanvas.transform, "Toast", new Vector2(0.5f, 0f), new Vector2(0, 40),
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
            toolbar.Build(UICanvas);
            var free = drawGo.AddComponent<FreeDrawMode>();

            // --- Vẽ theo mẫu ---
            var challengeGo = new GameObject("Challenge");
            challengeGo.transform.SetParent(transform, false);
            var templateRenderer = challengeGo.AddComponent<TemplateRenderer>();
            var heatmap = challengeGo.AddComponent<HeatmapRenderer>();
            var challengeUI = gameObject.AddComponent<ChallengeUI>();
            challengeUI.Build(UICanvas);
            var challenge = challengeGo.AddComponent<ChallengeManager>();

            // --- Menu + điều phối ---
            Flow = gameObject.AddComponent<GameFlow>();
            var menu = gameObject.AddComponent<MainMenuUI>();
            menu.Build(UICanvas, Flow.StartFreeDraw, Flow.StartChallenge, Flow.Quit);
            free.Init(drawing, toolbar, toast, shapeLabel, beautifier, MainCamera, Flow.ShowMainMenu);
            challenge.Init(drawing, templateRenderer, heatmap, challengeUI, Flow.ShowMainMenu);
            Flow.Init(menu, free, challenge);

            // --- Hoàn thiện: âm thanh, hiệu ứng, ghi log đánh giá, bảng kiểm thử F1 ---
            var sfx = gameObject.AddComponent<SoundFX>();
            var burst = challengeGo.AddComponent<StarBurst>();
            var logger = gameObject.AddComponent<EvalLogger>();
            logger.Init(Hand);
            var testPanel = gameObject.AddComponent<RecognitionTestPanel>();
            testPanel.Init(UICanvas, free, Flow, toast);

            DwellButton.AnyClicked += _ => sfx.Click();
            free.StrokeRecognized += (r, viaHold) =>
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

            // --- Debug + con trỏ (luôn nằm trên cùng) ---
            var debug = gameObject.AddComponent<DebugOverlay>();
            debug.Build(CursorCanvas);
            var cursor = gameObject.AddComponent<CursorView>();
            cursor.Build(CursorCanvas);
        }
    }
}
