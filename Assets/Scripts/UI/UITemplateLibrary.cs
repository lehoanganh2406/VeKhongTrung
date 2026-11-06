using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Danh sách prefab "khuôn" (Assets/Settings/UITemplates.asset → Assets/Prefabs/UI/Templates):
    /// nút, nút biểu tượng, thẻ chủ đề, thẻ màn, ô sticker, dòng danh sách.
    /// UIFactory tạo phần tử mới bằng cách Instantiate các prefab này (nội dung động như danh sách màn
    /// sinh lúc chạy), không có thì dựng bằng code như cũ.
    /// </summary>
    [CreateAssetMenu(menuName = "AirDraw/UI Templates", fileName = "UITemplates")]
    public class UITemplateLibrary : ScriptableObject
    {
        public const string Button = "Button", IconButton = "IconButton", ThemeCard = "ThemeCard",
            LevelCard = "LevelCard", StickerCell = "StickerCell", ListRow = "ListRow";

        public GameObject button;
        public GameObject iconButton;
        public GameObject themeCard;
        public GameObject levelCard;
        public GameObject stickerCell;
        public GameObject listRow;

        public GameObject Get(string id)
        {
            switch (id)
            {
                case Button: return button;
                case IconButton: return iconButton;
                case ThemeCard: return themeCard;
                case LevelCard: return levelCard;
                case StickerCell: return stickerCell;
                case ListRow: return listRow;
                default: return null;
            }
        }

        public void Set(string id, GameObject prefab)
        {
            switch (id)
            {
                case Button: button = prefab; break;
                case IconButton: iconButton = prefab; break;
                case ThemeCard: themeCard = prefab; break;
                case LevelCard: levelCard = prefab; break;
                case StickerCell: stickerCell = prefab; break;
                case ListRow: listRow = prefab; break;
            }
        }
    }
}
