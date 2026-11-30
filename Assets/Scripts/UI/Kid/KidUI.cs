using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Thành phần giao diện trẻ em dùng chung (dựng bằng UIFactory → nằm trong prefab, chỉnh được trong Editor):
    /// tiêu đề chữ mực, logo nhiều màu, nút tròn kẹo dẻo, nút "viên kẹo" icon + chữ, bộ đếm sao, công tắc lớn,
    /// màn trống/lỗi có Bi + một nút hành động.
    /// </summary>
    public static class KidUI
    {
        /// <summary>Tiêu đề chữ mực #2B2D42 (Baloo 2) có bóng trắng nhẹ trên nền trời.</summary>
        public static Text Title(Transform parent, string name, string text, int size, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UIFactory.CreateText(parent, name, text, size, UITheme.TextColor, align, FontStyle.Bold);
            UIFactory.AddSoftShadow(t);
            return t;
        }

        /// <summary>Chữ tô nhiều màu (mỗi chữ cái một màu bút sáp) + viền mực dày — logo, lời khen.</summary>
        public static string Rainbow(string text, int offset = 0)
        {
            var colors = KidPalette.Bright;
            var sb = new System.Text.StringBuilder();
            int k = offset;
            foreach (char ch in text)
            {
                if (char.IsWhiteSpace(ch)) { sb.Append(ch); continue; }
                var c = colors[k++ % 6];
                sb.Append("<color=#").Append(ColorHex(c)).Append('>').Append(ch).Append("</color>");
            }
            return sb.ToString();
        }

        public static string ColorHex(Color c) =>
            $"{Mathf.RoundToInt(c.r * 255):X2}{Mathf.RoundToInt(c.g * 255):X2}{Mathf.RoundToInt(c.b * 255):X2}";

        /// <summary>Logo/tiêu đề nhiều màu có viền mực (đọc rõ trên nền trời và trên giấy).</summary>
        public static Text RainbowTitle(Transform parent, string name, string text, int size)
        {
            var t = UIFactory.CreateText(parent, name, Rainbow(text), size, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Untheme(t);
            if (UIFactory.IsNew(t))
            {
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = KidPalette.Ink;
                o.effectDistance = new Vector2(4, -4);
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(KidPalette.Ink.r, KidPalette.Ink.g, KidPalette.Ink.b, 0.35f);
                sh.effectDistance = new Vector2(0, -9);
            }
            return t;
        }

        /// <summary>Ô màu tròn kẹo dẻo không chữ (bảng màu, màu tô, ô cỡ tẩy…). Màu là dữ liệu → luôn đặt.</summary>
        public static DwellButton Swatch(Transform parent, string name, Color color, float size, Action onClick, float hoverScale = 1.12f)
        {
            var b = UIFactory.CreateButton(parent, name, "", Vector2.one * size, onClick);
            if (UIFactory.IsNew(b))
            {
                b.Background.sprite = KidArt.Get("CandyCircle");
                b.Background.type = Image.Type.Simple;
                b.Background.preserveAspect = true;
                b.HoverScale = hoverScale;
            }
            b.NormalColor = color;
            return b;
        }

        /// <summary>
        /// Bảng cỡ tẩy (dùng chung Tự do / Thách đấu / Kiểm tra): panel trắng bo tròn đánh dấu section `section` + các ô tròn trắng
        /// "EraserSize&lt;i&gt;" có chấm mực to dần theo GameConfig.EraserRadii, xếp một hàng ngang. `size` = cỡ panel vừa khít
        /// (người gọi tự Place). Panel tạo ra đang ẨN.
        /// </summary>
        public static RectTransform EraserSizePanel(Transform parent, string name, string section, float cell,
            System.Collections.Generic.List<DwellButton> buttons, Action<int> onPick, out Vector2 size)
        {
            const float gap = 14f, pad = 16f;
            buttons.Clear();
            var panel = UIFactory.CreateRoundedPanel(parent, name, UITheme.PanelColor);
            var rt = panel.rectTransform;
            UIFactory.MarkSection(panel, section);
            UIHitTest.Register(rt);
            int n = GameConfig.EraserRadii.Length;
            float maxR = GameConfig.EraserRadii[n - 1];
            size = new Vector2(n * cell + (n - 1) * gap + 2 * pad, cell + 2 * pad);
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var b = Swatch(rt, "EraserSize" + i, Color.white, cell, () => onPick?.Invoke(idx), 1.1f);
                UIFactory.Place(b.Rect, new Vector2(0f, 0.5f), new Vector2(pad + i * (cell + gap), 0f), Vector2.one * cell);
                var dot = UIFactory.CreateImage(b.Rect, "Dot", KidPalette.Ink, KidArt.Get("CandyCircle"));
                if (UIFactory.IsNew(dot))
                {
                    dot.raycastTarget = false;
                    dot.preserveAspect = true;
                    float k = Mathf.Lerp(0.16f, 0.62f, GameConfig.EraserRadii[i] / maxR);   // chấm to dần theo bán kính
                    float m = (1f - k) * 0.5f;
                    UIFactory.Anchors(dot.rectTransform, new Vector2(m, m + 0.03f), new Vector2(1f - m, 1f - m + 0.03f), Vector2.zero, Vector2.zero);
                }
                buttons.Add(b);
            }
            rt.gameObject.SetActive(false);
            return rt;
        }

        /// <summary>Nút tròn kẹo dẻo (biểu tượng lớn, không chữ hoặc chữ nhỏ dưới).</summary>
        public static DwellButton RoundButton(Transform parent, string name, string icon, Color color, float size, Action onClick, string caption = "")
        {
            var b = UIFactory.CreateIconButton(parent, name, icon, caption, Vector2.one * size, onClick);
            if (UIFactory.IsNew(b))
            {
                b.Background.sprite = KidArt.Get("CandyCircle");
                b.Background.type = Image.Type.Simple;
                b.Background.preserveAspect = true;
                b.NormalColor = color;
            }
            return b;
        }

        /// <summary>Nút "viên kẹo" dài: biểu tượng bên trái + 1–2 từ (nút hành động chính/phụ).</summary>
        public static DwellButton PillButton(Transform parent, string name, string icon, string label, Color color, Vector2 size, Action onClick, int fontSize = 40)
        {
            var b = UIFactory.CreateIconButton(parent, name, icon, label, size, onClick);
            if (UIFactory.IsNew(b))
            {
                b.NormalColor = color;
                if (b.Icon != null)
                {
                    var irt = b.Icon.rectTransform;
                    irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0f, 1f);
                    irt.pivot = new Vector2(0f, 0.5f);
                    float ih = size.y * 0.5f;
                    irt.sizeDelta = new Vector2(ih, -size.y + ih);
                    irt.anchoredPosition = new Vector2(size.y * 0.32f, KidArt.CandyLip * 0.5f);
                }
                if (b.Label != null)
                {
                    var lrt = b.Label.rectTransform;
                    lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
                    lrt.offsetMin = new Vector2(size.y * 0.32f + size.y * 0.5f + 8f, KidArt.CandyLip + 2f);
                    lrt.offsetMax = new Vector2(-24f, -6f);
                    b.Label.alignment = TextAnchor.MiddleCenter;
                    b.Label.fontSize = UITheme.ScaleFontSize(fontSize);
                    b.Label.resizeTextMaxSize = b.Label.fontSize;
                    var tg = b.Label.GetComponent<ThemedGraphic>();
                    if (tg != null) { tg.fontSize = ThemeFontSize.Custom; tg.baseSize = fontSize; }
                }
            }
            return b;
        }

        /// <summary>Viên "⭐ 12" (nền trắng, chữ mực) — tổng sao, sao chủ đề.</summary>
        public static Text StarCounter(Transform parent, string name, Vector2 size)
        {
            var bg = UIFactory.CreateImage(parent, name, Color.white, KidArt.Get("Pill"));
            if (UIFactory.IsNew(bg))
            {
                bg.type = Image.Type.Sliced;
                bg.rectTransform.sizeDelta = size;
                UIFactory.Untheme(bg);
            }
            var star = UIFactory.CreateImage(bg.transform, "Star", Color.white, KidArt.Get("StarGold"));
            if (UIFactory.IsNew(star))
            {
                star.preserveAspect = true;
                UIFactory.Layout(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 2f), new Vector2(size.y * 0.95f, size.y * 0.95f));
                UIFactory.Untheme(star);
            }
            var t = UIFactory.CreateText(bg.transform, "CountText", "0", Mathf.RoundToInt(size.y * 0.6f), UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(t.rectTransform, new Vector2(size.y + 6f, 2f), new Vector2(-16f, -2f));
            return t;
        }

        /// <summary>Nghiêng "vui tay" ±2° cố định theo chỉ số (thẻ, khinh khí cầu, ô sticker) — không đổi mỗi lần mở.</summary>
        public static void PlayfulTilt(Transform t, int index)
        {
            if (t == null) return;
            float a = ((index * 7919) % 9 - 4) * 0.5f;   // −2 … +2 độ
            t.localEulerAngles = new Vector3(0f, 0f, a);
        }

        /// <summary>Hàng 3 ngôi sao (vàng = đạt, xám = chưa).</summary>
        public static Image[] StarRow(Transform parent, string prefix, float size, float gap)
        {
            var stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var s = UIFactory.CreateImage(parent, prefix + i, Color.white, KidArt.Get("StarEmpty"));
                if (UIFactory.IsNew(s))
                {
                    s.preserveAspect = true;
                    UIFactory.Untheme(s);
                    UIFactory.Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * (size + gap), i == 1 ? size * 0.12f : 0f), Vector2.one * size);
                }
                stars[i] = s;
            }
            return stars;
        }

        public static void SetStars(Image[] stars, int count)
        {
            for (int i = 0; i < stars.Length; i++)
                if (stars[i] != null) stars[i].sprite = KidArt.Get(i < count ? "StarGold" : "StarEmpty");
        }

        /// <summary>Màn trống / lỗi / mất mạng: Bi với biểu cảm phù hợp + một câu ngắn + MỘT nút hành động.</summary>
        public static RectTransform EmptyState(Transform parent, string name, MascotMood mood, string message, string buttonLabel, string icon, Action onClick,
            out MascotView mascot, out DwellButton button, out Text text)
        {
            var root = UIFactory.CreateRect(parent, name);
            UIFactory.Stretch(root);
            mascot = MascotView.Create(root, "Mascot", 300f, null);
            UIFactory.Place(mascot.Rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(200f, 300f));
            mascot.SetMood(mood);
            text = Title(root, "MessageText", message, 44);
            UIFactory.Layout(text.rectTransform, new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(0f, 110f));
            float h = Mathf.Max(120f, UIMetrics.MinTouch);
            button = PillButton(root, "ActionButton", icon, buttonLabel, UITheme.Primary, new Vector2(420f, h), onClick);
            UIFactory.Place(button.Rect, new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(420f, h));
            return root;
        }
    }

    /// <summary>
    /// Công tắc lớn bật/tắt (Cài đặt): rãnh viên kẹo (xanh lá = bật, xám = tắt) + núm trắng trượt; bấm cả hàng được.
    /// </summary>
    public class KidToggle : MonoBehaviour
    {
        [SerializeField] DwellButton _button;
        [SerializeField] RectTransform _knob;
        bool _on;
        public event Action<bool> Changed;
        public bool On => _on;
        public DwellButton Button => _button;

        public static KidToggle Create(Transform parent, string name, Vector2 size)
        {
            var b = UIFactory.CreateButton(parent, name, "", size, null);
            var t = UIFactory.GetOrAdd<KidToggle>(b.gameObject);
            t._button = b;
            if (UIFactory.IsNew(b))
            {
                b.Background.sprite = KidArt.Get("PillOutlined");
                b.Background.type = Image.Type.Sliced;
                b.Background.pixelsPerUnitMultiplier = 60f / size.y;
                b.HoverScale = 1.03f;
            }
            var knob = UIFactory.CreateImage(b.transform, "Knob", Color.white, KidArt.Get("SwitchKnob"));
            t._knob = knob.rectTransform;
            if (UIFactory.IsNew(knob))
            {
                knob.preserveAspect = true;
                UIFactory.Untheme(knob);
                UIFactory.Layout(t._knob, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.5f, 0f), Vector2.one * (size.y * 0.92f));
            }
            b.SetOnClick(() => t.Set(!t._on, true));
            return t;
        }

        public void Set(bool on, bool notify = false)
        {
            bool changed = on != _on;
            _on = on;
            if (_button != null)
            {
                _button.NormalColor = on ? KidPalette.Green : KidPalette.Locked;
                _button.HoverColor = KidPalette.Lighter(_button.NormalColor, 0.15f);
            }
            if (_knob != null)
            {
                var parent = (RectTransform)_knob.parent;
                float w = parent.rect.width > 1f ? parent.rect.width : parent.sizeDelta.x;
                float h = parent.rect.height > 1f ? parent.rect.height : parent.sizeDelta.y;
                float x = on ? w - h * 0.5f : h * 0.5f;
                var from = _knob.anchoredPosition;
                var to = new Vector2(x, 0f);
                var knob = _knob;
                UITween.Run(knob, "knob", 0.2f, Ease.OutBack, v => { if (knob != null) knob.anchoredPosition = Vector2.LerpUnclamped(from, to, v); });
            }
            if (notify && changed) Changed?.Invoke(on);
        }
    }
}
