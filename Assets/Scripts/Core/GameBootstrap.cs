using UnityEngine;
using UnityEngine.SceneManagement;
using VeCuChiTay.AI;
using VeCuChiTay.Audio;
using VeCuChiTay.Evaluation;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Khởi tạo các DỊCH VỤ dùng chung, sống xuyên scene (DontDestroyOnLoad) — KHÔNG dựng giao diện:
    /// - Cấu hình ứng dụng (chạy nền, FPS, khóa xoay ngang, không tắt màn hình).
    /// - Input: UDPReceiver (Python tracker trên desktop), camera MediaPipe (điện thoại), HandInput.
    /// - AI: DrawingClassifier (CNN trên thiết bị).
    /// - Âm thanh (SoundFX), ghi log đánh giá (EvalLogger). Dữ liệu lưu (GameSettings, ProgressData,
    ///   CollectionStore...) là lớp tĩnh tự nạp khi dùng lần đầu.
    ///
    /// Đặt trong scene Boot (scene đầu tiên); Start() mở scene Main. Mở thẳng scene Main để chỉnh/Play cũng được:
    /// GameScene gọi GameBootstrap.Ensure() để tự tạo dịch vụ. Scene nào chỉ có GameBootstrap
    /// → nếu chưa sinh scene Main, tự dựng toàn bộ game bằng code như phiên bản trước.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [Tooltip("Scene mở sau khi khởi tạo dịch vụ (phải có trong Build Profiles)")]
        [SerializeField] string firstScene = "Main";

        public HandInput Hand { get; private set; }
        public DrawingClassifier Classifier { get; private set; }
        public SoundFX Sfx { get; private set; }
        public EvalLogger Logger { get; private set; }
        public IMobileCameraSource MobileCamera { get; private set; }
        public Account.AccountService Accounts { get; private set; }
        public Account.ProgressSync Sync { get; private set; }

        bool _autoCreated;

        /// <summary>Lấy dịch vụ; chưa có (Play thẳng từ scene Main) thì tạo.</summary>
        public static GameBootstrap Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameBootstrap (auto)");
            var b = go.AddComponent<GameBootstrap>();
            b._autoCreated = true;
            return b;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            Application.runInBackground = true;   // vẫn nhận UDP khi cửa sổ Unity mất focus
            Application.targetFrameRate = GameConfig.TargetFrameRate;
            QualitySettings.vSyncCount = 0;       // để targetFrameRate có hiệu lực (mobile luôn theo vsync)
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LockLandscape();
            GameConfig.HoldDuration = GameSettings.Current.holdDuration;

            SetupInput();
            SetupServices();
        }

        void Start()
        {
            if (_autoCreated) return;
            var active = SceneManager.GetActiveScene();
            if (FindAnyObjectByType<GameScene>() != null) return;   // scene hiện tại đã có GameScene
            if (!string.IsNullOrEmpty(firstScene) && active.name != firstScene && Application.CanStreamedLevelBeLoaded(firstScene))
            {
                SceneManager.LoadScene(firstScene);
                return;
            }
            // Không có scene Main (chưa chạy AirDraw/Generate Scenes & Prefabs) → dựng mọi thứ bằng code
            Debug.Log("[GameBootstrap] Chưa có scene '" + firstScene + "' trong Build Profiles — dựng giao diện bằng code.");
            new GameObject("Game").AddComponent<GameScene>();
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
            // Nguồn camera + AI nhận diện bàn tay trong app (BlazeHand / Inference Engine; hoặc plugin MediaPipe nếu cài)
            var mp = MobileCameraSourceFactory.Create(go);
            MobileCamera = mp as IMobileCameraSource;
            Hand = go.AddComponent<HandInput>();
            Hand.Init(null, receiver, mp);   // camera đặt sau bởi GameScene (camera nằm trong scene Main)
            // Bật camera (kể cả khi đổi trong Cài đặt):
            //  • điện thoại: chế độ điều khiển khác "Chạm";
            //  • máy tính / Editor: chỉ khi chọn hẳn "Camera (bàn tay)" — chế độ Tự động vẫn dùng tracker Python qua UDP
            //    (tránh hai chương trình cùng giữ webcam). Có cả hai thì UDP được ưu tiên (HandInput.ChooseSource).
            void MaybeStartCamera()
            {
                var mode = GameSettings.Current.inputMode;
                bool want = Application.isMobilePlatform ? mode != InputMode.Pointer : mode == InputMode.Camera;
                if (want && mp.IsAvailable) mp.StartCamera();
            }
            MaybeStartCamera();
            GameSettings.Changed += MaybeStartCamera;
        }

        void SetupServices()
        {
            Sfx = gameObject.AddComponent<SoundFX>();
            Logger = gameObject.AddComponent<EvalLogger>();
            Logger.Init(Hand);
            var aiGo = new GameObject("AI Service");
            aiGo.transform.SetParent(transform, false);
            Classifier = aiGo.AddComponent<DrawingClassifier>();
            Classifier.MaxRatePerSecond = GameConfig.AiMaxRatePerSecond;
            // Tài khoản + đồng bộ tiến độ (Nakama khi có SDK; không có → chỉ khách cục bộ)
            var accGo = new GameObject("Account Service");
            accGo.transform.SetParent(transform, false);
            Accounts = accGo.AddComponent<Account.AccountService>();
            Accounts.Init(Account.AccountBackendFactory.Create());
            Sync = accGo.AddComponent<Account.ProgressSync>();
            Sync.Init(Accounts);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
