using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hàm tiện ích dựng giao diện uGUI bằng code (Text legacy, Image).
    /// Tọa độ tính theo độ phân giải tham chiếu 1920x1080 (CanvasScaler tự co giãn).
    /// </summary>
    public static class UIFactory
    {
        static Font _font;

        /// <summary>Font built-in: LegacyRuntime.ttf (Unity 2022.2+), dự phòng Arial.ttf (bản cũ).</summary>
        public static Font DefaultFont
        {
            get
            {
                if (_font != null) return _font;
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (System.Exception) { _font = null; }
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                    catch (System.Exception) { _font = null; }
                }
                if (_font == null) Debug.LogError("[UIFactory] Không tải được font built-in.");
                return _font;
            }
        }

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
            return canvas;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Đặt anchor + pivot cùng một điểm và vị trí/kích thước.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Co giãn kín cha.</summary>
        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image CreateImage(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var rt = CreateRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : RenderUtil.White;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image CreatePanel(Transform parent, string name, Color color)
        {
            return CreateImage(parent, name, color);
        }

        public static Text CreateText(Transform parent, string name, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateRect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            return t;
        }

        /// <summary>Thêm viền đổ bóng cho chữ dễ đọc trên nền tối/sáng.</summary>
        public static void AddShadow(Graphic g)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.8f);
            o.effectDistance = new Vector2(2, -2);
        }

        /// <summary>
        /// Tạo nút DwellButton: nền + chữ. Kích hoạt bằng giữ con trỏ (dwell) hoặc bấm chuột.
        /// </summary>
        public static DwellButton CreateButton(Transform parent, string name, string label, Vector2 size,
            System.Action onClick, int fontSize = 0)
        {
            var bg = CreateImage(parent, name, UITheme.ButtonNormal);
            bg.rectTransform.sizeDelta = size;
            var text = CreateText(bg.transform, "Label", label, fontSize > 0 ? fontSize : GameConfig.FontSizeNormal,
                UITheme.TextColor);
            Stretch(text.rectTransform);
            var btn = bg.gameObject.AddComponent<DwellButton>();
            btn.Setup(bg, text, onClick);
            return btn;
        }
    }

    /// <summary>Bảng màu giao diện.</summary>
    public static class UITheme
    {
        public static readonly Color PanelColor = new Color(0.12f, 0.14f, 0.2f, 0.92f);
        public static readonly Color OverlayColor = new Color(0f, 0f, 0f, 0.6f);
        public static readonly Color ButtonNormal = new Color(0.22f, 0.26f, 0.36f, 0.95f);
        public static readonly Color ButtonHover = new Color(0.32f, 0.42f, 0.62f, 1f);
        public static readonly Color ButtonSelected = new Color(0.25f, 0.6f, 0.45f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.18f, 0.18f, 0.2f, 0.7f);
        public static readonly Color TextColor = new Color(0.95f, 0.96f, 1f);
        public static readonly Color TextDim = new Color(0.7f, 0.74f, 0.82f);
        public static readonly Color Accent = new Color(1f, 0.8f, 0.25f);
        public static readonly Color DwellRing = new Color(0.4f, 0.9f, 1f);
    }
}
