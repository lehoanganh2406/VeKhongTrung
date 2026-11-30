using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;
using VeCuChiTay.UI;

namespace VeCuChiTay.Tests
{
    /// <summary>Tiện ích PlayMode: nạp scene, tìm object theo đường dẫn, click qua EventSystem (object trên cùng phải là nút).</summary>
    public static class UiTestUtil
    {
        public const string Ui = "UICanvas/SafeArea/";
        public const string Overlay = "CursorCanvas/SafeArea/";

        /// <summary>
        /// Dữ liệu cục bộ của test (phiên, tiến độ, cài đặt...) nằm ở thư mục RIÊNG trong temporaryCachePath — không bao giờ
        /// ghi đè phiên đăng nhập / tiến độ thật của người dùng Editor. Tự về thư mục thật ở lần Play kế tiếp (LocalStore.ResetRoot).
        /// </summary>
        public static void IsolateData()
        {
            string dir = System.IO.Path.Combine(Application.temporaryCachePath, "VeCuChiTayTests");
            if (LocalStore.Root != dir) LocalStore.Root = dir;
        }

        /// <summary>Backend tài khoản giả + xóa phiên đã lưu (mô phỏng cài app mới).</summary>
        public static void FreshAccounts(bool clearStore = true)
        {
            IsolateData();
            AccountBackendFactory.Override = () => new FakeAccountBackend();
            OnboardingGate.Suppressed = true;   // test luồng menu: bỏ màn hướng dẫn lần đầu
            if (clearStore) { SessionStore.Clear(); LocalStore.Delete(AccountService.ProfileCacheFile); }
            if (AccountService.Instance != null) AccountService.Instance.ResetForTests(new FakeAccountBackend());
        }

        public static IEnumerator LoadMain()
        {
            var old = GameScene.Instance;   // scene cũ còn tồn tại tới cuối khung hình → phải chờ instance MỚI
            SceneManager.LoadScene("Main");
            yield return WaitUntil(() => GameScene.Instance != null && GameScene.Instance != old && GameScene.Instance.Flow != null, 20f, "GameScene chưa sẵn sàng");
            yield return WaitUntil(() =>
            {
                var af = UnityEngine.Object.FindAnyObjectByType<AccountFlow>();
                return af != null && af.Started && !Active(Ui + "SplashScreen/Splash");
            }, 15f, "Khởi động (splash) chưa xong");
            for (int i = 0; i < 5; i++) yield return null;
        }

        /// <summary>Nạp Main và vào game bằng "Chơi ngay" (khách).</summary>
        public static IEnumerator LoadMainAsGuest()
        {
            FreshAccounts();
            yield return LoadMain();
            if (Active(Ui + "WelcomeScreen/Welcome"))
                yield return Click(Ui + "WelcomeScreen/Welcome/Panel/FormScroll/Content/PlayGuestButton");
            float t0 = Time.realtimeSinceStartup;
            while (!(AccountService.Instance.SignedIn && Active(Ui + "MainMenuScreen/MainMenu") && !Active(Ui + "WelcomeScreen/Welcome")))
            {
                if (Time.realtimeSinceStartup - t0 > 10f)
                    Assert.Fail($"Không vào được menu bằng Chơi ngay: state={AccountService.Instance.State}, menu={Active(Ui + "MainMenuScreen/MainMenu")}, " +
                                $"welcome={Active(Ui + "WelcomeScreen/Welcome")}, splash={Active(Ui + "SplashScreen/Splash")}, screen={GameScene.Instance.Flow.CurrentScreen}, " +
                                $"error='{Find(Ui + "WelcomeScreen/Welcome/Panel/FormScroll/Content/ErrorText").GetComponent<UnityEngine.UI.Text>().text}', backend={AccountService.Instance.Backend.GetType().Name}");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.3f);
        }

        public static Transform Find(string path)
        {
            int slash = path.IndexOf('/');
            var root = GameObject.Find(path.Substring(0, slash));
            Assert.IsNotNull(root, "Không thấy " + path.Substring(0, slash));
            var t = root.transform.Find(path.Substring(slash + 1));
            Assert.IsNotNull(t, "Không thấy " + path);
            return t;
        }

        public static bool Active(string path)
        {
            int slash = path.IndexOf('/');
            var root = GameObject.Find(path.Substring(0, slash));
            var t = root != null ? root.transform.Find(path.Substring(slash + 1)) : null;
            return t != null && t.gameObject.activeInHierarchy;
        }

        public static IEnumerator WaitUntil(Func<bool> cond, float timeout, string message)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Time.realtimeSinceStartup - t0 > timeout) Assert.Fail(message + $" (sau {timeout}s)");
                yield return null;
            }
        }

        /// <summary>Cuộn ScrollRect chứa rt để rt nằm giữa vùng nhìn thấy.</summary>
        public static void ScrollIntoView(RectTransform rt)
        {
            var sr = rt.GetComponentInParent<ScrollRect>();
            if (sr == null || sr.content == null) return;
            Canvas.ForceUpdateCanvases();
            var content = sr.content;
            var vp = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            float y = -content.InverseTransformPoint(rt.position).y;   // khoảng cách từ đỉnh content
            float max = Mathf.Max(0f, content.rect.height - vp.rect.height);
            sr.StopMovement();
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y - vp.rect.height * 0.5f, 0f, max));
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Click như người dùng: raycast tại điểm → handler của object trên cùng phải là expected.</summary>
        public static void ClickAt(Vector2 screen, GameObject expected)
        {
            var es = EventSystem.current;
            var ped = new PointerEventData(es) { position = screen, button = PointerEventData.InputButton.Left };
            var results = new List<RaycastResult>();
            es.RaycastAll(ped, results);
            Assert.IsNotEmpty(results, $"Không có UI nào tại {screen} (mong đợi {expected.name})");
            var top = results[0];
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top.gameObject);
            Assert.AreEqual(expected, handler, $"Cú bấm vào '{expected.name}' bị '{top.gameObject.name}' che/nhận thay");
            ped.pointerCurrentRaycast = ped.pointerPressRaycast = top;
            ped.pointerPress = ped.rawPointerPress = handler;
            ped.eligibleForClick = true;
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>Bấm vào object `t` (phải đang hiện) qua EventSystem, chờ 1 khung trước + 2 khung sau.</summary>
        public static IEnumerator Click(Transform t)
        {
            Assert.IsNotNull(t);
            Assert.IsTrue(t.gameObject.activeInHierarchy, t.name + " đang ẩn");
            yield return null;
            ClickAt(UIFactory.ScreenRect((RectTransform)t).center, t.gameObject);
            yield return null;
            yield return null;
        }

        public static IEnumerator Click(string path)
        {
            var t = (RectTransform)Find(path);
            Assert.IsTrue(t.gameObject.activeInHierarchy, path + " đang ẩn");
            ScrollIntoView(t);
            yield return null;   // mỗi khung hình chỉ một nút được kích hoạt
            ClickAt(UIFactory.ScreenRect(t).center, t.gameObject);
            yield return null;
            yield return null;
        }

        public static void Type(string path, string text)
        {
            var f = Find(path).GetComponent<InputField>();
            Assert.IsNotNull(f, path + " không phải InputField");
            f.text = text;
        }
    }
}
