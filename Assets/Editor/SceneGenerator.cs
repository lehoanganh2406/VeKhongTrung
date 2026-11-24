using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VeCuChiTay.AI;
using VeCuChiTay.Core;
using VeCuChiTay.Drawing;
using VeCuChiTay.Effects;
using VeCuChiTay.Evaluation;
using VeCuChiTay.Levels;
using VeCuChiTay.Online;
using VeCuChiTay.Play;
using VeCuChiTay.Recognition;
using VeCuChiTay.Shapes;
using VeCuChiTay.ThreeD;
using VeCuChiTay.UI;
using Object = UnityEngine.Object;

namespace VeCuChiTay.EditorTools
{
    /// <summary>
    /// Menu "AirDraw/Generate Scenes & Prefabs": sinh scene + prefab giao diện để xem/chỉnh trong Editor (không cần Play).
    ///
    /// Cách làm: gọi CHÍNH các hàm Build của màn hình (code runtime) trong một preview scene rồi lưu kết quả thành
    /// prefab → bố cục prefab = bố cục code. Lúc chạy, GameScene gọi lại Build trong UIFactory.BindScope() → gắn vào
    /// object có sẵn (giữ chỉnh sửa tay), chỉ nối sự kiện.
    ///
    /// Thứ tự: 1) xuất sprite vẽ bằng code ra PNG (Assets/Art/UI) 2) UITheme.asset + UITemplates.asset
    /// 3) prefab khuôn (Templates: nút, thẻ...) 4) prefab màn hình (Screens) — phần đánh dấu UIPrefabSection
    /// thành prefab riêng (Sections) lồng bên trong 5) scene Boot + Main 6) Build Profiles (Boot đầu tiên).
    ///
    /// Chạy lại KHÔNG ghi đè: file/asset/prefab/scene đã có được giữ nguyên, chỉ tạo cái còn thiếu (scene Main có sẵn
    /// được thêm màn hình còn thiếu). "Regenerate (overwrite)" tạo lại tất cả (có hộp thoại xác nhận).
    /// </summary>
    public static class SceneGenerator
    {
        public const string ScenesDir = "Assets/Scenes";
        public const string BootScene = ScenesDir + "/Boot.unity";
        public const string MainScene = ScenesDir + "/Main.unity";
        public const string PrefabsDir = "Assets/Prefabs/UI";
        public const string ScreensDir = PrefabsDir + "/Screens";
        public const string SectionsDir = PrefabsDir + "/Sections";
        public const string TemplatesDir = PrefabsDir + "/Templates";
        public const string ArtDir = "Assets/Art/UI";
        public const string SpritesDir = ArtDir + "/Sprites";
        public const string IconsDir = ArtDir + "/Icons";
        public const string GeneratedDir = ArtDir + "/Generated";
        public const string KidDir = ArtDir + "/Kid";
        public const string FontsDir = "Assets/Fonts";
        public const string AtlasPath = ArtDir + "/UIAtlas.spriteatlasv2";
        public const string ThemePath = "Assets/Settings/UITheme.asset";
        public const string TemplatesPath = "Assets/Settings/UITemplates.asset";

        static readonly List<string> Report = new List<string>();

        [MenuItem("AirDraw/Generate Scenes & Prefabs", false, 0)]
        public static void Generate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Run(false);
        }

