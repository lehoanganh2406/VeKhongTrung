using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Đánh dấu một phần giao diện thành PREFAB RIÊNG khi sinh scene (popup bảng màu, bảng kết quả,
    /// đồng hồ, khung đối thủ...). Trình sinh lưu phần này vào Assets/Prefabs/UI/Sections/{id}.prefab
    /// và màn hình chứa nó dùng instance lồng nhau → sửa prefab đó là mọi nơi cùng đổi.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIPrefabSection : MonoBehaviour
    {
        public string id;
    }
}
