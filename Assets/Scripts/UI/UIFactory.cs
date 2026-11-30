using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;
using Object = UnityEngine.Object;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hàm tiện ích dựng giao diện uGUI (Text legacy, Image). Tọa độ theo độ phân giải tham chiếu 1920x1080.
    ///
    /// HAI CHẾ ĐỘ:
    /// 1) Dựng mới (mặc định): tạo GameObject như trước. Trình sinh scene (Editor) gọi đúng các hàm Build của
    ///    màn hình ở chế độ này để tạo prefab → bố cục trong prefab = bố cục code.
    /// 2) Gắn vào cái có sẵn (trong BindScope): khi chạy, các màn hình đã nằm sẵn trong scene. Mỗi lần code
    ///    "tạo" một con tên N dưới cha P, UIFactory tìm con thứ k tên N có sẵn dưới P (k = số lần đã hỏi tên đó)
    ///    và DÙNG LẠI nó: không ghi đè vị trí, màu, chữ, sprite mà bạn đã chỉnh trong Editor, chỉ nối lại sự kiện
    ///    (onClick) và tham chiếu. Không tìm thấy (bạn đã xóa, hoặc màn hình mới thêm) → tạo mới như chế độ 1.
    ///    Code gọi Place/Stretch/Anchors cho object được dùng lại → bỏ qua (giữ bố cục của bạn).
    ///
    /// Phần tử mới (nút, thẻ...) được Instantiate từ prefab khuôn (UITemplateLibrary) nếu có.
    /// </summary>
    public static class UIFactory
    {
        static Font _builtinFont;

        /// <summary>Thư viện prefab khuôn (UIThemeBinder đặt). Null → dựng bằng code.</summary>
        public static UITemplateLibrary Templates;
        /// <summary>Tắt khi trình sinh scene dựng chính các prefab khuôn.</summary>
        public static bool UseTemplates = true;

        /// <summary>Font của theme; không có thì font built-in LegacyRuntime.ttf, dự phòng Arial.ttf.</summary>
        public static Font DefaultFont
        {
            get
            {
                var th = UIThemeAsset.ActiveOrNull;
                if (th != null && th.font != null) return th.font;
                if (_builtinFont != null) return _builtinFont;
                try { _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (Exception) { _builtinFont = null; }
                if (_builtinFont == null)
                {
                    try { _builtinFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                    catch (Exception) { _builtinFont = null; }
                }
                if (_builtinFont == null) Debug.LogError("[UIFactory] Không tải được font built-in.");
                return _builtinFont;
            }
        }

        /// <summary>Font tiêu đề + chữ nút (theme.titleFont = Baloo 2), không có thì font nội dung.</summary>
        public static Font TitleFont
        {
            get
            {
                var th = UIThemeAsset.ActiveOrNull;
                return th != null && th.titleFont != null ? th.titleFont : DefaultFont;
            }
        }

        /// <summary>Theme dùng font riêng (TTF trong Assets/Fonts) thay cho font có sẵn của Unity.</summary>
        public static bool HasCustomFonts
        {
            get
            {
                var th = UIThemeAsset.ActiveOrNull;
                return th != null && th.titleFont != null && th.font != null && th.font != _builtinFont && th.font.name != "LegacyRuntime";
            }
        }

        // ------------------------------------------------------------------ chế độ gắn vào cái có sẵn

        static int _bindDepth;
        static readonly Dictionary<(int, string), int> Counters = new Dictionary<(int, string), int>();
        static readonly HashSet<int> Reused = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _bindDepth = 0;
            Counters.Clear();
            Reused.Clear();
        }

        /// <summary>Bắt đầu vùng "gắn vào cái có sẵn": using (UIFactory.BindScope()) { screen.Build(...); }</summary>
        public static IDisposable BindScope()
        {
            if (_bindDepth++ == 0) { Counters.Clear(); Reused.Clear(); }
            return new Scope();
        }

        sealed class Scope : IDisposable
        {
            bool _done;
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                if (--_bindDepth <= 0) { _bindDepth = 0; Counters.Clear(); Reused.Clear(); }
            }
        }

        public static bool Binding => _bindDepth > 0;

        /// <summary>Object này được tạo mới (không phải dùng lại từ scene/prefab) → code được phép đặt bố cục/kiểu.</summary>
        public static bool IsNew(Component c) => c == null || !Reused.Contains(c.gameObject.GetInstanceID());
        public static bool IsNew(GameObject g) => g == null || !Reused.Contains(g.GetInstanceID());

        /// <summary>Tìm con thứ k tên `name` có sẵn dưới `parent` (chỉ trong BindScope).</summary>
        public static bool TryReuse(Transform parent, string name, out Transform found)
        {
            found = null;
            if (_bindDepth <= 0 || parent == null) return false;
            var key = (parent.GetInstanceID(), name);
            Counters.TryGetValue(key, out int k);
            Counters[key] = k + 1;
            int seen = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name != name) continue;
                if (seen == k)
                {
                    found = c;
                    MarkReused(c);
                    return true;
                }
                seen++;
            }
            return false;
        }

        static void MarkReused(Transform t) => Reused.Add(t.gameObject.GetInstanceID());

        /// <summary>Tên object ASCII cho Hierarchy: chữ/số giữ nguyên, ký tự khác → _ hoặc mã uXXXX.</summary>
        public static string SafeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Item";
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' || c == ':' || c == '-' || c == '_' || c == '/') sb.Append('_');
                else if (c >= 128) sb.Append("u").Append(((int)c).ToString("X4"));
            }
            return sb.Length > 0 ? sb.ToString() : "Item";
        }

        public static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>
        /// Tạo phần tử từ prefab khuôn (hoặc dùng lại cái có sẵn, hoặc dựng bằng `build` nếu không có khuôn).
        /// </summary>
        public static GameObject FromTemplate(string templateId, Transform parent, string name, Func<Transform, GameObject> build)
        {
            if (TryReuse(parent, name, out var t)) return t.gameObject;
            var tpl = UseTemplates && Templates != null ? Templates.Get(templateId) : null;
            GameObject go = tpl != null ? InstantiateTemplate(tpl, parent) : build(parent);
            go.name = name;
            return go;
        }

        /// <summary>Instantiate prefab: trong Editor (khi sinh scene) giữ liên kết prefab lồng nhau.</summary>
        public static GameObject InstantiateTemplate(GameObject prefab, Transform parent)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                var inst = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
                if (inst != null) return inst;
            }
