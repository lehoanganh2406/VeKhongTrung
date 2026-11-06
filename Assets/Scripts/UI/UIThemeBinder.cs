using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Gắn trên Canvas của scene: chọn theme + thư viện prefab khuôn đang dùng (cả trong Editor lẫn khi chạy).
    /// Chạy rất sớm (DefaultExecutionOrder) để mọi phần khác đọc đúng theme.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-2000)]
    public class UIThemeBinder : MonoBehaviour
    {
        [SerializeField] UIThemeAsset theme;
        [SerializeField] UITemplateLibrary templates;

        public UIThemeAsset Theme { get => theme; set { theme = value; Apply(); } }
        public UITemplateLibrary Templates { get => templates; set { templates = value; Apply(); } }

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        void Apply()
        {
            if (theme != null) UIThemeAsset.Active = theme;
            if (templates != null) UIFactory.Templates = templates;
        }
    }
}
