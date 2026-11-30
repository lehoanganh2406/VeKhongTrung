using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Chọn một ảnh trong thư viện ảnh của máy (không cần plugin ngoài):
    /// - iOS: Assets/Plugins/iOS/VcctImagePicker.mm (UIImagePickerController — không cần xin quyền Ảnh từ iOS 11).
    /// - Android: Assets/Plugins/Android/VcctImagePicker.java (Intent ACTION_GET_CONTENT qua Fragment ẩn).
    /// - Unity Editor: hộp thoại mở file.
    /// Hai plugin gốc đều thu nhỏ ảnh (cạnh dài ≤ maxSize), xoay theo EXIF rồi ghi JPEG tạm, trả đường dẫn qua
    /// UnitySendMessage → OnPicked. Hủy chọn → callback(null). Chỉ một yêu cầu tại một thời điểm.
    /// </summary>
    public class NativeImagePicker : MonoBehaviour
    {
        const string ObjectName = "VcctImagePicker";
        static NativeImagePicker _instance;
        static Action<string> _pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            _pending = null;
        }

        /// <summary>Nền tảng hiện tại có chọn ảnh được không.</summary>
        public static bool IsSupported =>
            Application.isEditor || Application.platform == RuntimePlatform.IPhonePlayer
                                 || Application.platform == RuntimePlatform.Android;

        public static bool Busy => _pending != null;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void _VCCT_PickImage(string gameObject, string method, int maxSize);
#endif

        /// <summary>Mở bộ chọn ảnh; done(đường dẫn file ảnh) hoặc done(null) khi hủy / lỗi.</summary>
        public static void Pick(Action<string> done, int maxSize = 2048, string title = "Chọn ảnh")
        {
            if (_pending != null) return;   // đang mở bộ chọn
            _pending = done;
            Ensure();
            try
            {
#if UNITY_EDITOR
                Deliver(UnityEditor.EditorUtility.OpenFilePanel(title, "", "png,jpg,jpeg"));
#elif UNITY_IOS
                _VCCT_PickImage(ObjectName, nameof(OnPicked), maxSize);
#elif UNITY_ANDROID
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var picker = new AndroidJavaClass("com.iuh.vecuchitay.VcctImagePicker"))
                    picker.CallStatic("pick", activity, ObjectName, nameof(OnPicked), maxSize);
#else
                Deliver(null);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[NativeImagePicker] " + e.Message);
                Deliver(null);
            }
        }

        static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<NativeImagePicker>();
        }

        /// <summary>Plugin gốc gọi qua UnitySendMessage (chuỗi rỗng = hủy).</summary>
        void OnPicked(string path) => Deliver(path);

        static void Deliver(string path)
        {
            var cb = _pending;
            _pending = null;
            cb?.Invoke(string.IsNullOrEmpty(path) ? null : path);
        }
    }
}
