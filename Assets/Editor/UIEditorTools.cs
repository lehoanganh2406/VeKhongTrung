using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VeCuChiTay.UI;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Tiện ích chỉnh giao diện trong Editor:
    /// - Tự nạp UITheme.asset / UITemplates.asset khi mở Editor → ThemedGraphic, DwellButton, Prefab Mode
    ///   hiển thị đúng màu/font/sprite kể cả khi chưa mở scene nào.
    /// - Menu "AirDraw/UI Preview/…": chỉ hiện một màn hình trong scene Main để chỉnh cho dễ (khi Play,
    ///   code tự ẩn/hiện màn hình theo trạng thái game nên lựa chọn ở đây không ảnh hưởng gameplay).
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

        const string Menu = "AirDraw/UI Preview/";

        [MenuItem(Menu + "Menu chính", false, 100)] static void PMenu() => Solo("MainMenuScreen");
        [MenuItem(Menu + "Tự do (thanh công cụ)", false, 101)] static void PFree() => Solo("ToolbarScreen");
        [MenuItem(Menu + "Chọn chủ đề", false, 102)] static void PTheme() => Solo("ThemeSelectScreen");
        [MenuItem(Menu + "Chọn màn", false, 103)] static void PLevel() => Solo("LevelSelectScreen");
        [MenuItem(Menu + "Đang chơi (HUD + kết quả)", false, 104)] static void PPlay() => Solo("PlayScreen");
        [MenuItem(Menu + "AI đoán hình / Thách đấu (đồng hồ, khung đối thủ, kết quả)", false, 105)] static void PTimed() => Solo("TimedDrawScreen");
        [MenuItem(Menu + "Sảnh Thách đấu", false, 106)] static void PLobby() => Solo("DuelLobbyScreen");
        [MenuItem(Menu + "Cài đặt", false, 107)] static void PSettings() => Solo("SettingsScreen");
        [MenuItem(Menu + "Sổ sticker", false, 108)] static void PSticker() => Solo("StickerBookScreen");
        [MenuItem(Menu + "Bộ sưu tập 3D", false, 109)] static void PCollection() => Solo("CollectionScreen");
        [MenuItem(Menu + "Dạy mẫu", false, 110)] static void PTeach() => Solo("TeachScreen");
        [MenuItem(Menu + "Kiểm thử nhận dạng (F1)", false, 111)] static void PTest() => Solo("RecognitionTestScreen");
        [MenuItem(Menu + "Hộp thoại xác nhận", false, 112)] static void PConfirm() => Solo("ConfirmDialog");
        [MenuItem(Menu + "Ẩn tất cả", false, 130)] static void PNone() => Solo(null);

        /// <summary>Hiện nội dung của một màn hình (mọi object con của host), ẩn nội dung các màn hình khác.</summary>
        static void Solo(string host)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            var ui = roots.FirstOrDefault(g => g.name == "UICanvas");
            var cur = roots.FirstOrDefault(g => g.name == "CursorCanvas");
            if (ui == null)
            {
                EditorUtility.DisplayDialog("UI Preview", "Hãy mở scene Assets/Scenes/Main.unity trước.", "OK");
                return;
            }
            void Apply(Transform safeArea, bool keepOverlays)
            {
                if (safeArea == null) return;
                for (int i = 0; i < safeArea.childCount; i++)
                {
                    var h = safeArea.GetChild(i);
                    bool show = h.name == host;
                    // Thông báo / debug không phải "màn hình" → giữ nguyên
                    if (keepOverlays && h.name != "ConfirmDialog") continue;
                    for (int k = 0; k < h.childCount; k++)
                    {
                        var c = h.GetChild(k).gameObject;
                        if (c.activeSelf == show) continue;
                        Undo.RecordObject(c, "UI Preview");
                        c.SetActive(show);
                    }
                }
            }
            Apply(ui.transform.Find("SafeArea"), false);
            if (cur != null) Apply(cur.transform.Find("SafeArea"), true);
            EditorSceneManager.MarkSceneDirty(scene);
            var target = host == null ? null : ui.transform.Find("SafeArea/" + host) ?? (cur != null ? cur.transform.Find("SafeArea/" + host) : null);
            if (target != null) Selection.activeTransform = target;
        }
    }
}
