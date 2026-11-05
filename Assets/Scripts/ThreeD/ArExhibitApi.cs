using System;
using UnityEngine;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Chế độ "Triển lãm AR" (cài đặt bằng AR Foundation trong assembly VeCuChiTay.AR — chỉ có khi đã cài
    /// AR Foundation + ARCore/ARKit). Assembly đó tự gán ArExhibitFactory.Factory lúc khởi động.
    /// </summary>
    public interface IArExhibit
    {
        bool Active { get; }
        /// <summary>Kiểm tra thiết bị hỗ trợ AR (bất đồng bộ).</summary>
        void CheckSupport(Action<bool> done);
        void Init(Transform uiParent, Canvas[] hideWhenCapturing, Action<string, float> toast, Action onExit);
        bool Enter(CollectionItem item);
        void Exit();
    }

    public static class ArExhibitFactory
    {
        public static Func<GameObject, IArExhibit> Factory;
        public static IArExhibit Create(GameObject host) => Factory?.Invoke(host);
    }
}
