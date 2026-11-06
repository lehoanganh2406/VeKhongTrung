using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Phần tử MẪU chỉ để xem bố cục trong Editor (tên bắt đầu "[Preview]", tag EditorOnly): ví dụ 2 thẻ màn mẫu
    /// trong màn Chọn màn, 2 ô sticker, 2 dòng bảng xếp hạng. Khi Play, GameScene xóa hết trước khi nối giao diện;
    /// trong bản build Unity tự loại bỏ object có tag EditorOnly.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIPreviewOnly : MonoBehaviour
    {
        public const string Prefix = "[Preview] ";

        /// <summary>Xóa mọi phần tử mẫu dưới root (kể cả đang ẩn). Trả về số đã xóa.</summary>
        public static int RemoveAll(GameObject root)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var p in root.GetComponentsInChildren<UIPreviewOnly>(true))
            {
                p.gameObject.SetActive(false);
                p.transform.SetParent(null, false);   // ra khỏi lưới ngay để không ảnh hưởng bố cục
                Destroy(p.gameObject);
                n++;
            }
            return n;
        }
    }
}
