using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Công tắc lớn bật/tắt (Cài đặt): rãnh viên kẹo (xanh lá = bật, xám = tắt) + núm trắng trượt; bấm cả hàng được.
    /// </summary>
    public class KidToggle : MonoBehaviour
    {
        [SerializeField] DwellButton _button;
        [SerializeField] RectTransform _knob;
        bool _on;
        public event Action<bool> Changed;
        public bool On => _on;
        public DwellButton Button => _button;

        public static KidToggle Create(Transform parent, string name, Vector2 size)
        {
            var b = UIFactory.CreateButton(parent, name, "", size, null);
            var t = UIFactory.GetOrAdd<KidToggle>(b.gameObject);
            t._button = b;
            if (UIFactory.IsNew(b))
            {
                b.Background.sprite = KidArt.Get("PillOutlined");
                b.Background.type = Image.Type.Sliced;
                b.Background.pixelsPerUnitMultiplier = 60f / size.y;
                b.HoverScale = 1.03f;
            }
            var knob = UIFactory.CreateImage(b.transform, "Knob", Color.white, KidArt.Get("SwitchKnob"));
            t._knob = knob.rectTransform;
            if (UIFactory.IsNew(knob))
            {
                knob.preserveAspect = true;
                UIFactory.Untheme(knob);
                UIFactory.Layout(t._knob, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.5f, 0f), Vector2.one * (size.y * 0.92f));
            }
            b.SetOnClick(() => t.Set(!t._on, true));
            return t;
        }

        public void Set(bool on, bool notify = false)
        {
            bool changed = on != _on;
            _on = on;
            if (_button != null)
            {
                _button.NormalColor = on ? KidPalette.Green : KidPalette.Locked;
                _button.HoverColor = KidPalette.Lighter(_button.NormalColor, 0.15f);
            }
            if (_knob != null)
            {
                var parent = (RectTransform)_knob.parent;
                float w = parent.rect.width > 1f ? parent.rect.width : parent.sizeDelta.x;
                float h = parent.rect.height > 1f ? parent.rect.height : parent.sizeDelta.y;
                float x = on ? w - h * 0.5f : h * 0.5f;
                var from = _knob.anchoredPosition;
                var to = new Vector2(x, 0f);
                var knob = _knob;
                UITween.Run(knob, "knob", 0.2f, Ease.OutBack, v => { if (knob != null) knob.anchoredPosition = Vector2.LerpUnclamped(from, to, v); });
            }
            if (notify && changed) Changed?.Invoke(on);
        }
    }
}
