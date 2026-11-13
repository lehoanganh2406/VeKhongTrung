using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Kiểm tra con trỏ có đang nằm trên vùng giao diện hay không (để không vẽ khi đang ở trên thanh công cụ).
    /// Không dùng EventSystem: tự kiểm tra hình chữ nhật của các panel đã đăng ký và các DwellButton đang hiện.
    /// </summary>
    public static class UIHitTest
    {
        static readonly List<RectTransform> Blockers = new List<RectTransform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Blockers.Clear();

        /// <summary>Panel chặn vẽ + chặn cú bấm xuống bên dưới (nền nhận raycast của EventSystem).</summary>
        public static void Register(RectTransform rt)
        {
            if (rt == null) return;
            var g = rt.GetComponent<UnityEngine.UI.Graphic>();
            if (g != null) g.raycastTarget = true;
            if (!Blockers.Contains(rt)) Blockers.Add(rt);
        }

        public static void Unregister(RectTransform rt) => Blockers.Remove(rt);

        public static bool Contains(RectTransform rt, Vector2 screenPos)
        {
            // Overlay → camera null; Screen Space - Camera → camera của canvas
            return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, UIFactory.CanvasCamera(rt));
        }

        public static bool IsBlocked(Vector2 screenPos)
        {
            for (int i = Blockers.Count - 1; i >= 0; i--)
            {
                var rt = Blockers[i];
                if (rt == null) { Blockers.RemoveAt(i); continue; }
                if (rt.gameObject.activeInHierarchy && Contains(rt, screenPos)) return true;
            }
            return DwellButton.AnyContains(screenPos) || UIRaycast.OverUI(screenPos);
        }
    }
}
