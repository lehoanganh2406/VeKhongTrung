using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VeCuChiTay.UI;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Tiện ích chỉnh giao diện trong Editor (không cần Play):
    /// - Tự nạp UITheme.asset / UITemplates.asset khi mở Editor → ThemedGraphic, DwellButton, Prefab Mode hiển thị đúng
    ///   màu/font/sprite kể cả khi chưa mở scene nào.
    /// - Menu "AirDraw/UI/Show Screen/&lt;màn&gt;": bật đúng màn đó trong UICanvas (host + nội dung trực tiếp), tắt các màn
    ///   khác, chọn nó trong Hierarchy và frame Scene view. "Show All Off" tắt hết.
    ///   Khi Play, GameScene.ResetScreenStates() đặt lại trạng thái như runtime nên lựa chọn ở đây không ảnh hưởng game.
    /// </summary>
    [InitializeOnLoad]
    public static class UIEditorTools
    {
        static UIEditorTools()
        {
            EditorApplication.delayCall += LoadDefaults;
        }

        static void LoadDefaults()
        {
            if (UIThemeAsset.Active == null)
            {
                var theme = AssetDatabase.LoadAssetAtPath<UIThemeAsset>(SceneGenerator.ThemePath);
                if (theme != null) UIThemeAsset.Active = theme;
            }
            if (UIFactory.Templates == null)
                UIFactory.Templates = AssetDatabase.LoadAssetAtPath<UITemplateLibrary>(SceneGenerator.TemplatesPath);
        }

        const string Menu = "AirDraw/UI/Show Screen/";

        [MenuItem(Menu + "Main Menu", false, 100)] static void S01() => Show("MainMenuScreen");
        [MenuItem(Menu + "Free Draw Toolbar", false, 101)] static void S02() => Show("ToolbarScreen");
        [MenuItem(Menu + "Theme Select", false, 102)] static void S03() => Show("ThemeSelectScreen");
        [MenuItem(Menu + "Level Select", false, 103)] static void S04() => Show("LevelSelectScreen");
        [MenuItem(Menu + "Play HUD + Result", false, 104)] static void S05() => Show("PlayScreen");
        [MenuItem(Menu + "Timed Draw (AI Guess, Duel)", false, 105)] static void S06() => Show("TimedDrawScreen");
        [MenuItem(Menu + "Duel Lobby", false, 106)] static void S07() => Show("DuelLobbyScreen");
        [MenuItem(Menu + "Lobby 3D Labels", false, 107)] static void S08() => Show("Lobby3DScreen");
        [MenuItem(Menu + "Collection 3D", false, 108)] static void S09() => Show("CollectionScreen");
        [MenuItem(Menu + "Settings", false, 109)] static void S10() => Show("SettingsScreen");
        [MenuItem(Menu + "Sticker Book", false, 110)] static void S11() => Show("StickerBookScreen");
        [MenuItem(Menu + "Teach Panel", false, 111)] static void S12() => Show("TeachScreen");
        [MenuItem(Menu + "Recognition Test (F1)", false, 112)] static void S13() => Show("RecognitionTestScreen");
        [MenuItem(Menu + "AI Live Guess", false, 113)] static void S14() => Show("AiLiveGuessScreen");
        [MenuItem(Menu + "Confirm Dialog", false, 114)] static void S15() => Show("ConfirmDialog");
        [MenuItem(Menu + "Account/Splash", false, 150)] static void A1() => Show("SplashScreen");
        [MenuItem(Menu + "Account/Welcome", false, 151)] static void A2() => Show("WelcomeScreen");
        [MenuItem(Menu + "Account/Login", false, 152)] static void A3() => Show("LoginScreen");
        [MenuItem(Menu + "Account/Register (+ Link)", false, 153)] static void A4() => Show("RegisterScreen");
        [MenuItem(Menu + "Account/Forgot Password", false, 154)] static void A5() => Show("ForgotPasswordScreen");
        [MenuItem(Menu + "Account/Profile", false, 155)] static void A6() => Show("ProfileScreen");
        [MenuItem(Menu + "Account/Privacy Policy", false, 156)] static void A7() => Show("PrivacyScreen");
        [MenuItem(Menu + "Account/Parent Gate (Input Dialog)", false, 157)] static void A8() => Show("InputDialog");
        [MenuItem(Menu + "App/Onboarding", false, 170)] static void B1() => Show("OnboardingScreen");
        [MenuItem(Menu + "App/Update Required", false, 171)] static void B2() => Show("UpdateRequiredScreen");
        [MenuItem(Menu + "Show All Off", false, 200)] static void SOff() => Show(null);

        /// <summary>
        /// Bật host `name` (+ mọi con trực tiếp) trong UICanvas/SafeArea (hoặc CursorCanvas/SafeArea với hộp thoại),
        /// tắt các host khác. name = null → tắt hết. Thông báo, debug, con trỏ không bị đụng tới.
        /// </summary>
        public static void Show(string name)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            var ui = roots.FirstOrDefault(g => g.name == "UICanvas");
            var cur = roots.FirstOrDefault(g => g.name == "CursorCanvas");
            if (ui == null)
            {
                EditorUtility.DisplayDialog("Show Screen", "Hãy mở scene Assets/Scenes/Main.unity trước\n(hoặc chạy AirDraw → Generate Scenes & Prefabs).", "OK");
                return;
            }
            Transform target = null;
            var uiRoot = ui.transform.Find("SafeArea");
            if (uiRoot != null)
                for (int i = 0; i < uiRoot.childCount; i++)
                {
                    var h = uiRoot.GetChild(i);
                    bool show = h.name == name;
                    SetActive(h.gameObject, show);
                    if (show) { target = h; ShowChildren(h); }
                }
            foreach (var dn in new[] { "ConfirmDialog", "InputDialog" })
            {
                var dialog = cur != null ? cur.transform.Find("SafeArea/" + dn) : null;
                if (dialog == null) continue;
                bool show = name == dn;
                SetActive(dialog.gameObject, true);
                for (int k = 0; k < dialog.childCount; k++) SetActive(dialog.GetChild(k).gameObject, show);
                if (show) target = dialog;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (target == null)
            {
                Selection.activeGameObject = ui;
                return;
            }
            Selection.activeGameObject = target.gameObject;
            EditorGUIUtility.PingObject(target.gameObject);
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                sv.in2DMode = true;
                sv.FrameSelected();
                sv.Repaint();
            }
        }

        static void ShowChildren(Transform host)
        {
            for (int k = 0; k < host.childCount; k++) SetActive(host.GetChild(k).gameObject, true);
        }

        static void SetActive(GameObject go, bool v)
        {
            if (go.activeSelf == v) return;
            Undo.RecordObject(go, "Show Screen");
            go.SetActive(v);
        }
    }
}
