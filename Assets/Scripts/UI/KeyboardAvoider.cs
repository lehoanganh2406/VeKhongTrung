using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Đẩy bảng nhập liệu lên khi bàn phím ảo che ô đang nhập: đo vùng bàn phím (TouchScreenKeyboard.area, pixel)
    /// rồi dịch panel lên đúng phần bị che (+ lề), bàn phím đóng → trả về chỗ cũ.
    /// </summary>
    public class KeyboardAvoider : MonoBehaviour
    {
        RectTransform _rt;
        Vector2 _base;
        bool _shifted;
        static readonly Vector3[] Corners = new Vector3[4];

        void OnEnable()
        {
            _rt = (RectTransform)transform;
            _base = _rt.anchoredPosition;
            _shifted = false;
        }

        void OnDisable()
        {
            if (_shifted && _rt != null) _rt.anchoredPosition = _base;
            _shifted = false;
        }

        void LateUpdate()
        {
            float kb = TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0f;
            var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var field = sel != null ? sel.GetComponentInParent<InputField>() : null;
            if (kb <= 1f || field == null || !field.isFocused || !field.transform.IsChildOf(transform))
            {
                if (_shifted) { _rt.anchoredPosition = _base; _shifted = false; }
                else _base = _rt.anchoredPosition;
                return;
            }
            var frt = (RectTransform)field.transform;
            frt.GetWorldCorners(Corners);
            var cam = UIFactory.CanvasCamera(frt);
            float bottom = RectTransformUtility.WorldToScreenPoint(cam, Corners[0]).y - (_shifted ? (_rt.anchoredPosition.y - _base.y) * UIMetrics.CanvasScale : 0f);
            float needPx = kb + 24f - bottom;
            var target = _base + new Vector2(0f, Mathf.Max(0f, needPx / Mathf.Max(0.01f, UIMetrics.CanvasScale)));
            _rt.anchoredPosition = Vector2.Lerp(_rt.anchoredPosition, target, 0.35f);
            _shifted = true;
        }
    }
}
