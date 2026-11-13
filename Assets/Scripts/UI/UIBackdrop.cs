using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nền tối phía sau một bảng (Cài đặt, hộp thoại): bấm/chạm vào CHÍNH vùng tối (ngoài bảng) → gọi OnClick
    /// (thường là đóng bảng). Bảng phía trên có nền nhận raycast nên bấm trong bảng không kích hoạt.
    /// </summary>
    public class UIBackdrop : MonoBehaviour, IPointerClickHandler
    {
        public Action OnClick;

        public void OnPointerClick(PointerEventData e)
        {
            if (e != null && e.pointerPressRaycast.gameObject != null && e.pointerPressRaycast.gameObject != gameObject) return;
            OnClick?.Invoke();
        }
    }
}
