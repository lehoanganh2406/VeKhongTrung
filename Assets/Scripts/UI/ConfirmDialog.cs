using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Hộp thoại xác nhận "Đồng ý / Hủy" (phủ trên cùng). Có sẵn trong scene (prefab ConfirmDialog) hoặc tự tạo.
    /// </summary>
    public class ConfirmDialog : MonoBehaviour
    {
        static ConfirmDialog _instance;
        [SerializeField] RectTransform _root;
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
            UIFactory.AddBackdrop(_root, new Color(0, 0, 0, 0.7f), Hide);   // bấm ra ngoài = Hủy
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Fraction(panel.rectTransform, new Vector2(0.22f, 0.27f), new Vector2(0.78f, 0.73f));
            UIHitTest.Register(panel.rectTransform);
            var size = UIMetrics.AtLeast(new Vector2(360, 110));
            _message = UIFactory.CreateText(panel.transform, "MessageText", "", 40, Color.white);
            UIFactory.Stretch(_message.rectTransform, new Vector2(50, size.y + 60), new Vector2(-50, -30));
            var buttons = UIFactory.CreateRect(panel.transform, "Buttons");
            UIFactory.BottomStretch(buttons, 35f, size.y, 30f);
            UIFactory.Row(buttons, 40f);
            var yes = UIFactory.CreateButton(buttons, "YesButton", "Đồng ý", size, () => { Hide(); _onYes?.Invoke(); });
            if (UIFactory.IsNew(yes)) yes.NormalColor = UITheme.Bright[0];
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
        }

        void Hide() => _root.gameObject.SetActive(false);

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
