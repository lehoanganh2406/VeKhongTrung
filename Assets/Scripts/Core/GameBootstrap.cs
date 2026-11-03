using UnityEngine;
using VeCuChiTay.Inputs;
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

        void Awake()
        {
            Application.runInBackground = true;   // vẫn nhận UDP khi cửa sổ Unity mất focus
            Application.targetFrameRate = GameConfig.TargetFrameRate;

            MainCamera = SetupCamera();
            SetupInput();
            SetupUI();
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

        void SetupUI()
        {
            UICanvas = UIFactory.CreateCanvas("UICanvas", 10);
            UICanvas.transform.SetParent(transform, false);
            CursorCanvas = UIFactory.CreateCanvas("CursorCanvas", 1000);
            CursorCanvas.transform.SetParent(transform, false);

            var debug = gameObject.AddComponent<DebugOverlay>();
            debug.Build(CursorCanvas);

            var cursor = gameObject.AddComponent<CursorView>();
            cursor.Build(CursorCanvas);
        }
    }
}
