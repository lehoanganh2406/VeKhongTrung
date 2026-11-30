using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Ô nhập chuẩn (uGUI InputField legacy Text): nền bo góc, chữ + placeholder theo theme, bàn phím điện thoại tự mở.
    /// Mật khẩu: ẩn ký tự + nút "con mắt" để xem. Dùng trong các màn Đăng nhập / Đăng ký / Quên mật khẩu / Hồ sơ.
    /// </summary>
    public static class FormWidgets
    {
        public static InputField CreateInput(Transform parent, string name, string placeholder, InputField.ContentType type,
            int maxLength = 64, float height = 96f)
        {
            // Ô nhập dạng viên kẹo xanh nhạt có viền, chữ mực
            var bg = UIFactory.CreateImage(parent, name, KidPalette.Hex("#EEF4FA"), KidArt.Get("PillOutlined"));
            if (UIFactory.IsNew(bg)) { bg.type = Image.Type.Sliced; UIFactory.Untheme(bg); }
            bg.raycastTarget = true;
            UIFactory.Element(bg, -1, height);
            var input = UIFactory.GetOrAdd<InputField>(bg.gameObject);
            var text = UIFactory.CreateText(bg.transform, "Text", "", 38, UITheme.TextColor, TextAnchor.MiddleLeft);
            UIFactory.Stretch(text.rectTransform, new Vector2(34, 6), new Vector2(type == InputField.ContentType.Password ? -110 : -34, -6));
            text.supportRichText = false;
            text.resizeTextForBestFit = false;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            var ph = UIFactory.CreateText(bg.transform, "Placeholder", placeholder, 34, UITheme.TextDim, TextAnchor.MiddleLeft);
            UIFactory.Stretch(ph.rectTransform, new Vector2(34, 6), new Vector2(-34, -6));
            ph.resizeTextForBestFit = false;
            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = bg;
            input.contentType = type;
            input.characterLimit = maxLength;
            input.lineType = InputField.LineType.SingleLine;
            if (type == InputField.ContentType.Password) AddPasswordToggle(input, height);
            return input;
        }

        static void AddPasswordToggle(InputField input, float height)
        {
            float s = Mathf.Min(height - 12f, 84f);
            var eye = KidUI.RoundButton(input.transform, "ShowPasswordButton", "eye", KidPalette.Blue, s, null);
            UIFactory.Place(eye.Rect, new Vector2(1f, 0.5f), new Vector2(-8f, 0f), Vector2.one * s);
            UIFactory.GetOrAdd<LayoutElement>(eye.gameObject).ignoreLayout = true;
            eye.SetOnClick(() =>
            {
                bool hidden = input.contentType == InputField.ContentType.Password;
                input.contentType = hidden ? InputField.ContentType.Standard : InputField.ContentType.Password;
                input.ForceLabelUpdate();
                eye.Selected = hidden;
            });
        }

        /// <summary>Ô hiển thị lỗi (đỏ, ẩn khi trống).</summary>
        public static Text CreateError(Transform parent, string name = "ErrorText")
        {
            // Đỏ đậm dịu (#C53030: tương phản 5.9:1 trên nền trắng)
            var t = UIFactory.CreateText(parent, name, "", 32, KidPalette.Hex("#C53030"), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Element(t, -1, 80f);
            var tg = t.GetComponent<ThemedGraphic>();
            if (tg != null) tg.color = ThemeColor.None;
            t.gameObject.SetActive(false);
            return t;
        }

        public static void SetError(Text t, string message)
        {
            if (t == null) return;
            t.text = message ?? "";
            t.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        /// <summary>Nút chữ nhỏ dạng liên kết ("Quên mật khẩu?").</summary>
        public static DwellButton CreateLink(Transform parent, string name, string label, Action onClick, float height = 70f)
        {
            var b = UIFactory.CreateButton(parent, name, label, new Vector2(400, height), onClick, 30);
            if (UIFactory.IsNew(b)) b.NormalColor = KidPalette.Hex("#E7EEF6");
            UIFactory.Element(b, -1, height);
            return b;
        }
    }
}
