using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hộp thoại nhập (phủ trên cùng, CursorCanvas): 
    /// - Cổng phụ huynh "Hỏi bố mẹ nhé!": phép nhân 2 chữ số ngẫu nhiên (trẻ nhỏ khó tự làm) trước khi tạo tài khoản.
    /// - Gõ xác nhận (vd. "XOA" trước khi xóa tài khoản).
    /// </summary>
    public class InputDialog : MonoBehaviour
    {
        static InputDialog _instance;
        [SerializeField] RectTransform _root, _panel;
        [SerializeField] Text _title, _message, _error;
        [SerializeField] InputField _input;
        Func<string, bool> _check;
        Action _ok;
        /// <summary>Đáp án đang chờ (PlayMode test đọc để trả lời cổng phụ huynh).</summary>
        public static string ExpectedAnswer { get; private set; }

        public static void Init(Transform parent)
        {
            var host = UIFactory.CreateRect(parent, "InputDialog");
            UIFactory.Stretch(host);
            UIFactory.GetOrAdd<InputDialog>(host.gameObject).Build(host);
        }

        public void Build(Transform parent)
        {
            _instance = this;
            _root = UIFactory.CreateRect(parent, "DialogRoot");
            UIFactory.Stretch(_root);
            UIFactory.AddBackdrop(_root, UITheme.OverlayColor, Hide);
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            _panel = panel.rectTransform;
            // Ổ khóa: cổng dành cho bố mẹ
            var lockImg = UIFactory.CreateImage(panel.transform, "LockBadge", Color.white, KidArt.Get("LockBadge"));
            if (UIFactory.IsNew(lockImg))
            {
                lockImg.preserveAspect = true;
                var ltg = lockImg.GetComponent<ThemedGraphic>(); if (ltg != null) ltg.color = ThemeColor.None;
            }
            UIFactory.Place(lockImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 46f), new Vector2(110, 110));
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.24f, 0.18f), new Vector2(0.76f, 0.82f));
            UIHitTest.Register(panel.rectTransform);
            UIFactory.GetOrAdd<KeyboardAvoider>(panel.gameObject);
            var col = UIFactory.CreateRect(panel.transform, "Content");
            UIFactory.Stretch(col, new Vector2(50, 40), new Vector2(-50, -40));
            var v = UIFactory.GetOrAdd<VerticalLayoutGroup>(col.gameObject);
            if (UIFactory.IsNew(col)) { v.spacing = 20; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false; v.childAlignment = TextAnchor.MiddleCenter; }
            _title = KidUI.Title(col, "TitleText", "Hỏi bố mẹ nhé!", 56);
            UIFactory.Element(_title, -1, 80);
            _message = UIFactory.CreateText(col, "MessageText", "", 40, UITheme.TextColor);
            UIFactory.Element(_message, -1, 110);
            _input = FormWidgets.CreateInput(col, "AnswerInput", "Câu trả lời", InputField.ContentType.Standard, 20);
            _error = FormWidgets.CreateError(col);
            var buttons = UIFactory.CreateRect(col, "Buttons");
            UIFactory.Row(buttons, 40f);
            float h = Mathf.Max(100f, UIMetrics.MinTouch);
            UIFactory.Element(buttons, -1, h);
            var ok = UIFactory.CreateButton(buttons, "OkButton", "Đồng ý", new Vector2(320, h), Submit, 38);
            if (UIFactory.IsNew(ok)) ok.NormalColor = KidPalette.Green;
            UIFactory.Element(ok, 320, h);
            var cancel = UIFactory.CreateButton(buttons, "CancelButton", "Hủy", new Vector2(320, h), Hide, 38);
            UIFactory.Element(cancel, 320, h);
            _input.onSubmit.RemoveAllListeners();
            _input.onSubmit.AddListener(_ => Submit());
            _root.gameObject.SetActive(false);
        }

        /// <summary>Cổng phụ huynh: a × b (a 6–9, b 6–9).</summary>
        public static void ShowParentGate(Action onPassed)
        {
            int a = UnityEngine.Random.Range(6, 10), b = UnityEngine.Random.Range(6, 10);
            Open("Hỏi bố mẹ nhé!", $"Bố mẹ giúp bé trả lời:\n{a} × {b} = ?", "", (a * b).ToString(), InputField.ContentType.IntegerNumber, onPassed);
        }

        /// <summary>Gõ đúng chữ `expected` mới tiếp tục.</summary>
        public static void ShowPrompt(string message, string placeholder, string expected, Action onOk) =>
            Open("Xác nhận", message, placeholder, expected, InputField.ContentType.Standard, onOk);

        static void Open(string title, string message, string placeholder, string expected, InputField.ContentType type, Action onOk)
        {
            if (_instance == null) { onOk?.Invoke(); return; }
            var d = _instance;
            ExpectedAnswer = expected;
            d._check = s => string.Equals((s ?? "").Trim(), expected, StringComparison.OrdinalIgnoreCase);
            d._ok = onOk;
            d._title.text = title;
            d._message.text = message;
            d._input.contentType = type;
            d._input.text = "";
            if (d._input.placeholder is Text ph) ph.text = string.IsNullOrEmpty(placeholder) ? "Câu trả lời" : placeholder;
            FormWidgets.SetError(d._error, null);
            d._root.gameObject.SetActive(true);
            d.transform.SetAsLastSibling();
            UITween.PopIn(d._panel);
        }

        public static bool Visible => _instance != null && _instance._root.gameObject.activeSelf;

        /// <summary>Test: nhập câu trả lời và bấm Đồng ý.</summary>
        public static void Answer(string text)
        {
            if (_instance == null) return;
            _instance._input.text = text;
            _instance.Submit();
        }

        void Submit()
        {
            if (_check != null && !_check(_input.text)) { FormWidgets.SetError(_error, "Chưa đúng, thử lại nhé."); return; }
            var ok = _ok;
            Hide();
            ok?.Invoke();
        }

        void Hide()
        {
            _root.gameObject.SetActive(false);
            ExpectedAnswer = null;
        }

        /// <summary>Đóng hộp thoại đang mở (nếu có) — dùng khi chụp ảnh / test.</summary>
        public static void Close() { if (_instance != null) _instance.Hide(); }

        void OnDestroy() { if (_instance == this) _instance = null; }
    }
}
