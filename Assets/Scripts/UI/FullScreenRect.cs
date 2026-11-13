using UnityEngine;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Phủ kín TOÀN BỘ canvas dù nằm trong SafeAreaPanel (nền tối của lớp phủ phải che cả vùng tai thỏ / thanh điều
    /// hướng, còn nội dung vẫn ở trong safe area). Tính offset = góc canvas gốc quy về hệ tọa độ của cha.
    /// [ExecuteAlways]: đúng cả khi xem trong Editor.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class FullScreenRect : MonoBehaviour
    {
        static readonly Vector3[] Corners = new Vector3[4];

        void LateUpdate() => Apply();
        void OnEnable() => Apply();

        public void Apply()
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            var canvas = GetComponentInParent<Canvas>();
            if (parent == null || canvas == null) return;
            var root = (RectTransform)canvas.rootCanvas.transform;
            root.GetWorldCorners(Corners);
            Vector2 min = parent.InverseTransformPoint(Corners[0]);
            Vector2 max = parent.InverseTransformPoint(Corners[2]);
            Rect pr = parent.rect;
            var offMin = min - pr.min;
            var offMax = max - pr.max;
            if (rt.anchorMin != Vector2.zero) rt.anchorMin = Vector2.zero;
            if (rt.anchorMax != Vector2.one) rt.anchorMax = Vector2.one;
            if ((rt.offsetMin - offMin).sqrMagnitude > 0.01f) rt.offsetMin = offMin;
            if ((rt.offsetMax - offMax).sqrMagnitude > 0.01f) rt.offsetMax = offMax;
        }
    }
}
