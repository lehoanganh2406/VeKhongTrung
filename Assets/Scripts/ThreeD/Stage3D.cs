using UnityEngine;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Sân khấu 3D dùng chung (sảnh Thách đấu, Bộ sưu tập): camera phối cảnh riêng đặt xa thế giới 2D (x = 1000),
    /// sàn tròn, ánh sáng giả lập trong shader AirDraw/Toon (không phụ thuộc đèn của URP 2D Renderer).
    /// Khi bật: tắt camera 2D (tiết kiệm GPU trên điện thoại), bật camera 3D; khi tắt thì ngược lại.
    /// Camera xoay nhẹ qua lại quanh tâm (Orbit) hoặc đứng yên.
    /// </summary>
    public class Stage3D : MonoBehaviour
    {
        public static readonly Vector3 Origin = new Vector3(1000f, 0f, 0f);
        public Camera Cam { get; private set; }
        public Transform Root { get; private set; }
        public bool Active { get; private set; }
        public float OrbitAmplitude = 14f;
        public float OrbitSpeed = 0.25f;
        public float Distance = 6.5f;
        public float Height = 2.2f;
        public Vector3 LookOffset = new Vector3(0f, 1.1f, 0f);
        /// <summary>Lệch góc nhìn sang trái (độ) để chừa chỗ cho giao diện bên trái màn hình.</summary>
        public float YawBias = 0f;

        Camera _main;
        float _t;

        public void Init(Camera main)
        {
            _main = main;
            Root = new GameObject("Stage3D").transform;
            Root.SetParent(transform, false);
            Root.position = Origin;
            var camGo = new GameObject("Camera3D");
            camGo.transform.SetParent(Root, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = false;
            Cam.fieldOfView = 40f;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 60f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = UI.KidPalette.SkyTop;   // cùng bầu trời với giao diện 2D
            Cam.depth = 1;
            Cam.enabled = false;
            // Sàn tròn
            var floor = Mesh3D.Create("Floor", Mesh3D.Primitive(PrimitiveType.Cylinder, new Color(0.55f, 0.85f, 0.55f)), Root);
            floor.transform.localScale = new Vector3(9f, 0.05f, 9f);
            floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            Root.gameObject.SetActive(false);
        }

        public void Show()
        {
            Active = true;
            Root.gameObject.SetActive(true);
            Cam.enabled = true;
            if (_main != null) _main.enabled = false;
            _t = 0f;
            UpdateCamera();
        }

        public void Hide()
        {
            Active = false;
            Cam.enabled = false;
            Root.gameObject.SetActive(false);
            if (_main != null) _main.enabled = true;
        }

        void LateUpdate()
        {
            if (!Active) return;
            _t += Time.deltaTime;
            UpdateCamera();
        }

        void UpdateCamera()
        {
            float yaw = YawBias + Mathf.Sin(_t * OrbitSpeed) * OrbitAmplitude;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 target = Origin + LookOffset;
            // Màn hẹp hơn 16:9 (tablet 4:3): lùi camera để giữ bề NGANG khung hình như 16:9 → không cắt hai bên
            float dist = Distance * Mathf.Max(1f, (16f / 9f) / Mathf.Max(0.1f, Cam.aspect));
            Cam.transform.position = target + rot * new Vector3(0f, Height - LookOffset.y, -dist);
            Cam.transform.LookAt(target);
        }
    }
}
