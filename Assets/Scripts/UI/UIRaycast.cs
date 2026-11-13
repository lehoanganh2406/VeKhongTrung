using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Raycast giao diện qua EventSystem (GraphicRaycaster của mọi canvas, theo đúng thứ tự vẽ): trả về object
    /// TRÊN CÙNG dưới một điểm màn hình. Dùng cho con trỏ bàn tay (dwell) và kiểm tra "con trỏ đang ở trên UI" —
    /// nút bị panel khác che thì không nhận. Kết quả được nhớ trong khung hình (nhiều nút cùng hỏi một vị trí).
    /// </summary>
    public static class UIRaycast
    {
        static readonly List<RaycastResult> Results = new List<RaycastResult>();
        static PointerEventData _ped;
        static readonly Dictionary<Vector2, GameObject> Cache = new Dictionary<Vector2, GameObject>();
        static int _frame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            _ped = null;
            _frame = -1;
        }

        public static bool Available => EventSystem.current != null;

        /// <summary>Object (Graphic có raycastTarget) trên cùng tại điểm màn hình, null nếu không có.</summary>
        public static GameObject Top(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return null;
            if (_frame != Time.frameCount) { Cache.Clear(); _frame = Time.frameCount; }
            if (Cache.TryGetValue(screenPos, out var hit)) return hit;
            if (_ped == null || _ped.currentInputModule == null) _ped = new PointerEventData(es);
            _ped.position = screenPos;
            Results.Clear();
            es.RaycastAll(_ped, Results);
            hit = Results.Count > 0 ? Results[0].gameObject : null;
            Cache[screenPos] = hit;
            return hit;
        }

        /// <summary>Nút trên cùng tại điểm màn hình (nút bị che bởi panel khác → null).</summary>
        public static DwellButton TopButton(Vector2 screenPos)
        {
            var go = Top(screenPos);
            return go != null ? go.GetComponentInParent<DwellButton>() : null;
        }

        public static bool OverUI(Vector2 screenPos) => Top(screenPos) != null;
    }
}
