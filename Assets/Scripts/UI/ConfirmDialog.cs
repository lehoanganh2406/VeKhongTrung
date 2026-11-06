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
            UIFactory.AddBackground(_root.gameObject, new Color(0, 0, 0, 0.7f));
            var panel = UIFactory.CreateRoundedPanel(_root, "Panel", UITheme.PanelColor);
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 480));
            _message = UIFactory.CreateText(panel.transform, "Msg", "", 40, Color.white);
            UIFactory.Place(_message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(900, 240));
            var size = UIMetrics.AtLeast(new Vector2(360, 110));
            var yes = UIFactory.CreateButton(panel.transform, "Yes", "Đồng ý", size, () => { Hide(); _onYes?.Invoke(); });
            if (UIFactory.IsNew(yes)) yes.NormalColor = UITheme.Bright[0];
            UIFactory.Place(yes.Rect, new Vector2(0.5f, 0f), new Vector2(-200, 40), size);
            var no = UIFactory.CreateButton(panel.transform, "No", "Hủy", size, Hide);
            UIFactory.Place(no.Rect, new Vector2(0.5f, 0f), new Vector2(200, 40), size);
            if (Application.isPlaying) UIHitTest.Register(_root);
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