#endif
            var go = Object.Instantiate(prefab, parent, false);
            ThemedGraphic.ApplyAll(go);   // prefab khuôn có thể còn màu theme cũ → áp theme hiện tại trước khi điền dữ liệu
            return go;
        }

        /// <summary>Đánh dấu phần giao diện sẽ được lưu thành prefab riêng (xem UIPrefabSection).</summary>
        public static void MarkSection(Component c, string id)
        {
            if (c == null || !IsNew(c)) return;
            GetOrAdd<UIPrefabSection>(c.gameObject).id = id;
        }

        // ------------------------------------------------------------------ dựng

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = GameConfig.ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<AdaptiveCanvasScaler>();   // match 0/1 theo tỉ lệ màn hình
            go.AddComponent<GraphicRaycaster>();       // cú bấm qua EventSystem
            return canvas;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            if (TryReuse(parent, name, out var found))
            {
                var rt = found as RectTransform;
                if (rt != null) return rt;
                // object cũ không có RectTransform → thêm (Unity tự đổi Transform thành RectTransform)
                return found.gameObject.AddComponent<RectTransform>();
            }
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>
        /// Tách graphic khỏi màu theme (ThemedGraphic.color = None) → màu đặt bằng code / trong prefab không bị theme ghi đè
        /// (sprite màu, ảnh minh họa, màu chế độ…).
        /// </summary>
        public static void Untheme(Component c)
        {
            if (c == null) return;
            var tg = c.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
        }

        /// <summary>Đặt anchor + pivot cùng một điểm và vị trí/kích thước (bỏ qua nếu object được dùng lại).</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            if (!IsNew(rt)) return rt;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        // ------------------------------------------------------------------ toạ độ màn hình (Overlay hoặc Camera)

        /// <summary>Camera của canvas chứa rt (null với Screen Space - Overlay).</summary>
        public static Camera CanvasCamera(Transform t)
        {
            var c = t != null ? t.GetComponentInParent<Canvas>() : null;
            if (c == null) return null;
            c = c.rootCanvas;
            return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        }

        /// <summary>Hình chữ nhật của rt theo pixel màn hình.</summary>
        public static Rect ScreenRect(RectTransform rt)
        {
            var cam = CanvasCamera(rt);
            rt.GetWorldCorners(Corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Đặt tâm (pivot) của rt tại một điểm pixel màn hình.</summary>
        public static void SetScreenPosition(RectTransform rt, Vector2 screenPos)
        {
            var parent = rt.parent as RectTransform;
            var cam = CanvasCamera(rt);
            if (parent != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, screenPos, cam, out var world))
                rt.position = world;
            else
                rt.position = screenPos;
        }

        /// <summary>
        /// Chữ/khối bám MÉP TRÊN, co giãn theo chiều ngang (chừa `sideMargin` mỗi bên cho nút góc):
        /// anchor (0,1)-(1,1) thay vì kích thước cố định ở giữa → không tràn trên màn hẹp.
        /// </summary>
        public static RectTransform TopStretch(RectTransform rt, float y, float height, float sideMargin)
            => Layout(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(-2f * sideMargin, height));

        /// <summary>Khối bám MÉP DƯỚI, co giãn theo chiều ngang.</summary>
        public static RectTransform BottomStretch(RectTransform rt, float y, float height, float sideMargin)
            => Layout(rt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(-2f * sideMargin, height));

        /// <summary>Phủ theo tỉ lệ cha (anchor min/max), offset 0.</summary>
        public static RectTransform Fraction(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
            => Anchors(rt, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

        /// <summary>LayoutElement (kích thước mong muốn trong LayoutGroup). Âm = không đặt.</summary>
        public static LayoutElement Element(Component c, float prefWidth = -1, float prefHeight = -1, float flexWidth = -1, float flexHeight = -1)
        {
            var le = GetOrAdd<LayoutElement>(c.gameObject);
            if (!IsNew(c)) return le;   // có sẵn trong scene → giữ chỉnh tay
            if (prefWidth >= 0) { le.preferredWidth = prefWidth; le.minWidth = prefWidth * 0.6f; }   // co lại được khi chật
            if (prefHeight >= 0) { le.preferredHeight = prefHeight; le.minHeight = prefHeight; }
            if (flexWidth >= 0) le.flexibleWidth = flexWidth;
            if (flexHeight >= 0) le.flexibleHeight = flexHeight;
            return le;
        }

        /// <summary>Hàng nút căn giữa (footer của hộp thoại, bảng kết quả): HorizontalLayoutGroup.</summary>
        public static HorizontalLayoutGroup Row(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var g = GetOrAdd<HorizontalLayoutGroup>(rt.gameObject);
            if (!IsNew(rt)) return g;
            g.spacing = spacing;
            g.childAlignment = align;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = g.childForceExpandHeight = false;
            return g;
        }

        /// <summary>Như Place nhưng LUÔN áp dụng (bố cục tự động lúc chạy: thanh công cụ, thông báo...).</summary>
        public static RectTransform PlaceNow(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Co giãn kín cha (bỏ qua nếu object được dùng lại).</summary>
        public static RectTransform Stretch(RectTransform rt)
        {
            if (!IsNew(rt)) return rt;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Co giãn kín cha với lề (bỏ qua nếu object được dùng lại).</summary>
        public static RectTransform Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (!IsNew(rt)) return rt;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        /// <summary>Đặt anchor min/max + lề (bỏ qua nếu object được dùng lại).</summary>
        public static RectTransform Anchors(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (!IsNew(rt)) return rt;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        /// <summary>Đặt đầy đủ anchor, pivot, vị trí, kích thước (bỏ qua nếu object được dùng lại).</summary>
        public static RectTransform Layout(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            if (!IsNew(rt)) return rt;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image CreateImage(Transform parent, string name, Color color, Sprite sprite = null)
            => CreateImage(parent, name, color, sprite, true);

        static Image CreateImage(Transform parent, string name, Color color, Sprite sprite, bool themed)
        {
            var rt = CreateRect(parent, name);
            if (!IsNew(rt))
            {
                var existing = GetOrAdd<Image>(rt.gameObject);
                // Sprite sinh lúc chạy không lưu được vào prefab → gán lại nếu đang trống
                if (existing.sprite == null && sprite != null) existing.sprite = sprite;
                return existing;
            }
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : RenderUtil.White;
            img.color = color;
            img.raycastTarget = false;
            if (themed) Theme(img, color);
            return img;
        }

        public static Image CreatePanel(Transform parent, string name, Color color) => CreateImage(parent, name, color);

        public static Text CreateText(Transform parent, string name, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateRect(parent, name);
            if (!IsNew(rt))
            {
                var existing = GetOrAdd<Text>(rt.gameObject);
                if (existing.font == null) existing.font = DefaultFont;
                return existing;
            }
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = text;
            t.fontSize = UITheme.ScaleFontSize(size);
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = true;
            // Best Fit: tự thu nhỏ chữ (tối đa còn một nửa) để không tràn khung trên màn nhỏ
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Max(10, t.fontSize / 2);
            var tg = Theme(t, color);
            tg.themeFont = true;
            tg.fontSize = UITheme.RoleOf(size);
            tg.baseSize = size;
            return t;
        }

        /// <summary>Gắn ThemedGraphic nếu màu trùng một màu của theme.</summary>
        static ThemedGraphic Theme(Graphic g, Color color)
        {
            var tg = GetOrAdd<ThemedGraphic>(g.gameObject);
            tg.color = UITheme.RoleOf(color);
            return tg;
        }

        /// <summary>Viền mực dày cho chữ trắng trên nền màu (tiêu đề nổi, chữ nút): #2B2D42, 3 đơn vị.</summary>
        public static void AddShadow(Graphic g)
        {
            if (!IsNew(g) || g.GetComponent<Outline>() != null) return;
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.92f);
            o.effectDistance = new Vector2(3, -3);
        }

        /// <summary>Bóng chữ nhẹ (chữ tối trên nền trời): trắng mờ lệch xuống — chữ "nổi" trên nền.</summary>
        public static void AddSoftShadow(Graphic g)
        {
            if (!IsNew(g) || g.GetComponent<Shadow>() != null) return;
            var o = g.gameObject.AddComponent<Shadow>();
            o.effectColor = new Color(1f, 1f, 1f, 0.75f);
            o.effectDistance = new Vector2(0, -3);
        }

        /// <summary>
        /// Nút DwellButton bo tròn: nền + chữ. Kích hoạt bằng giữ con trỏ (dwell), bấm chuột hoặc chạm.
        /// Dùng prefab khuôn "Button" nếu có; nút có sẵn trong scene thì chỉ nối lại onClick.
        /// </summary>
        public static DwellButton CreateButton(Transform parent, string name, string label, Vector2 size,
            Action onClick, int fontSize = 0)
        {
            var go = FromTemplate(UITemplateLibrary.Button, parent, name, p => BuildButton(p, name).gameObject);
            var btn = BindButton(go, onClick);
            if (IsNew(go))
            {
                btn.Rect.sizeDelta = size;
                if (btn.Label != null)
                {
                    btn.Label.text = label;
                    int fs = fontSize > 0 ? fontSize : GameConfig.FontSizeNormal;
                    btn.Label.fontSize = UITheme.ScaleFontSize(fs);
                    btn.Label.resizeTextMaxSize = btn.Label.fontSize;
                    var tg = btn.Label.GetComponent<ThemedGraphic>();
                    if (tg != null) { tg.fontSize = UITheme.RoleOf(fs); tg.baseSize = fs; }
                }
            }
            return btn;
        }

        /// <summary>Dựng nút bằng code (dùng khi không có prefab khuôn, và để tạo chính prefab khuôn).</summary>
        public static DwellButton BuildButton(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.sprite = KidArt.Get("Candy");   // nút kẹo dẻo: mặt + đáy đậm lệch xuống, viền cùng tông (thang xám × màu nút)
            bg.type = Image.Type.Sliced;
            bg.color = UITheme.ButtonNormal;
            bg.raycastTarget = true;   // nền nút nhận cú bấm qua EventSystem (chữ/biểu tượng thì không)
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(200, 100);
            var text = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(go.transform, false);
            text.font = TitleFont;
            text.fontSize = GameConfig.FontSizeNormal;
            text.color = UITheme.ButtonText;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = text.fontSize;
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            // mặt nút cao hơn đáy kẹo 8 đơn vị → chữ căn giữa MẶT nút
            trt.offsetMin = new Vector2(12, 4 + KidArt.CandyLip);
            trt.offsetMax = new Vector2(-12, -6);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            var tg = text.gameObject.AddComponent<ThemedGraphic>();
            tg.color = ThemeColor.None;   // màu chữ nút do DwellButton chọn theo độ sáng nền (trắng viền tối / chữ tối)
            tg.fontSize = ThemeFontSize.Normal;
            tg.fontRole = ThemedGraphic.FontRole.Title;
            var btn = go.AddComponent<DwellButton>();
            btn.Setup(bg, text, null);
            return btn;
        }

        static DwellButton BindButton(GameObject go, Action onClick)
        {
            var btn = GetOrAdd<DwellButton>(go);
            var bg = btn.Background != null ? btn.Background : go.GetComponent<Image>();
            if (bg == null) bg = go.AddComponent<Image>();
            bg.raycastTarget = true;
            var label = btn.Label;
            if (label == null)
            {
                var lt = go.transform.Find("Label");
                if (lt != null) label = lt.GetComponent<Text>();
            }
            if (label != null && label.font == null) label.font = DefaultFont;
            btn.Setup(bg, label, onClick);
            if (btn.Icon == null)
            {
                var it = go.transform.Find("Icon");
                if (it != null) btn.Icon = it.GetComponent<Image>();
            }
            return btn;
        }

        /// <summary>
        /// Nút biểu tượng + chữ nhỏ phía dưới (có thể rỗng) — ưu tiên biểu tượng cho trẻ em.
        /// Biểu tượng lấy từ theme (Assets/Art/UI/Icons) hoặc vẽ bằng code.
        /// </summary>
        public static DwellButton CreateIconButton(Transform parent, string name, string icon, string caption,
            Vector2 size, Action onClick)
        {
            var go = FromTemplate(UITemplateLibrary.IconButton, parent, name, p => BuildIconButton(p, name).gameObject);
            var btn = BindButton(go, onClick);
            if (btn.Icon != null && (IsNew(go) || btn.Icon.sprite == null)) btn.Icon.sprite = IconFactory.Get(icon);
            if (!IsNew(go)) return btn;
            btn.Rect.sizeDelta = size;
            int fs = GameConfig.FontSizeSmall - 4;
            if (btn.Label != null)
            {
                btn.Label.text = caption;
                btn.Label.fontSize = UITheme.ScaleFontSize(fs);
                btn.Label.resizeTextMaxSize = btn.Label.fontSize;
                var tg = btn.Label.GetComponent<ThemedGraphic>();
                if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = fs; }
                var lrt = btn.Label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = new Vector2(1f, 0.32f);
                lrt.offsetMin = new Vector2(4, KidArt.CandyLip + 2);
                lrt.offsetMax = new Vector2(-4, KidArt.CandyLip);
            }
            if (btn.Icon != null)
            {
                var irt = btn.Icon.rectTransform;
                bool noCaption = string.IsNullOrEmpty(caption);
                irt.anchorMin = new Vector2(noCaption ? 0.18f : 0.2f, noCaption ? 0.18f : 0.34f);
                irt.anchorMax = new Vector2(noCaption ? 0.82f : 0.8f, noCaption ? 0.84f : 0.88f);
                irt.offsetMin = irt.offsetMax = new Vector2(0, KidArt.CandyLip * 0.5f);
            }
            return btn;
        }

        public static DwellButton BuildIconButton(Transform parent, string name)
        {
            var btn = BuildButton(parent, name);
            var img = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(btn.transform, false);
            img.sprite = IconFactory.Get("star");
            img.preserveAspect = true;
            img.raycastTarget = false;
            var irt = img.rectTransform;
            irt.anchorMin = new Vector2(0.15f, 0.3f);
            irt.anchorMax = new Vector2(0.85f, 0.88f);
            irt.offsetMin = new Vector2(0, KidArt.CandyLip * 0.5f);
            irt.offsetMax = new Vector2(0, KidArt.CandyLip * 0.5f);
            var lrt = btn.Label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = new Vector2(1f, 0.3f);
            lrt.offsetMin = new Vector2(4, KidArt.CandyLip + 2);
            lrt.offsetMax = new Vector2(-4, KidArt.CandyLip);
            btn.Label.text = "";
            btn.Icon = img;
            return btn;
        }

        public static void SetIcon(DwellButton b, string icon)
        {
            if (b != null && b.Icon != null) b.Icon.sprite = IconFactory.Get(icon);
        }

        /// <summary>Panel bo góc.</summary>
        public static Image CreateRoundedPanel(Transform parent, string name, Color color)
        {
            var img = CreateImage(parent, name, color, KidArt.Get("Panel"));
            if (IsNew(img)) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Thẻ trắng bóng mềm + viền màu (chủ đề, kết quả...). Viền là con "Rim" tô màu riêng.</summary>
        public static Image CreateCard(Transform parent, string name, Color rim)
        {
            var img = CreateImage(parent, name, Color.white, KidArt.Get("Card"));
            if (IsNew(img))
            {
                img.type = Image.Type.Sliced;
                UIFactory.Untheme(img);
            }
            var r = CreateImage(img.transform, "Rim", rim, KidArt.Get("CardRim"));
            if (IsNew(r))
            {
                r.type = Image.Type.Sliced;
                Stretch(r.rectTransform);
                var tg = r.GetComponent<ThemedGraphic>(); if (tg != null && tg.color == ThemeColor.None) tg.color = UITheme.RoleOf(rim);
            }
            r.color = rim;
            return img;
        }

        /// <summary>
        /// Nền tối "Backdrop" (con đầu tiên của parent) phủ TOÀN MÀN HÌNH kể cả ngoài safe area, nhận raycast
        /// (chặn bấm xuống dưới); onClick != null → bấm ra ngoài bảng thì gọi (đóng).
        /// </summary>
        public static Image AddBackdrop(Transform parent, Color color, Action onClick = null)
        {
            var img = CreateImage(parent, "Backdrop", color, RenderUtil.White, false);
            img.raycastTarget = true;
            if (IsNew(img)) img.transform.SetAsFirstSibling();
            GetOrAdd<FullScreenRect>(img.gameObject).Apply();
            if (onClick != null) GetOrAdd<UIBackdrop>(img.gameObject).OnClick = onClick;
            return img;
        }
    }

    /// <summary>
    /// Bảng màu / cỡ chữ giao diện: đọc từ UIThemeAsset.Active (Assets/Settings/UITheme.asset),
    /// không có thì dùng giá trị mặc định.
    /// </summary>
    public static class UITheme
    {
        static UIThemeAsset A => UIThemeAsset.ActiveOrNull;

        public static Color PanelColor => A != null ? A.panel : UIThemeDefaults.Panel;
        public static Color OverlayColor => A != null ? A.overlay : UIThemeDefaults.Overlay;
        public static Color ButtonNormal => A != null ? A.buttonNormal : UIThemeDefaults.ButtonNormal;
        public static Color ButtonHover => A != null ? A.buttonHover : UIThemeDefaults.ButtonHover;
        public static Color ButtonSelected => A != null ? A.buttonSelected : UIThemeDefaults.ButtonSelected;
        public static Color ButtonDisabled => A != null ? A.buttonDisabled : UIThemeDefaults.ButtonDisabled;
        public static Color TextColor => A != null ? A.text : UIThemeDefaults.Text;
        public static Color TextDim => A != null ? A.textDim : UIThemeDefaults.TextDim;
        public static Color Accent => A != null ? A.accent : UIThemeDefaults.Accent;
        public static Color DwellRing => A != null ? A.dwellRing : UIThemeDefaults.DwellRing;
        public static Color Primary => A != null ? A.primary : UIThemeDefaults.Primary;
        public static Color ButtonText => A != null ? A.buttonText : UIThemeDefaults.ButtonText;

        /// <summary>Màu tươi cho thẻ chủ đề, pháo giấy, tô màu bức vẽ.</summary>
        public static Color[] Bright => A != null && A.bright != null && A.bright.Length > 0 ? A.bright : UIThemeDefaults.Bright;

        public static Color Get(ThemeColor role)
        {
            if (A != null) return A.Get(role);
            switch (role)
            {
                case ThemeColor.Panel: return UIThemeDefaults.Panel;
                case ThemeColor.Overlay: return UIThemeDefaults.Overlay;
                case ThemeColor.ButtonNormal: return UIThemeDefaults.ButtonNormal;
                case ThemeColor.ButtonHover: return UIThemeDefaults.ButtonHover;
                case ThemeColor.ButtonSelected: return UIThemeDefaults.ButtonSelected;
                case ThemeColor.ButtonDisabled: return UIThemeDefaults.ButtonDisabled;
                case ThemeColor.Text: return UIThemeDefaults.Text;
                case ThemeColor.TextDim: return UIThemeDefaults.TextDim;
                case ThemeColor.Accent: return UIThemeDefaults.Accent;
                case ThemeColor.DwellRing: return UIThemeDefaults.DwellRing;
                case ThemeColor.Primary: return UIThemeDefaults.Primary;
                case ThemeColor.ButtonText: return UIThemeDefaults.ButtonText;
            }
            int b = role - ThemeColor.Bright0;
            return b >= 0 && b < UIThemeDefaults.Bright.Length ? UIThemeDefaults.Bright[b] : Color.white;
        }

        /// <summary>Đoán vai trò của một màu (trùng màu nào của theme hiện tại).</summary>
        public static ThemeColor RoleOf(Color c)
        {
            if (c == Primary) return ThemeColor.Primary;
            if (c == Accent) return ThemeColor.Accent;
            if (c == TextColor) return ThemeColor.Text;
            if (c == TextDim) return ThemeColor.TextDim;
            if (c == PanelColor) return ThemeColor.Panel;
            if (c == OverlayColor) return ThemeColor.Overlay;
            if (c == ButtonNormal) return ThemeColor.ButtonNormal;
            if (c == ButtonSelected) return ThemeColor.ButtonSelected;
            if (c == ButtonHover) return ThemeColor.ButtonHover;
            if (c == ButtonDisabled) return ThemeColor.ButtonDisabled;
            if (c == DwellRing) return ThemeColor.DwellRing;
            var br = Bright;
            for (int i = 0; i < br.Length && i < 7; i++)
                if (c == br[i]) return ThemeColor.Bright0 + i;
            return ThemeColor.None;
        }

        public static ThemeFontSize RoleOf(int size)
        {
            if (size == GameConfig.FontSizeSmall) return ThemeFontSize.Small;
            if (size == GameConfig.FontSizeNormal) return ThemeFontSize.Normal;
            if (size == GameConfig.FontSizeLarge) return ThemeFontSize.Large;
            if (size == GameConfig.FontSizeHuge) return ThemeFontSize.Huge;
            return ThemeFontSize.Custom;
        }

        public static int FontSize(ThemeFontSize role, int baseSize)
        {
            switch (role)
            {
                case ThemeFontSize.Small: return A != null ? A.fontSmall : GameConfig.FontSizeSmall;
                case ThemeFontSize.Normal: return A != null ? A.fontNormal : GameConfig.FontSizeNormal;
                case ThemeFontSize.Large: return A != null ? A.fontLarge : GameConfig.FontSizeLarge;
                case ThemeFontSize.Huge: return A != null ? A.fontHuge : GameConfig.FontSizeHuge;
                case ThemeFontSize.Custom: return baseSize > 0 ? Mathf.Max(1, Mathf.RoundToInt(baseSize * (A != null ? A.fontScale : 1f))) : 0;
                default: return 0;
            }
        }

        /// <summary>Cỡ chữ thực tế cho một cỡ "thiết kế" (chuẩn → theo theme, còn lại × fontScale).</summary>
        public static int ScaleFontSize(int size)
        {
            int s = FontSize(RoleOf(size), size);
            return s > 0 ? s : size;
        }
    }
}
