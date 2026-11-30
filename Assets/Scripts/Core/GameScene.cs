using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.AI;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.Evaluation;
using VeCuChiTay.Inputs;
using VeCuChiTay.Online;
using VeCuChiTay.Play;
using VeCuChiTay.Shapes;
using VeCuChiTay.ThreeD;
using VeCuChiTay.UI;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Nối scene Main với logic game. Mọi màn hình / manager là object CÓ SẴN trong scene (instance prefab,
    /// tham chiếu qua [SerializeField] — kéo thả trong Inspector được). Start():
    /// 1) Lấy dịch vụ từ GameBootstrap (input, AI, âm thanh, log).
    /// 2) Trong UIFactory.BindScope(): gọi Build/Init của từng màn hình → code gắn vào object có sẵn
    ///    (giữ bố cục/màu bạn chỉnh trong Editor), chỉ nối sự kiện + tham chiếu; phần còn thiếu thì tạo.
    /// 3) Nối các màn hình với nhau (thứ tự y hệt GameBootstrap cũ → giữ nguyên logic game), mở menu chính.
    /// Ô tham chiếu nào để trống → tự tạo bằng code (scene cũ / chưa sinh scene vẫn chạy).
    ///
    /// Dùng Start (không phải Awake) để Awake/OnEnable của mọi manager trong scene chạy trước Init — giống
    /// thứ tự AddComponent → Init của phiên bản dựng bằng code.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public class GameScene : MonoBehaviour
    {
        [Header("Camera & Canvas")]
        [SerializeField] Camera mainCamera;
        [SerializeField] Canvas uiCanvas;
        [SerializeField] Canvas cursorCanvas;
        [Tooltip("UICanvas/SafeArea — chứa các màn hình")]
        [SerializeField] RectTransform uiRoot;
        [Tooltip("CursorCanvas/SafeArea — thông báo, hộp thoại, debug")]
        [SerializeField] RectTransform overlayRoot;

        [Header("Màn hình (UICanvas/SafeArea)")]
        [SerializeField] ToolbarUI toolbar;
        [SerializeField] PlayUI playUI;
        [SerializeField] MainMenuUI menu;
        [SerializeField] CameraPreviewUI cameraPreview;
        [SerializeField] ThemeSelectUI themes;
        [SerializeField] LevelSelectUI levels;
        [SerializeField] SettingsUI settings;
        [SerializeField] TeachPanel teach;
        [SerializeField] RecognitionTestPanel testPanel;
        [SerializeField] StickerBookUI stickerBook;
        [SerializeField] RectTransform aiLiveGuessScreen = null;
        [SerializeField] TimedDrawUI timedUI;
        [SerializeField] DuelLobbyUI lobby;
        [SerializeField] RectTransform lobby3DScreen = null;
        [SerializeField] RectTransform collectionScreen = null;

        [Header("Tài khoản (UICanvas/SafeArea, trên cùng)")]
        [SerializeField] WelcomeUI welcome;
        [SerializeField] LoginUI login;
        [SerializeField] RegisterUI register;
        [SerializeField] ForgotPasswordUI forgotPassword;
        [SerializeField] ProfileUI profile;
        [SerializeField] PrivacyUI privacy;
        [SerializeField] SplashUI splash;
        [SerializeField] OnboardingUI onboarding;
        [SerializeField] UpdateRequiredUI updateRequired;

        [Header("Lớp phủ (CursorCanvas)")]
        [SerializeField] ToastUI toast;
        [SerializeField] ToastUI shapeLabel;
        [SerializeField] ConfirmDialog confirmDialog;
        [SerializeField] InputDialog inputDialog;
        [SerializeField] DebugOverlay debugOverlay;
        [SerializeField] ScreenFader fader;
        [SerializeField] CursorView cursor;

        [Header("Manager")]
        [SerializeField] PlayArea area;
        [SerializeField] GameFlow flow;
        [SerializeField] DrawingManager drawing;
        [SerializeField] ShapeBeautifier beautifier;
        [SerializeField] FreeDrawMode free;
        [SerializeField] GuideRenderer guide;
        [SerializeField] DemoAnimator demo;
        [SerializeField] Confetti confetti;
        [SerializeField] StarBurst burst;
        [SerializeField] KidPlayController challenge;
        [SerializeField] AiLiveGuess liveGuess;
        [SerializeField] AiGuessController aiGuess;
        [SerializeField] DuelController duel;
        [SerializeField] Stage3D stage;
        [SerializeField] Lobby3D lobby3D;
        [SerializeField] CollectionViewer collection;
        [SerializeField] Account.AccountFlow accountFlow;

        public static GameScene Instance { get; private set; }
        public Camera MainCamera => mainCamera;
        public RectTransform UIRoot => uiRoot;
        public RectTransform OverlayRoot => overlayRoot;
        public GameFlow Flow => flow;
        public PlayArea Area => area;
        public DuelController Duel => duel;
        public CollectionViewer Collection => collection;
        public IArExhibit Ar { get; private set; }

        /// <summary>Thông báo cách đáy (đơn vị canvas): trên thanh công cụ ngang của chế độ Tự do.</summary>
        public const float ToastBottom = 190f;

        /// <summary>Điểm nối cho các phần thêm thẻ menu.</summary>
        public static Action<MainMenuUI> ExtraMenuEntries;

        CollectionItem _arItem;

        void Awake()
        {
            Instance = this;
            GameBootstrap.Ensure();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var services = GameBootstrap.Ensure();
            SetupCamera();
            services.Hand.SetCamera(mainCamera);
            area = Comp(area, "Game");
            area.Init(mainCamera);
            SetupCanvases();
            // Trạng thái màn hình KHÔNG phụ thuộc màn bạn đang bật trong Editor (AirDraw/UI/Show Screen):
            // bật lại mọi host + nội dung trực tiếp, xóa phần tử mẫu "[Preview]"; Build/GameFlow bên dưới
            // tự ẩn/hiện đúng như runtime.
            ResetScreenStates();
            // Màn hình đang ẩn trong scene không nhận sự kiện đổi theme ở Editor → áp theme hiện tại một lượt
            ThemedGraphic.ApplyAll(uiCanvas.gameObject);
            ThemedGraphic.ApplyAll(cursorCanvas.gameObject);
            using (UIFactory.BindScope()) SetupGame(services);
            // Splash → phiên đăng nhập hợp lệ: Menu; chưa: màn Chào mừng
            accountFlow.Begin();
        }

        void ResetScreenStates()
        {
            UIPreviewOnly.RemoveAll(uiCanvas.gameObject);
            UIPreviewOnly.RemoveAll(cursorCanvas.gameObject);
            foreach (var parent in new Transform[] { uiRoot, overlayRoot, cursorCanvas.transform })
            {
                if (parent == null) continue;
                parent.gameObject.SetActive(true);
                for (int i = 0; i < parent.childCount; i++)
                {
                    var host = parent.GetChild(i);
                    if (host == uiRoot || host == overlayRoot) continue;
                    host.gameObject.SetActive(true);
                    for (int k = 0; k < host.childCount; k++) host.GetChild(k).gameObject.SetActive(true);
                }
            }
        }

        // ------------------------------------------------------------------ tìm/tạo object

        Transform Holder(string name)
        {
            if (name == "Game") return transform;
            var t = transform.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        /// <summary>Manager: dùng tham chiếu trong Inspector, không có thì thêm vào object con `holder`.</summary>
        T Comp<T>(T field, string holder) where T : Component
        {
            if (field != null) return field;
            var existing = FindAnyObjectByType<T>();
            if (existing != null) return existing;
            return UIFactory.GetOrAdd<T>(Holder(holder).gameObject);
        }

        /// <summary>Màn hình: dùng tham chiếu, không có thì tìm/tạo object `hostName` (phủ kín) dưới parent.</summary>
        static T Screen<T>(T field, string hostName, Transform parent) where T : Component
        {
            if (field != null) return field;
            return UIFactory.GetOrAdd<T>(Host(null, hostName, parent).gameObject);
        }

        static RectTransform Host(RectTransform field, string hostName, Transform parent)
        {
            if (field != null) return field;
            var t = parent.Find(hostName) as RectTransform;
            if (t != null) return t;
            var rt = UIFactory.CreateRect(parent, hostName);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Camera orthographic cố định (logic vẽ dựa vào kích thước này).</summary>
        void SetupCamera()
        {
            bool created = false;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                mainCamera = go.AddComponent<Camera>();
                created = true;
            }
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = GameConfig.CameraSize;
            mainCamera.transform.position = new Vector3(0f, 0f, -10f);
            mainCamera.transform.rotation = Quaternion.identity;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 100f;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = GameConfig.BackgroundColor;
            // Bầu trời có mây phía sau mọi màn hình 2D (giao diện trẻ em)
            SkyBackdrop.Attach(mainCamera);
            if (FindAnyObjectByType<AudioListener>() == null) mainCamera.gameObject.AddComponent<AudioListener>();
        }

        void SetupCanvases()
        {
            if (uiCanvas == null)
            {
                uiCanvas = UIFactory.CreateCanvas("UICanvas", 10);
                uiCanvas.transform.SetParent(transform, false);
            }
            if (uiRoot == null) uiRoot = SafeAreaPanel.Create(uiCanvas.transform);
            if (cursorCanvas == null)
            {
                cursorCanvas = UIFactory.CreateCanvas("CursorCanvas", 1000);
                cursorCanvas.transform.SetParent(transform, false);
            }
            if (overlayRoot == null) overlayRoot = SafeAreaPanel.Create(cursorCanvas.transform);
            // Canvas co giãn theo tỉ lệ màn hình + nhận cú bấm qua EventSystem (chỉ object trên cùng nhận)
            foreach (var c in new[] { uiCanvas, cursorCanvas })
            {
                if (c.GetComponent<UnityEngine.UI.CanvasScaler>() != null) UIFactory.GetOrAdd<AdaptiveCanvasScaler>(c.gameObject);
                UIFactory.GetOrAdd<UnityEngine.UI.GraphicRaycaster>(c.gameObject);
            }
            if (UnityEngine.EventSystems.EventSystem.current == null && FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
        }

        // ------------------------------------------------------------------ nối logic (giữ thứ tự cũ)

        void SetupGame(GameBootstrap services)
        {
            var cam = mainCamera;
            var sfx = services.Sfx;
            var logger = services.Logger;
            var classifier = services.Classifier;

            // --- Thông báo ---
            toast = ToastUI.Create(toast != null ? toast.transform.parent : overlayRoot, toast != null ? toast.name : "Toast",
                new Vector2(0.5f, 0f), new Vector2(0, ToastBottom), GameConfig.FontSizeNormal, true);
            shapeLabel = ToastUI.Create(shapeLabel != null ? shapeLabel.transform.parent : cursorCanvas.transform,
                shapeLabel != null ? shapeLabel.name : "ShapeLabel", new Vector2(0.5f, 0.5f), Vector2.zero, GameConfig.FontSizeLarge, false);

            // --- Vẽ ---
            drawing = Comp(drawing, "Drawing");
            beautifier = Comp(beautifier, "Drawing");

            // --- Chế độ Tự do ---
            toolbar = Screen(toolbar, "ToolbarScreen", uiRoot);
            toolbar.Build(toolbar.transform);
            area.RegisterOccluder(toolbar.Panel);
            free = Comp(free, "Drawing");

            // --- Bé tập vẽ (chủ đề / màn) ---
            playUI = Screen(playUI, "PlayScreen", uiRoot);
            playUI.Build(playUI.transform);
            area.RegisterOccluder(playUI.Hud);
            if (playUI.SampleCard != null) area.RegisterOccluder(playUI.SampleCard);
            if (playUI.QuizTools != null) area.RegisterOccluder(playUI.QuizTools);
            if (playUI.QuizNav != null) area.RegisterOccluder(playUI.QuizNav);
            guide = Comp(guide, "Play");
            guide.Init(cam);
            // Tờ giấy vẽ trắng (sau nét vẽ) ở các chế độ vẽ
            PaperSheet.Create(guide.transform.parent, drawing, guide);
            demo = Comp(demo, "Play");
            confetti = Comp(confetti, "Play");
            burst = Comp(burst, "Play");
            challenge = Comp(challenge, "Play");

            // --- Menu, cài đặt + điều phối ---
            flow = Comp(flow, "Game");
            menu = Screen(menu, "MainMenuScreen", uiRoot);
            settings = Screen(settings, "SettingsScreen", uiRoot);
            menu.Build(menu.transform, flow.ShowSettings);   // bấm ⚙ mở Cài đặt ngay (không hỏi phụ huynh)
            free.Init(drawing, toolbar, toast, shapeLabel, beautifier, cam, flow.ShowMainMenu);
            challenge.Init(drawing, guide, demo, playUI, beautifier, confetti, burst, toast, flow.BackToLevels);
            themes = Screen(themes, "ThemeSelectScreen", uiRoot);
            themes.Build(themes.transform);
            levels = Screen(levels, "LevelSelectScreen", uiRoot);
            levels.Build(levels.transform);
            settings.Build(settings.transform);
            flow.Init(menu, free, challenge, settings, themes, levels);
            teach = Screen(teach, "TeachScreen", uiRoot);
            teach.Init(teach.transform, free, () => { if (!free.Active) flow.StartFreeDraw(); });
            settings.OpenTeachClicked += teach.Show;
            free.FinishToolbar(() => { if (teach.Visible) teach.Hide(); else teach.Show(); }, () =>
            {
                GameSettings.Current.aiGuess = !GameSettings.Current.aiGuess;
                GameSettings.Current.Save();
                toast.Show(GameSettings.Current.aiGuess ? "AI đoán: BẬT" : "AI đoán: TẮT", 1.2f);
            });

            // --- Hoàn thiện: âm thanh, hiệu ứng, ghi log đánh giá, bảng kiểm thử F1 ---
            testPanel = Screen(testPanel, "RecognitionTestScreen", uiRoot);
            testPanel.Init(testPanel.transform, free, flow, toast);
            DwellButton.AnyClicked += _ => { if (sfx != null) sfx.Click(); Haptics.Tap(); };
            free.GroupRecognized += (r, viaHold) =>
            {
                if (!viaHold || sfx == null) return;
                if (r.IsRecognized) sfx.Ding(); else sfx.Fail();
            };
            challenge.LevelCompleted += (level, stars, score, retries, time) =>
            {
                logger.LogChallenge(level, stars, score, retries, time);
                if (stars >= 1) Haptics.Success();   // rung nhẹ khi đạt sao
            };
            stickerBook = Screen(stickerBook, "StickerBookScreen", uiRoot);
            stickerBook.Build(stickerBook.transform);
            // Khung camera ở góc cho bé thấy tay mình (chế độ điều khiển Camera)
            cameraPreview = Screen(cameraPreview, "CameraPreviewScreen", uiRoot);
            cameraPreview.Build(cameraPreview.transform);
            area.RegisterOccluder(cameraPreview.Card);
            themes.StickersClicked += stickerBook.Show;
            flow.StickerBook = stickerBook;

            // --- AI nhận dạng bức vẽ (CNN trên thiết bị) ---
            liveGuess = Comp(liveGuess, "AI");
            liveGuess.Init(Host(aiLiveGuessScreen, "AiLiveGuessScreen", uiRoot), free);
            timedUI = Screen(timedUI, "TimedDrawScreen", uiRoot);
            timedUI.Build(timedUI.transform);
            area.RegisterOccluder(timedUI.TopBar);
            area.RegisterOccluder(timedUI.SidePanel);
            if (timedUI.SampleCard != null) area.RegisterOccluder(timedUI.SampleCard);
            aiGuess = Comp(aiGuess, "AI");
            aiGuess.Init(drawing, timedUI, toast, confetti, flow.ShowMainMenu);
            flow.RegisterMode("ai_guess", aiGuess.Enter, aiGuess.Exit, () => aiGuess.Current != AiGuessController.State.Inactive);
            aiGuess.RoundFinished += (cat, won, ms, strokes) => logger.LogAiGuess(cat, won, ms, classifier.AverageMs);

            // --- Thách đấu (Nakama / bot offline) ---
            lobby = Screen(lobby, "DuelLobbyScreen", uiRoot);
            lobby.Build(lobby.transform);
            duel = Comp(duel, "AI");
            duel.Init(drawing, timedUI, lobby, toast, confetti, flow.ShowMainMenu);
            if (duel.Network != null)
            {
                lobby.LoadLeaderboard = () => duel.Network.GetLeaderboardAsync(20);
                lobby.LoadHistory = duel.Network.GetHistoryAsync;
            }
            flow.RegisterMode("duel", duel.Enter, duel.Exit, () => duel.Current != DuelController.State.Inactive);
            duel.MatchFinished += (r, myId, ping) =>
            {
                logger.LogDuel(r, myId, ping, classifier.AverageMs);
                if (!r.draw && r.winner == myId) Haptics.Success();
            };
            logger.Cnn = classifier;
            logger.PingProvider = () => duel.LastPingMs;
            UIFactory.GetOrAdd<PerformanceGuard>(gameObject).Init(toast);

            // --- 3D: sân khấu, sảnh Thách đấu, Bộ sưu tập; chuyển cảnh mượt ---
            fader = Screen(fader, "FaderScreen", cursorCanvas.transform);
            fader.Build(fader.transform);
            stage = Comp(stage, "ThreeD");
            stage.Init(cam);
            lobby3D = Comp(lobby3D, "ThreeD");
            lobby3D.Init(stage, Host(lobby3DScreen, "Lobby3DScreen", uiRoot));
            WireDuel3D(duel, lobby3D);
            collection = Comp(collection, "ThreeD");
            collection.Init(stage, Host(collectionScreen, "CollectionScreen", uiRoot), flow.ShowMainMenu);
            flow.RegisterMode("collection", collection.Enter, collection.Exit, () => collection.Active);
            WireCollection(duel, aiGuess, free);

            // --- AR: Triển lãm AR (chỉ khi đã cài AR Foundation và thiết bị hỗ trợ) ---
            Ar = ArExhibitFactory.Create(stage.gameObject);
            collection.SetArAvailable(false);
            if (Ar != null)
            {
                Ar.Init(uiRoot, new[] { uiCanvas, cursorCanvas }, (m, d) => toast.Show(m, d), flow.ShowMainMenu);
                flow.RegisterMode("ar", () => Ar.Enter(_arItem ?? collection.Current), () => { Ar.Exit(); _arItem = null; }, () => Ar.Active);
                collection.ViewInArRequested += item => { _arItem = item; flow.StartMode("ar"); };
            }

            // --- Menu chính: các chế độ chơi ---
            WireMenu();
            if (Ar != null)
                Ar.CheckSupport(ok =>
                {
                    collection.SetArAvailable(ok);
                    menu.SetEntryVisible("ar", ok);
                    if (!ok) Debug.Log("[AR] Thiết bị không hỗ trợ AR — ẩn chế độ Triển lãm AR");
                });

            confirmDialog = Screen(confirmDialog, "ConfirmDialog", overlayRoot);
            confirmDialog.Build(confirmDialog.transform);
            inputDialog = Screen(inputDialog, "InputDialog", overlayRoot);
            inputDialog.Build(inputDialog.transform);
            ToastHub.Target = toast;

            // --- Tài khoản: các màn nằm trên cùng UICanvas ---
            welcome = Screen(welcome, "WelcomeScreen", uiRoot);
            welcome.Build(welcome.transform);
            login = Screen(login, "LoginScreen", uiRoot);
            login.Build(login.transform);
            register = Screen(register, "RegisterScreen", uiRoot);
            register.Build(register.transform);
            forgotPassword = Screen(forgotPassword, "ForgotPasswordScreen", uiRoot);
            forgotPassword.Build(forgotPassword.transform);
            profile = Screen(profile, "ProfileScreen", uiRoot);
            profile.Build(profile.transform);
            privacy = Screen(privacy, "PrivacyScreen", uiRoot);
            privacy.Build(privacy.transform);
            splash = Screen(splash, "SplashScreen", uiRoot);
            splash.Build(splash.transform);
            onboarding = Screen(onboarding, "OnboardingScreen", uiRoot);
            onboarding.Build(onboarding.transform);
            settings.CameraChosen += () => onboarding.ShowCameraGuide();   // Cài đặt → Camera: hướng dẫn chụm / ngón trỏ / xòe tay
            updateRequired = Screen(updateRequired, "UpdateRequiredScreen", uiRoot);
            updateRequired.Build(updateRequired.transform);
            accountFlow = Comp(accountFlow, "Game");
            accountFlow.Init(services.Accounts, flow, menu, splash, welcome, login, register, forgotPassword, profile, privacy);
            // Lần đầu vào game: hướng dẫn cử chỉ (bỏ qua được); app quá cũ: bắt buộc cập nhật
            accountFlow.BeforeMenu = () =>
            {
                if (!OnboardingUI.ShouldShow || Account.OnboardingGate.Suppressed) return false;
                onboarding.Show(() => { flow.ShowMainMenu(); accountFlow.Greet(); });
                return true;
            };
            accountFlow.NeedUpdate = () => updateRequired.Show(services.Accounts.Config);
            flow.BlockBack = () => accountFlow.AnyVisible || InputDialog.Visible || onboarding.Visible || updateRequired.Visible;
            lobby.ProfileClicked += profile.Show;

            // --- Debug + con trỏ (luôn nằm trên cùng) ---
            debugOverlay = Screen(debugOverlay, "DebugScreen", overlayRoot);
            debugOverlay.Build(debugOverlay.transform);
            cursor = Screen(cursor, "CursorScreen", cursorCanvas.transform);
            cursor.Build(cursor.transform);
            cursor.transform.SetAsLastSibling();
        }

        void WireMenu()
        {
            menu.SetAction("free", flow.StartFreeDraw);
            menu.SetAction("kid", flow.StartChallenge);
            menu.SetAction("quiz", () => flow.StartQuiz());
            menu.SetAction("ai_guess", () => flow.StartMode("ai_guess"));
            menu.SetAction("duel", () => flow.StartMode("duel"));
            menu.SetAction("collection", () => flow.StartMode("collection"));
            menu.SetAction("ar", () => flow.StartMode("ar"));
            menu.SetAction("quit", flow.Quit);
            menu.SetEntryVisible("ar", Ar != null);
            // iOS không cho ứng dụng tự thoát
            menu.SetEntryVisible("quit", Application.platform != RuntimePlatform.IPhonePlayer);
            if (menu.Entry("quit") != null) menu.Entry("quit").HoldSeconds = 1f;   // thoát app → phải giữ 1 giây
            ExtraMenuEntries?.Invoke(menu);
            // Thẻ "Thoát" luôn ở cuối
            var quit = menu.Entry("quit");
            if (quit != null) quit.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Sảnh 3D theo trạng thái Thách đấu: sảnh/tìm trận → 3D; vào trận → 2D; kết quả → ăn mừng 3D
        /// (người thắng nhảy, cúp = bức vẽ thắng) ~4 giây rồi về bảng kết quả 2D. Chuyển cảnh bằng ScreenFader.
        /// </summary>
        void WireDuel3D(DuelController duelCtl, Lobby3D lobby3d)
        {
            duelCtl.StateChanged += s =>
            {
                switch (s)
                {
                    case DuelController.State.Lobby:
                        ScreenFader.Instance.Fade(() => lobby3d.ShowLobby(GameSettings.Current.playerName));
                        break;
                    case DuelController.State.Searching:
                        lobby3d.ShowSearching();
                        break;
                    case DuelController.State.Playing:
                        if (lobby3d.Visible) ScreenFader.Instance.Fade(lobby3d.Hide);
                        break;
                    case DuelController.State.Inactive:
                        lobby3d.Hide();
                        break;
                }
            };
            duelCtl.Celebrate = (r, myId, showUi) =>
            {
                var me = r.Find(myId);
                var opp = me != null ? r.Other(me.userId) : null;
                int winner = r.draw ? -1 : (me != null && r.winner == me.userId ? 0 : 1);
                var trophy = DuelJson.ToPoints(winner == 1 && opp != null ? opp.strokes : me?.strokes);
                StartCoroutine(Celebration(lobby3d, me?.name ?? "Bé", opp?.name ?? "Đối thủ", winner, trophy, showUi));
                return true;
            };
        }

        IEnumerator Celebration(Lobby3D lobby3d, string me, string opp, int winner, List<List<Vector2>> trophy, Action showUi)
        {
            ScreenFader.Instance.Fade(() => lobby3d.ShowResult(me, opp, winner, trophy));
            float t = 0f;
            yield return new WaitForSeconds(0.6f);
            // Xem ăn mừng ~4 giây (chạm để bỏ qua)
            while (t < 4f && !InputCompat.PointerDown) { t += Time.deltaTime; yield return null; }
            ScreenFader.Instance.Fade(() => { lobby3d.Hide(); showUi(); });
        }

        /// <summary>Tự lưu bức vẽ vào Bộ sưu tập 3D.</summary>
        void WireCollection(DuelController duelCtl, AiGuessController guessCtl, FreeDrawMode freeMode)
        {
            duelCtl.MatchFinished += (r, myId, ping) =>
            {
                var me = r.Find(myId);
                var opp = me != null ? r.Other(me.userId) : null;
                if (me == null || me.strokes.Count == 0) return;
                string res = r.draw ? "Hòa" : r.winner == me.userId ? "Thắng" : "Cố lên";
                CollectionStore.Add(Capitalize(r.prompt?.vi), "duel", $"Thách đấu — {res} {opp?.name}", DuelJson.ToPoints(me.strokes));
            };
            guessCtl.RoundFinished += (cat, won, ms, strokes) =>
            {
                if (!won) return;
                CollectionStore.Add(Capitalize(AiCategories.Vi(cat)), "ai_guess", $"AI đoán đúng sau {ms / 1000f:0.0}s",
                    StrokeSpace.ToNet(strokes, area.ContentRect));
            };
            freeMode.DrawingSaved += strokes =>
                CollectionStore.Add("Tranh tự do", "free", "Lưu từ chế độ Tự do", StrokeSpace.ToNet(strokes, area.WorldRect));
        }

        static string Capitalize(string s) => string.IsNullOrEmpty(s) ? "Bức vẽ" : char.ToUpper(s[0]) + s.Substring(1);
    }
}