        [MenuItem("AirDraw/Regenerate Scenes & Prefabs (overwrite)…", false, 1)]
        public static void Regenerate()
        {
            if (!EditorUtility.DisplayDialog("Tạo lại toàn bộ scene & prefab?",
                    "Scene Boot/Main, prefab trong Assets/Prefabs/UI, ảnh trong Assets/Art/UI và UITheme.asset sẽ bị GHI ĐÈ.\n" +
                    "Mọi chỉnh sửa tay trong các file này sẽ MẤT.\n\nTiếp tục?", "Ghi đè", "Hủy"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Run(true);
        }

        /// <summary>Cho batchmode: Unity -batchmode -executeMethod VeCuChiTay.EditorTools.SceneGenerator.GenerateBatch -quit</summary>
        public static void GenerateBatch() => Run(false);
        public static void RegenerateBatch() => Run(true);

        public static void Run(bool overwrite)
        {
            Report.Clear();
            bool oldUse = UIFactory.UseTemplates;
            try
            {
                EnsureFolders();
                ExportSprites(overwrite);
                var theme = EnsureTheme(overwrite);
                var lib = EnsureLibrary();
                UIThemeAsset.Active = theme;
                UIFactory.Templates = lib;
                EnsureTemplates(lib, overwrite);
                EnsureScreens(overwrite);
                EnsureBootScene(overwrite);
                EnsureMainScene(overwrite, theme, lib);
                EnsureBuildSettings();
                EnsureAtlas(overwrite);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                UIFactory.UseTemplates = oldUse;
            }
            Debug.Log("[AirDraw] Sinh scene & prefab xong:\n" + string.Join("\n", Report));
        }

        static void Log(string s) => Report.Add(s);

        // ------------------------------------------------------------------ thư mục

        static void EnsureFolders()
        {
            foreach (var d in new[] { ScenesDir, PrefabsDir, ScreensDir, SectionsDir, TemplatesDir, ArtDir, SpritesDir, IconsDir, GeneratedDir, KidDir, "Assets/Settings" })
                EnsureFolder(d);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ 1) sprite → PNG

        struct SpriteJob
        {
            public string path, name;
            public Func<Sprite> make;
            public float ppu;
            public Vector4 border;
        }

        static List<SpriteJob> SpriteJobs()
        {
            var jobs = new List<SpriteJob>();
            void Base(string name, Func<Sprite> make, float ppu, Vector4 border = default)
                => jobs.Add(new SpriteJob { path = $"{SpritesDir}/{name}.png", name = name, make = make, ppu = ppu, border = border });
            Base("White", () => RenderUtil.ProceduralWhite, 4);
            float r = RenderUtil.RoundedRectRadius;
            Base("RoundedRect", () => RenderUtil.ProceduralRoundedRect, 100, new Vector4(r, r, r, r));
            Base("Circle", () => RenderUtil.ProceduralCircle, 128);
            Base("Ring", () => RenderUtil.ProceduralRing, 128);
            Base("Star", () => RenderUtil.ProceduralStar, 128);
            Base("Triangle", () => RenderUtil.ProceduralTriangle, 64);
            // Giao diện trẻ em: nút kẹo dẻo, thẻ, bong bóng thoại, mây, khinh khí cầu... + linh vật Bi + avatar con vật
            foreach (var kv in KidArt.Specs)
            {
                var spec = kv.Value;
                jobs.Add(new SpriteJob { path = $"{KidDir}/{spec.Name}.png", name = spec.Name, ppu = spec.Ppu, border = spec.Border,
                    make = () => KidArt.Procedural(spec.Name) });
            }
            foreach (var n in MascotArt.Names)
            {
                string name = n;
                jobs.Add(new SpriteJob { path = $"{KidDir}/{name}.png", name = name, ppu = 200, make = () => MascotArt.Get(name) });
            }
            foreach (var n in AvatarArt.Names)
            {
                string name = n;
                jobs.Add(new SpriteJob { path = $"{KidDir}/{name}.png", name = name, ppu = 200,
                    make = () => AvatarArt.Get(name.Substring("avatar_".Length)) });
            }
            foreach (var n in IconFactory.Names)
            {
                string name = n;
                jobs.Add(new SpriteJob { path = $"{IconsDir}/{name}.png", name = name, make = () => IconFactory.Procedural(name), ppu = 128 });
            }
            // Hình sinh từ nét: biểu tượng chủ đề, sticker, hình trong bảng chọn ký tự
            foreach (var t in LevelRepository.Themes)
            {
                var th = t;
                string key = "theme_" + th.Id;
                jobs.Add(new SpriteJob { path = $"{GeneratedDir}/{key}.png", name = key, ppu = 128,
                    make = () => IconFactory.ProceduralFromStrokes(key, th.IconStrokes, 0.09f) });
            }
            foreach (var s in Stickers.All())
            {
                var st = s;
                string key = "sticker_" + st.Id;
                jobs.Add(new SpriteJob { path = $"{GeneratedDir}/{key}.png", name = key, ppu = 128,
                    make = () => IconFactory.ProceduralFromStrokes(key, st.Strokes, 0.08f) });
            }
            foreach (var g in StrokeFont.All)
            {
                if (g.IsText) continue;
                var gl = g;
                string key = "glyph_" + gl.Id;
                jobs.Add(new SpriteJob { path = $"{GeneratedDir}/{SafeFile(key)}.png", name = key, ppu = 128,
                    make = () => IconFactory.ProceduralFromStrokes(key, gl.Strokes) });
            }
            return jobs;
        }

        static string SafeFile(string s) => s.Replace(':', '_').Replace('/', '_');

        static void ExportSprites(bool overwrite)
        {
            var written = new List<SpriteJob>();
            foreach (var j in SpriteJobs())
            {
                if (File.Exists(j.path) && !overwrite) continue;
                var sprite = j.make();
                if (sprite == null || sprite.texture == null) continue;
                File.WriteAllBytes(j.path, sprite.texture.EncodeToPNG());
                written.Add(j);
            }
            if (written.Count == 0) return;
            AssetDatabase.Refresh();
            foreach (var j in written)
            {
                var ti = AssetImporter.GetAtPath(j.path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = j.ppu;
                ti.spriteBorder = j.border;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            Log($"• Xuất {written.Count} ảnh PNG vào {ArtDir}");
        }

        /// <summary>
        /// Gộp mọi sprite giao diện (Assets/Art/UI) vào MỘT Sprite Atlas (V2) → giảm draw call trên điện thoại.
        /// Đóng gói hình chữ nhật (không "tight"/xoay) để 9-slice của nút/thẻ vẫn đúng.
        /// </summary>
        static void EnsureAtlas(bool overwrite)
        {
            if (File.Exists(AtlasPath) && !overwrite) return;
            var atlas = new UnityEditor.U2D.SpriteAtlasAsset();
            atlas.Add(new Object[] { AssetDatabase.LoadAssetAtPath<DefaultAsset>(ArtDir) });
            UnityEditor.U2D.SpriteAtlasAsset.Save(atlas, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath);
            if (AssetImporter.GetAtPath(AtlasPath) is UnityEditor.U2D.SpriteAtlasImporter imp)
            {
                imp.packingSettings = new UnityEditor.U2D.SpriteAtlasPackingSettings
                {
                    enableRotation = false, enableTightPacking = false, padding = 4, blockOffset = 1,
                };
                imp.textureSettings = new UnityEditor.U2D.SpriteAtlasTextureSettings
                {
                    filterMode = FilterMode.Bilinear, generateMipMaps = false, sRGB = true, readable = false,
                };
                imp.includeInBuild = true;
                imp.SaveAndReimport();
            }
            Log("• Sprite Atlas " + AtlasPath);
        }

        // ------------------------------------------------------------------ 2) theme + thư viện khuôn

        static UIThemeAsset EnsureTheme(bool overwrite)
        {
            var theme = AssetDatabase.LoadAssetAtPath<UIThemeAsset>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UIThemeAsset>();
                AssetDatabase.CreateAsset(theme, ThemePath);
                Log("• Tạo " + ThemePath);
            }
            else if (overwrite)
            {
                var fresh = ScriptableObject.CreateInstance<UIThemeAsset>();
                EditorUtility.CopySerialized(fresh, theme);
                Object.DestroyImmediate(fresh);
                theme.name = Path.GetFileNameWithoutExtension(ThemePath);   // CopySerialized chép cả tên rỗng
                Log("• Đặt lại " + ThemePath);
            }
            // Font: Nunito (nội dung) + Baloo 2 (tiêu đề, nút) trong Assets/Fonts nếu có (OFL, xem README), không có thì
            // font có sẵn của Unity
            var body = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/Nunito-Bold.ttf");
            var head = AssetDatabase.LoadAssetAtPath<Font>($"{FontsDir}/Baloo2-ExtraBold.ttf");
            if (body != null && (theme.font == null || theme.font.name == "LegacyRuntime")) theme.font = body;
            if (head != null && theme.titleFont == null) theme.titleFont = head;
            if (theme.font == null)
            {
                try { theme.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (Exception) { /* bản Unity cũ: để trống = Arial */ }
            }
            // Gắn sprite PNG vào ô còn trống (không đụng ô bạn đã thay)
            Sprite Load(string p) => AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (theme.white == null) theme.white = Load($"{SpritesDir}/White.png");
            if (theme.roundedRect == null) theme.roundedRect = Load($"{SpritesDir}/RoundedRect.png");
            if (theme.circle == null) theme.circle = Load($"{SpritesDir}/Circle.png");
            if (theme.ring == null) theme.ring = Load($"{SpritesDir}/Ring.png");
            if (theme.star == null) theme.star = Load($"{SpritesDir}/Star.png");
            if (theme.triangle == null) theme.triangle = Load($"{SpritesDir}/Triangle.png");
            foreach (var j in SpriteJobs())
            {
                if (j.path.StartsWith(SpritesDir)) continue;
                if (theme.icons.Any(e => e.name == j.name && e.sprite != null)) continue;
                var sp = Load(j.path);
                if (sp != null) theme.SetIcon(j.name, sp);
            }
            EditorUtility.SetDirty(theme);
            return theme;
        }

        static UITemplateLibrary EnsureLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<UITemplateLibrary>(TemplatesPath);
            if (lib != null) return lib;
            lib = ScriptableObject.CreateInstance<UITemplateLibrary>();
            AssetDatabase.CreateAsset(lib, TemplatesPath);
            Log("• Tạo " + TemplatesPath);
            return lib;
        }

        // ------------------------------------------------------------------ 3) prefab khuôn

        static void EnsureTemplates(UITemplateLibrary lib, bool overwrite)
        {
            var specs = new (string id, Func<Transform, GameObject> build)[]
            {
                (UITemplateLibrary.Button, p => UIFactory.BuildButton(p, "Button").gameObject),
                (UITemplateLibrary.IconButton, p => UIFactory.BuildIconButton(p, "IconButton").gameObject),
                (UITemplateLibrary.ThemeCard, ThemeSelectUI.BuildCardTemplate),
                (UITemplateLibrary.LevelCard, LevelSelectUI.BuildCardTemplate),
                (UITemplateLibrary.StickerCell, StickerBookUI.BuildCellTemplate),
                (UITemplateLibrary.ListRow, DuelLobbyUI.BuildRowTemplate),
            };
            foreach (var (id, build) in specs)
            {
                string path = $"{TemplatesDir}/{id}.prefab";
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null && !overwrite)
                {
                    if (lib.Get(id) == null) lib.Set(id, existing);
                    continue;
                }
                UIFactory.UseTemplates = false;
                var stage = new Stage();
                try
                {
                    var go = build(stage.Root);
                    go.name = id;
                    var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                    lib.Set(id, prefab);
                    Log("• Prefab khuôn " + path);
                }
                finally
                {
                    stage.Dispose();
                    UIFactory.UseTemplates = true;
                }
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ 4) prefab màn hình

        /// <summary>Một màn hình: tên prefab, canvas chứa (UI / overlay / cursor), cách dựng nội dung.</summary>
        public class ScreenSpec
        {
            public string name;
            public Layer layer;
            public Action<RectTransform> fill;          // dựng bên trong host phủ kín (host = gốc prefab)
            public Func<Transform, GameObject> custom;   // hoặc: tự tạo gốc (thông báo)
            public bool hideAfterBuild;
            public Action<RectTransform> preview;        // thêm phần tử mẫu "[Preview]" (nội dung sinh lúc chạy)
        }

        public enum Layer { UI, Overlay, Cursor }

        static T Add<T>(Component host) where T : Component => UIFactory.GetOrAdd<T>(host.gameObject);

        /// <summary>Gọi hàm dựng UI của một manager không thuộc prefab (component tạm, xóa ngay sau đó).</summary>
        static void WithTemp<T>(Action<T> act) where T : Component
        {
            var go = new GameObject("Temp_" + typeof(T).Name);
            go.hideFlags = HideFlags.HideAndDontSave;
            try { act(go.AddComponent<T>()); }
            finally { Object.DestroyImmediate(go); }
        }

        public static readonly ScreenSpec[] Screens =
        {
            new ScreenSpec { name = "ToolbarScreen", layer = Layer.UI, fill = h =>
            {
                var t = Add<ToolbarUI>(h);
                t.Build(h);
                t.Relayout();
                t.SetVisible(false);
            } },
            new ScreenSpec { name = "PlayScreen", layer = Layer.UI, fill = h => Add<PlayUI>(h).Build(h) },
            new ScreenSpec { name = "MainMenuScreen", layer = Layer.UI, fill = h =>
            {
                var m = Add<MainMenuUI>(h);
                m.Build(h, null);
                m.ForceLayout();
            } },
            new ScreenSpec { name = "ThemeSelectScreen", layer = Layer.UI, fill = h =>
            {
                var t = Add<ThemeSelectUI>(h);
                t.Build(h);
                t.ForceLayout();
            } },
            new ScreenSpec { name = "LevelSelectScreen", layer = Layer.UI, fill = h => Add<LevelSelectUI>(h).Build(h),
                preview = h => AddPreviews(h, "LevelSelect/LevelScroll/Content", UITemplateLibrary.LevelCard, LevelSelectUI.BuildCardTemplate,
                    new Vector2(220, 250), (go, i) => SetLabel(go, $"{i + 1}. Màn mẫu")) },
            new ScreenSpec { name = "SettingsScreen", layer = Layer.UI, fill = h => Add<SettingsUI>(h).Build(h) },
            new ScreenSpec { name = "TeachScreen", layer = Layer.UI, fill = h => Add<TeachPanel>(h).Build(h), hideAfterBuild = true },
            new ScreenSpec { name = "RecognitionTestScreen", layer = Layer.UI, fill = h => Add<RecognitionTestPanel>(h).Build(h), hideAfterBuild = true },
            new ScreenSpec { name = "StickerBookScreen", layer = Layer.UI, fill = h => Add<StickerBookUI>(h).Build(h),
                preview = h => AddPreviews(h, "StickerBook/StickerScroll/Content", UITemplateLibrary.StickerCell, StickerBookUI.BuildCellTemplate,
                    new Vector2(300, 320), (go, i) => go.transform.Find("Lock")?.gameObject.SetActive(i == 1)) },
            new ScreenSpec { name = "AiLiveGuessScreen", layer = Layer.UI, fill = h => WithTemp<AiLiveGuess>(c => c.BuildUI(h)), hideAfterBuild = true },
            new ScreenSpec { name = "TimedDrawScreen", layer = Layer.UI, fill = h => Add<TimedDrawUI>(h).Build(h) },
            new ScreenSpec { name = "DuelLobbyScreen", layer = Layer.UI, fill = h => Add<DuelLobbyUI>(h).Build(h),
                preview = h => AddPreviews(h, "DuelLobby/ListPanel/ListScroll/Content", UITemplateLibrary.ListRow, DuelLobbyUI.BuildRowTemplate,
                    new Vector2(840, 64), (go, i) =>
                    {
                        var t = go.transform.Find("RowText")?.GetComponent<Text>();
                        if (t != null) t.text = i == 0 ? "#1   Bé Na   —   250 điểm" : "#2   Bé Bi   —   175 điểm";
                    }) },
            new ScreenSpec { name = "Lobby3DScreen", layer = Layer.UI, fill = h => WithTemp<Lobby3D>(c => c.BuildLabels(h)) },
            new ScreenSpec { name = "CollectionScreen", layer = Layer.UI, fill = h => WithTemp<CollectionViewer>(c => c.BuildUI(h)) },
            // --- Tài khoản (trên cùng UICanvas) ---
            new ScreenSpec { name = "WelcomeScreen", layer = Layer.UI, fill = h => Add<WelcomeUI>(h).Build(h) },
            new ScreenSpec { name = "LoginScreen", layer = Layer.UI, fill = h => Add<LoginUI>(h).Build(h) },
            new ScreenSpec { name = "RegisterScreen", layer = Layer.UI, fill = h => Add<RegisterUI>(h).Build(h) },
            new ScreenSpec { name = "ForgotPasswordScreen", layer = Layer.UI, fill = h => Add<ForgotPasswordUI>(h).Build(h) },
            new ScreenSpec { name = "ProfileScreen", layer = Layer.UI, fill = h => Add<ProfileUI>(h).Build(h) },
            new ScreenSpec { name = "PrivacyScreen", layer = Layer.UI, fill = h => Add<PrivacyUI>(h).Build(h) },
            new ScreenSpec { name = "OnboardingScreen", layer = Layer.UI, fill = h => Add<OnboardingUI>(h).Build(h) },
            new ScreenSpec { name = "UpdateRequiredScreen", layer = Layer.UI, fill = h => Add<UpdateRequiredUI>(h).Build(h) },
            new ScreenSpec { name = "SplashScreen", layer = Layer.UI, fill = h => Add<SplashUI>(h).Build(h) },
            new ScreenSpec { name = "Toast", layer = Layer.Overlay, custom = p =>
                ToastUI.Create(p, "Toast", new Vector2(0.5f, 0f), new Vector2(0, GameScene.ToastBottom), GameConfig.FontSizeNormal, true).gameObject },
            new ScreenSpec { name = "ConfirmDialog", layer = Layer.Overlay, fill = h => Add<ConfirmDialog>(h).Build(h) },
            new ScreenSpec { name = "InputDialog", layer = Layer.Overlay, fill = h => Add<InputDialog>(h).Build(h) },
            new ScreenSpec { name = "DebugScreen", layer = Layer.Overlay, fill = h => Add<DebugOverlay>(h).Build(h) },
            new ScreenSpec { name = "ShapeLabel", layer = Layer.Cursor, custom = p =>
                ToastUI.Create(p, "ShapeLabel", new Vector2(0.5f, 0.5f), Vector2.zero, GameConfig.FontSizeLarge, false).gameObject },
            new ScreenSpec { name = "FaderScreen", layer = Layer.Cursor, fill = h => Add<ScreenFader>(h).Build(h) },
            new ScreenSpec { name = "CursorScreen", layer = Layer.Cursor, fill = h => Add<CursorView>(h).Build(h) },
        };

        public static string ScreenPath(ScreenSpec s) => $"{ScreensDir}/{s.name}.prefab";

        static void EnsureScreens(bool overwrite)
        {
            UIFactory.UseTemplates = true;
            foreach (var spec in Screens)
            {
                string path = ScreenPath(spec);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null && !overwrite) continue;
                var stage = new Stage();
                try
                {
                    GameObject root;
                    if (spec.custom != null) root = spec.custom(stage.Root);
                    else
                    {
                        var host = NewHost(stage.Root, spec.name);
                        spec.fill(host);
                        if (spec.hideAfterBuild)
                            for (int i = 0; i < host.childCount; i++) host.GetChild(i).gameObject.SetActive(false);
                        root = host.gameObject;
                    }
                    bool replaced = ProcessSections(root, overwrite);
                    // Phần đã thay bằng prefab có sẵn → dựng lại ở chế độ "gắn vào cái có sẵn" để nối lại tham chiếu
                    if (replaced && spec.fill != null)
                        using (UIFactory.BindScope()) spec.fill((RectTransform)root.transform);
                    // Phần tử mẫu thêm SAU khi tách Sections → nằm trong prefab màn hình, không lẫn vào prefab phần
                    spec.preview?.Invoke((RectTransform)root.transform);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Log("• Prefab màn hình " + path);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[AirDraw] Lỗi dựng {spec.name}: {e}");
                }
                finally
                {
                    stage.Dispose();
                }
            }
        }

        /// <summary>
        /// Thêm 2 phần tử mẫu (instance prefab khuôn) tên "[Preview] ...", tag EditorOnly + UIPreviewOnly →
        /// thấy bố cục trong Editor; GameScene xóa khi Play, bản build tự loại bỏ.
        /// </summary>
        static void AddPreviews(RectTransform host, string contentPath, string templateId, Func<Transform, GameObject> fallback,
            Vector2 cell, Action<GameObject, int> fill, int count = 2, float gap = 20f)
        {
            var content = host.Find(contentPath);
            if (content == null) { Debug.LogWarning($"[AirDraw] Không thấy {contentPath} để thêm phần tử mẫu"); return; }
            var tpl = UIFactory.Templates != null ? UIFactory.Templates.Get(templateId) : null;
            for (int i = 0; i < count; i++)
            {
                var go = tpl != null ? UIFactory.InstantiateTemplate(tpl, content) : fallback(content);
                go.name = UIPreviewOnly.Prefix + templateId + " " + (i + 1);
                go.tag = "EditorOnly";
                go.AddComponent<UIPreviewOnly>();
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(gap + i * (cell.x + gap), -gap);
                rt.sizeDelta = cell;
                fill?.Invoke(go, i);
            }
        }

        static void SetLabel(GameObject go, string text)
        {
            var b = go.GetComponent<DwellButton>();
            if (b != null && b.Label != null) b.Label.text = text;
        }

        static RectTransform NewHost(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>
        /// Phần có UIPrefabSection → prefab riêng trong Sections. Đã có file (và không ghi đè) → thay phần vừa dựng
        /// bằng instance của file đó (giữ chỉnh sửa của bạn). Trả về true nếu có thay.
        /// </summary>
        static bool ProcessSections(GameObject root, bool overwrite)
        {
            bool replaced = false;
            var secs = root.GetComponentsInChildren<UIPrefabSection>(true)
                .Where(s => s.gameObject != root)
                .OrderByDescending(s => Depth(s.transform))
                .ToList();
            foreach (var sec in secs)
            {
                if (sec == null || string.IsNullOrEmpty(sec.id)) continue;
                string path = $"{SectionsDir}/{sec.id}.prefab";
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null && !overwrite)
                {
                    var parent = sec.transform.parent;
                    int index = sec.transform.GetSiblingIndex();
                    string name = sec.name;
                    bool active = sec.gameObject.activeSelf;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(existing, parent);
                    inst.transform.SetSiblingIndex(index);
                    inst.name = name;
                    inst.SetActive(active);
                    Object.DestroyImmediate(sec.gameObject);
                    replaced = true;
                }
                else
                {
                    PrefabUtility.SaveAsPrefabAssetAndConnect(sec.gameObject, path, InteractionMode.AutomatedAction);
                    Log("  ◦ Prefab phần " + path);
                }
            }
            return replaced;
        }

        static int Depth(Transform t)
        {
            int d = 0;
            while (t.parent != null) { d++; t = t.parent; }
            return d;
        }

        /// <summary>Preview scene tạm có canvas 1920x1080 để dựng prefab (không đụng scene đang mở).</summary>
        sealed class Stage : IDisposable
        {
            readonly Scene _scene;
            public readonly RectTransform Root;

            public Stage()
            {
                _scene = EditorSceneManager.NewPreviewScene();
                var go = new GameObject("TempCanvas", typeof(RectTransform), typeof(Canvas));
                SceneManager.MoveGameObjectToScene(go, _scene);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                Root = (RectTransform)go.transform;
                Root.sizeDelta = GameConfig.ReferenceResolution;
            }

            public void Dispose() => EditorSceneManager.ClosePreviewScene(_scene);
        }

        // ------------------------------------------------------------------ 5) scene

        static void EnsureBootScene(bool overwrite)
        {
            if (File.Exists(BootScene) && !overwrite) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = CreateCamera();
            cam.gameObject.name = "Boot Camera";
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, BootScene);
            Log("• Scene " + BootScene);
        }

        static Camera CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = GameConfig.CameraSize;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameConfig.BackgroundColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            go.AddComponent<AudioListener>();
            return cam;
        }

