using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VeCuChiTay.AI;
using VeCuChiTay.Core;
using VeCuChiTay.Evaluation;
using VeCuChiTay.UI;

namespace VeCuChiTay.Tests
{
    /// <summary>
    /// PlayMode: nạp scene Main, bấm nút bằng cách giả lập click qua EventSystem — raycast tại tâm nút, object TRÊN CÙNG
    /// phải chính là nút đó (không bị lớp nào che), rồi gửi pointerDown/Up/Click như chuột thật.
    /// </summary>
    public class MenuNavigationTests
    {
        const string Ui = "UICanvas/SafeArea/";

        [UnitySetUp]
        public IEnumerator LoadMain()
        {
            FakeAccountBackend.Reset();
            yield return UiTestUtil.LoadMainAsGuest();   // có tài khoản: vào game bằng "Chơi ngay" (máy chủ giả)
            Assert.IsNotNull(EventSystem.current, "Scene Main phải có EventSystem");
        }

        // ------------------------------------------------------------------ tiện ích

        static Transform Find(string path)
        {
            int slash = path.IndexOf('/');
            var root = GameObject.Find(path.Substring(0, slash));
            Assert.IsNotNull(root, "Không thấy " + path.Substring(0, slash));
            var t = root.transform.Find(path.Substring(slash + 1));
            Assert.IsNotNull(t, "Không thấy " + path);
            return t;
        }

        static bool Active(string path) => Find(path).gameObject.activeInHierarchy;

