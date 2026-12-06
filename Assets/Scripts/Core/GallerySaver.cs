using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Lưu một file ảnh (PNG đã ghi sẵn) vào thư viện ảnh của máy để bé / bố mẹ mở ra xem, gửi đi:
    /// - iOS: Assets/Plugins/iOS/VcctGallerySaver.mm → app Ảnh (Photos), chỉ xin quyền “thêm ảnh”
    ///   (NSPhotoLibraryAddUsageDescription — IosInfoPlistPostprocessor ghi vào Info.plist, kèm Photos.framework).
    /// - Android: Assets/Plugins/Android/VcctGallerySaver.java → Pictures/LopVeCuaBe (Android 10+ qua MediaStore, không cần
    ///   quyền; Android 7–9 cần WRITE_EXTERNAL_STORAGE — lần đầu hiện hộp thoại xin quyền, bé bấm Lưu lại một lần nữa).
    /// - Editor / nền tảng khác: không làm gì (file vẫn nằm trong persistentDataPath).
    /// </summary>
    public class GallerySaver : MonoBehaviour
    {
        public enum Result { Saved, NeedPermission, Denied, Failed, Unsupported }

        public const string Album = "LopVeCuaBe";
        const string ObjectName = "VcctGallerySaver";
        static GallerySaver _instance;
        static Action<Result> _pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; _pending = null; }

        public static bool IsSupported =>
            Application.platform == RuntimePlatform.IPhonePlayer || Application.platform == RuntimePlatform.Android;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void _VCCT_SaveToPhotos(string path, string gameObject, string method);
#endif

        /// <summary>Lưu file ảnh vào thư viện ảnh; done nhận kết quả (luôn trên main thread).</summary>
        public static void Save(string path, Action<Result> done)
        {
            if (string.IsNullOrEmpty(path) || !IsSupported) { done?.Invoke(Result.Unsupported); return; }
            if (_pending != null) { done?.Invoke(Result.Failed); return; }   // đang lưu ảnh trước
            try
            {
#if UNITY_IOS && !UNITY_EDITOR
                Ensure();
                _pending = done;
                _VCCT_SaveToPhotos(path, ObjectName, nameof(OnSaved));
#elif UNITY_ANDROID && !UNITY_EDITOR
                string r;
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var saver = new AndroidJavaClass("com.iuh.vecuchitay.VcctGallerySaver"))
                    r = saver.CallStatic<string>("save", activity, path, Album);
                done?.Invoke(Parse(r));
#else
                done?.Invoke(Result.Unsupported);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GallerySaver] " + e.Message);
                _pending = null;
                done?.Invoke(Result.Failed);
            }
        }

        /// <summary>Câu báo cho bé sau khi lưu (null = không cần báo thêm).</summary>
        public static string Message(Result r) => r switch
        {
            Result.Saved => "Đã lưu tranh vào Ảnh của máy",
            Result.NeedPermission => "Hãy bấm Cho phép, rồi bấm Lưu ảnh lần nữa",
            Result.Denied => "Chưa được phép lưu vào Ảnh — bố mẹ bật quyền Ảnh cho ứng dụng trong Cài đặt",
            Result.Failed => "Không lưu được vào Ảnh của máy (tranh vẫn có trong Bộ sưu tập)",
            _ => null,
        };

        static Result Parse(string r) => r switch
        {
            "ok" => Result.Saved,
            "permission" => Result.NeedPermission,
            "denied" => Result.Denied,
            _ => Result.Failed,
        };

        static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GallerySaver>();
        }

        /// <summary>Plugin iOS gọi qua UnitySendMessage: "ok" | "denied" | "error".</summary>
        void OnSaved(string r)
        {
            var cb = _pending;
            _pending = null;
            cb?.Invoke(Parse(r));
        }
    }
}