        static Canvas CreateCanvas(string name, int order, bool raycaster, UIThemeAsset theme, UITemplateLibrary lib)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = GameConfig.ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<AdaptiveCanvasScaler>();
            go.AddComponent<GraphicRaycaster>();   // cả CursorCanvas: hộp thoại xác nhận nằm ở đó
            if (theme != null)
            {
                var binder = go.AddComponent<UIThemeBinder>();
                binder.Theme = theme;
                binder.Templates = lib;
            }
            return canvas;
        }

        static RectTransform SafeArea(Transform canvas)
        {
            var t = canvas.Find("SafeArea") as RectTransform;
            if (t != null) return t;
            var rt = NewHost(canvas, "SafeArea");
            rt.gameObject.AddComponent<SafeAreaPanel>();
            return rt;
        }

        static void EnsureMainScene(bool overwrite, UIThemeAsset theme, UITemplateLibrary lib)
        {
            bool exists = File.Exists(MainScene);
            Scene scene;
            if (exists && !overwrite)
            {
                scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
                int added = AddMissingScreens(scene);
                WireGameScene(scene, false);
                if (added > 0 || scene.isDirty)
                {
                    EditorSceneManager.SaveScene(scene);
                    Log($"• Scene {MainScene}: thêm {added} màn hình còn thiếu");
                }
                return;
            }

            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var game = new GameObject("Game");
            game.AddComponent<GameScene>();
            game.AddComponent<GameFlow>();
            game.AddComponent<PlayArea>();
            game.AddComponent<Account.AccountFlow>();
            Child(game, "Drawing", typeof(DrawingManager), typeof(ShapeBeautifier), typeof(FreeDrawMode));
            Child(game, "Play", typeof(GuideRenderer), typeof(DemoAnimator), typeof(Confetti), typeof(StarBurst), typeof(KidPlayController));
            Child(game, "AI", typeof(AiLiveGuess), typeof(AiGuessController), typeof(DuelController));
            Child(game, "ThreeD", typeof(Stage3D), typeof(Lobby3D), typeof(CollectionViewer));

            var ui = CreateCanvas("UICanvas", 10, true, theme, lib);
            SafeArea(ui.transform);
            var cursor = CreateCanvas("CursorCanvas", 1000, false, null, null);
            SafeArea(cursor.transform);
            AddMissingScreens(scene);
            WireGameScene(scene, true);
            EditorSceneManager.SaveScene(scene, MainScene);
            Log("• Scene " + MainScene);
        }

        static void Child(GameObject parent, string name, params Type[] comps)
        {
            var go = new GameObject(name, comps);
            go.transform.SetParent(parent.transform, false);
        }

        static GameObject FindRoot(Scene scene, string name) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);

        /// <summary>Thêm instance prefab màn hình còn thiếu vào canvas (theo đúng thứ tự vẽ). Trả về số đã thêm.</summary>
        static int AddMissingScreens(Scene scene)
        {
            var ui = FindRoot(scene, "UICanvas");
            var cur = FindRoot(scene, "CursorCanvas");
            if (ui == null || cur == null)
            {
                Debug.LogWarning("[AirDraw] Scene Main không có UICanvas/CursorCanvas — bỏ qua thêm màn hình.");
                return 0;
            }
            var uiRoot = SafeArea(ui.transform);
            var overlay = SafeArea(cur.transform);
            int added = 0;
            foreach (var spec in Screens)
            {
                Transform parent = spec.layer == Layer.UI ? uiRoot : spec.layer == Layer.Overlay ? overlay : cur.transform;
                if (parent.Find(spec.name) != null) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPath(spec));
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = spec.name;
                added++;
            }
            // Con trỏ luôn trên cùng
            var cursorHost = cur.transform.Find("CursorScreen");
            if (cursorHost != null) cursorHost.SetAsLastSibling();
            return added;
        }

        /// <summary>Gán tham chiếu [SerializeField] của GameScene tới object trong scene (onlyEmpty: chỉ ô đang trống).</summary>
        static void WireGameScene(Scene scene, bool all)
        {
            var game = FindRoot(scene, "Game");
            var gs = game != null ? game.GetComponent<GameScene>() : null;
            if (gs == null) return;
            var ui = FindRoot(scene, "UICanvas");
            var cur = FindRoot(scene, "CursorCanvas");
            Transform uiRoot = ui != null ? ui.transform.Find("SafeArea") : null;
            Transform overlay = cur != null ? cur.transform.Find("SafeArea") : null;
            Component Scr<T>(Transform parent, string name) where T : Component
            {
                var t = parent != null ? parent.Find(name) : null;
                return t == null ? null : typeof(T) == typeof(RectTransform) ? t : (Component)t.GetComponent<T>();
            }
            Component Mgr<T>(string child) where T : Component
            {
                if (game == null) return null;
                var t = child == null ? game.transform : game.transform.Find(child);
                return t != null ? t.GetComponent<T>() : null;
            }
            var cam = scene.GetRootGameObjects().Select(g => g.GetComponent<Camera>()).FirstOrDefault(c => c != null);
            var map = new Dictionary<string, Object>
            {
                ["mainCamera"] = cam,
                ["uiCanvas"] = ui != null ? ui.GetComponent<Canvas>() : null,
                ["cursorCanvas"] = cur != null ? cur.GetComponent<Canvas>() : null,
                ["uiRoot"] = uiRoot,
                ["overlayRoot"] = overlay,
                ["toolbar"] = Scr<ToolbarUI>(uiRoot, "ToolbarScreen"),
                ["playUI"] = Scr<PlayUI>(uiRoot, "PlayScreen"),
                ["menu"] = Scr<MainMenuUI>(uiRoot, "MainMenuScreen"),
                ["themes"] = Scr<ThemeSelectUI>(uiRoot, "ThemeSelectScreen"),
                ["levels"] = Scr<LevelSelectUI>(uiRoot, "LevelSelectScreen"),
                ["settings"] = Scr<SettingsUI>(uiRoot, "SettingsScreen"),
                ["teach"] = Scr<TeachPanel>(uiRoot, "TeachScreen"),
                ["testPanel"] = Scr<RecognitionTestPanel>(uiRoot, "RecognitionTestScreen"),
                ["stickerBook"] = Scr<StickerBookUI>(uiRoot, "StickerBookScreen"),
                ["aiLiveGuessScreen"] = Scr<RectTransform>(uiRoot, "AiLiveGuessScreen"),
                ["timedUI"] = Scr<TimedDrawUI>(uiRoot, "TimedDrawScreen"),
                ["lobby"] = Scr<DuelLobbyUI>(uiRoot, "DuelLobbyScreen"),
                ["lobby3DScreen"] = Scr<RectTransform>(uiRoot, "Lobby3DScreen"),
                ["collectionScreen"] = Scr<RectTransform>(uiRoot, "CollectionScreen"),
                ["toast"] = Scr<ToastUI>(overlay, "Toast"),
                ["inputDialog"] = Scr<InputDialog>(overlay, "InputDialog"),
                ["welcome"] = Scr<WelcomeUI>(uiRoot, "WelcomeScreen"),
                ["login"] = Scr<LoginUI>(uiRoot, "LoginScreen"),
                ["register"] = Scr<RegisterUI>(uiRoot, "RegisterScreen"),
                ["forgotPassword"] = Scr<ForgotPasswordUI>(uiRoot, "ForgotPasswordScreen"),
                ["profile"] = Scr<ProfileUI>(uiRoot, "ProfileScreen"),
                ["privacy"] = Scr<PrivacyUI>(uiRoot, "PrivacyScreen"),
                ["splash"] = Scr<SplashUI>(uiRoot, "SplashScreen"),
                ["onboarding"] = Scr<OnboardingUI>(uiRoot, "OnboardingScreen"),
                ["updateRequired"] = Scr<UpdateRequiredUI>(uiRoot, "UpdateRequiredScreen"),
                ["accountFlow"] = Mgr<Account.AccountFlow>(null),
                ["confirmDialog"] = Scr<ConfirmDialog>(overlay, "ConfirmDialog"),
                ["debugOverlay"] = Scr<DebugOverlay>(overlay, "DebugScreen"),
                ["shapeLabel"] = Scr<ToastUI>(cur != null ? cur.transform : null, "ShapeLabel"),
                ["fader"] = Scr<ScreenFader>(cur != null ? cur.transform : null, "FaderScreen"),
                ["cursor"] = Scr<CursorView>(cur != null ? cur.transform : null, "CursorScreen"),
                ["area"] = Mgr<PlayArea>(null),
                ["flow"] = Mgr<GameFlow>(null),
                ["drawing"] = Mgr<DrawingManager>("Drawing"),
                ["beautifier"] = Mgr<ShapeBeautifier>("Drawing"),
                ["free"] = Mgr<FreeDrawMode>("Drawing"),
                ["guide"] = Mgr<GuideRenderer>("Play"),
                ["demo"] = Mgr<DemoAnimator>("Play"),
                ["confetti"] = Mgr<Confetti>("Play"),
                ["burst"] = Mgr<StarBurst>("Play"),
                ["challenge"] = Mgr<KidPlayController>("Play"),
                ["liveGuess"] = Mgr<AiLiveGuess>("AI"),
                ["aiGuess"] = Mgr<AiGuessController>("AI"),
                ["duel"] = Mgr<DuelController>("AI"),
                ["stage"] = Mgr<Stage3D>("ThreeD"),
                ["lobby3D"] = Mgr<Lobby3D>("ThreeD"),
                ["collection"] = Mgr<CollectionViewer>("ThreeD"),
            };
            var so = new SerializedObject(gs);
            foreach (var kv in map)
            {
                var p = so.FindProperty(kv.Key);
                if (p == null) { Debug.LogWarning("[AirDraw] GameScene không có trường " + kv.Key); continue; }
                if (kv.Value == null) continue;
                if (!all && p.objectReferenceValue != null) continue;
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ 6) Build Profiles

        static void EnsureBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            list.RemoveAll(s => s.path == BootScene || s.path == MainScene || !File.Exists(s.path));
            list.Insert(0, new EditorBuildSettingsScene(MainScene, true));
            list.Insert(0, new EditorBuildSettingsScene(BootScene, true));
            EditorBuildSettings.scenes = list.ToArray();
            Log("• Build Profiles (Scene List): Boot → Main" + (list.Count > 2 ? " (giữ các scene khác phía sau)" : ""));
        }
    }
}