        static IEnumerator WaitUntil(Func<bool> cond, float timeout, string message)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Time.realtimeSinceStartup - t0 > timeout) Assert.Fail(message + $" (sau {timeout}s)");
                yield return null;
            }
        }

        /// <summary>Click như người dùng: raycast tại điểm → handler của object trên cùng phải là target.</summary>
        static void ClickAt(Vector2 screen, GameObject expected)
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

        static IEnumerator Click(string path)
        {
            var t = (RectTransform)Find(path);
            Assert.IsTrue(t.gameObject.activeInHierarchy, path + " đang ẩn");
            yield return null;   // mỗi khung hình chỉ một nút được kích hoạt
            ClickAt(UIFactory.ScreenRect(t).center, t.gameObject);
            yield return null;
            yield return null;
        }

        static GameScreen Screen => GameScene.Instance.Flow.CurrentScreen;

        /// <summary>Bấm ⚙ → cổng phụ huynh (a × b) hiện ra → trả lời đúng → Cài đặt mở.</summary>
        IEnumerator OpenSettingsThroughParentGate()
        {
            yield return Click(Ui + "MainMenuScreen/MainMenu/SettingsButton");
            Assert.IsTrue(InputDialog.Visible, "Bấm ⚙ phải hỏi cổng phụ huynh trước");
            Assert.IsFalse(Active(Ui + "SettingsScreen/Settings"), "Chưa qua cổng phụ huynh thì chưa mở Cài đặt");
            InputDialog.Answer(InputDialog.ExpectedAnswer);
            yield return null;
        }

        // ------------------------------------------------------------------ test

        [UnityTest]
        public IEnumerator Settings_OpenThenClose_ReturnsToMainMenu()
        {
            Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"), "Menu chính phải hiện lúc đầu");
            yield return OpenSettingsThroughParentGate();
            Assert.IsTrue(Active(Ui + "SettingsScreen/Settings"), "Bấm ⚙ phải mở Cài đặt");

            // Nút Đóng nằm đúng chỗ nút ⚙ của menu bên dưới → phải nhận được cú bấm
            yield return Click(Ui + "SettingsScreen/Settings/Panel/CloseButton");
            Assert.IsFalse(Active(Ui + "SettingsScreen/Settings"), "Bấm Đóng phải đóng Cài đặt");
            Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"), "Đóng Cài đặt phải quay về menu chính");
            Assert.AreEqual(GameScreen.MainMenu, Screen);

            // Bấm ra vùng tối bên ngoài bảng cũng đóng
            yield return OpenSettingsThroughParentGate();
            Assert.IsTrue(Active(Ui + "SettingsScreen/Settings"));
            var backdrop = Find(Ui + "SettingsScreen/Settings/Backdrop").gameObject;   // nền tối ngoài bảng
            yield return null;
            ClickAt(new Vector2(UnityEngine.Screen.width * 0.02f, UnityEngine.Screen.height * 0.5f), backdrop);
            yield return null;
            Assert.IsFalse(Active(Ui + "SettingsScreen/Settings"), "Bấm ra ngoài bảng phải đóng Cài đặt");
            Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"));
        }

        static readonly (string entry, string back, GameScreen screen, string extra)[] Modes =
        {
            ("Mode_FreeDraw", "ToolbarScreen/Toolbar/Menu", GameScreen.FreeDraw, null),
            ("Mode_KidDraw", "ThemeSelectScreen/ThemeSelect/BackButton", GameScreen.ThemeSelect, null),
            ("Mode_AiGuess", "TimedDrawScreen/TimedDraw/TopBar/BackButton", GameScreen.Extra, "ai_guess"),
            ("Mode_Duel", "DuelLobbyScreen/DuelLobby/BackButton", GameScreen.Extra, "duel"),
            ("Mode_Collection3D", "CollectionScreen/CollectionUI/BackButton", GameScreen.Extra, "collection"),
        };

        [UnityTest]
        public IEnumerator MainMenu_EveryEntry_OpensAndReturns()
        {
            // AI đoán hình cần model đã nạp
            yield return WaitUntil(() => DrawingClassifier.Instance != null && DrawingClassifier.Instance.IsReady, 30f, "Model AI chưa nạp");
            var flow = GameScene.Instance.Flow;
            foreach (var m in Modes)
            {
                Assert.IsTrue(Active(Ui + "MainMenuScreen/MainMenu"), "Phải đang ở menu chính trước khi bấm " + m.entry);
                yield return Click(Ui + "MainMenuScreen/MainMenu/ModeGrid/" + m.entry);
                yield return WaitUntil(() => Screen == m.screen && (m.extra == null || flow.CurrentExtra == m.extra), 3f,
                    $"Bấm {m.entry} không vào được chế độ {m.screen}/{m.extra}");
                Assert.IsFalse(Active(Ui + "MainMenuScreen/MainMenu"), m.entry + ": menu chính phải ẩn");
                // Chờ chuyển cảnh (fade 2D↔3D) rồi bấm nút quay lại của chế độ
                yield return WaitUntil(() => Active(Ui + m.back), 3f, $"{m.entry}: không thấy nút quay lại {m.back}");
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Click(Ui + m.back);
                yield return WaitUntil(() => Screen == GameScreen.MainMenu && Active(Ui + "MainMenuScreen/MainMenu"), 3f,
                    $"{m.entry}: bấm {m.back} không quay về menu chính");
                yield return new WaitForSecondsRealtime(0.6f);
            }
        }

        [UnityTest]
        public IEnumerator Settings_ConfirmDialog_ButtonsWork()
        {
            yield return OpenSettingsThroughParentGate();
            yield return Click(Ui + "SettingsScreen/Settings/Panel/RowScroll/Content/Row_Progress/ResetProgressButton");
            Assert.IsTrue(Active("CursorCanvas/SafeArea/ConfirmDialog/ConfirmRoot"), "Phải hiện hộp thoại xác nhận");
            yield return Click("CursorCanvas/SafeArea/ConfirmDialog/ConfirmRoot/Panel/Buttons/NoButton");
            Assert.IsFalse(Active("CursorCanvas/SafeArea/ConfirmDialog/ConfirmRoot"), "Hủy phải đóng hộp thoại");
            Assert.IsTrue(Active(Ui + "SettingsScreen/Settings"), "Hủy không được đóng Cài đặt");
            yield return Click(Ui + "SettingsScreen/Settings/Panel/CloseButton");
            Assert.IsFalse(Active(Ui + "SettingsScreen/Settings"));
        }

        /// <summary>Chụp ảnh kiểm chứng 7 độ phân giải → docs/screenshots (chỉ chạy khi gọi tên).</summary>
        [UnityTest, Explicit, Category("Screenshots"), Timeout(1200000)]   // 22 màn × 7 thiết bị, chờ hiệu ứng ~1 s/màn
        public IEnumerator ScreenshotCapture()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "screenshots"));
            yield return ScreenshotRunner.Run(dir, null);
            Assert.AreEqual(0, ScreenshotRunner.Errors, "Có lỗi khi chụp ảnh");
            Assert.Greater(ScreenshotRunner.Written.Count, 0);
        }
    }
}
