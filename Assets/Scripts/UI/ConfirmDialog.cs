using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hộp thoại xác nhận "Đồng ý / Hủy" (phủ trên cùng). Có sẵn trong scene (prefab ConfirmDialog) hoặc tự tạo.
    /// Kiểu trẻ em: bảng trắng, Bi Bút Chì ngạc nhiên bên trái, nút "Đồng ý" đỏ dịu (thao tác nguy hiểm), "Hủy" xanh.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        static ConfirmDialog _instance;
        [SerializeField] RectTransform _root, _panel;
        [SerializeField] MascotView _mascot;
        [SerializeField] Text _message;
        Action _onYes;

        /// <summary>Tạo hộp thoại mới dưới parent (khi scene chưa có sẵn).</summary>
        public static void Init(Transform parent)
        {
            var host = UIFactory.CreateRect(parent, "ConfirmDialog");
            UIFactory.Stretch(host);
            UIFactory.GetOrAdd<ConfirmDialog>(host.gameObject).Build(host);
        }

        /// <summary>Dựng (hoặc gắn vào cái có sẵn) bên trong host và đăng ký làm hộp thoại dùng chung.</summary>
        public void Build(Transform parent)
        {
            _instance = this;
            _root = UIFactory.CreateRect(parent, "ConfirmRoot");
            UIFactory.Stretch(_root);
            UIFactory.AddBackdrop(_root, UITheme.OverlayColor, Hide);   // bấm ra ngoài = Hủy
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            _panel = panel.rectTransform;
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.2f, 0.25f), new Vector2(0.8f, 0.75f));
            UIHitTest.Register(panel.rectTransform);
            var size = UIMetrics.AtLeast(new Vector2(340, 120));
            _mascot = MascotView.Create(panel.transform, "Mascot", 230f, null);
            UIFactory.Place(_mascot.Rect, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(154f, 230f));
            _message = UIFactory.CreateText(panel.transform, "MessageText", "", 42, UITheme.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(_message.rectTransform, new Vector2(220, size.y + 60), new Vector2(-50, -30));
            var buttons = UIFactory.CreateRect(panel.transform, "Buttons");
            UIFactory.BottomStretch(buttons, 35f, size.y, 30f);
            UIFactory.Row(buttons, 40f);
            var yes = UIFactory.CreateButton(buttons, "YesButton", "Đồng ý", size, () => { Hide(); _onYes?.Invoke(); });
            if (UIFactory.IsNew(yes)) yes.NormalColor = KidPalette.TryAgain;
            UIFactory.Element(yes, size.x, size.y);
            var no = UIFactory.CreateButton(buttons, "NoButton", "Hủy", size, Hide);
            UIFactory.Element(no, size.x, size.y);
            _root.gameObject.SetActive(false);
        }

        public static void Show(string message, Action onYes)
        {
            if (_instance == null) { onYes?.Invoke(); return; }
            _instance._message.text = message;
            _instance._onYes = onYes;
            _instance._root.gameObject.SetActive(true);
            _instance.transform.SetAsLastSibling();
            if (_instance._mascot != null) _instance._mascot.SetMood(MascotMood.Surprised);
            UITween.PopIn(_instance._panel);
        }

        void Hide() => _root.gameObject.SetActive(false);

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
