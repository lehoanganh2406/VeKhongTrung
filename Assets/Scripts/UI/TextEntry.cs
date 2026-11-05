using System;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Inputs;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Nhập chữ không cần EventSystem/InputField: điện thoại mở bàn phím ảo (TouchScreenKeyboard),
    /// desktop gõ trực tiếp (Input.inputString), Enter để xong. Hiển thị vào một Text có con trỏ nhấp nháy.
    /// </summary>
    public class TextEntry : MonoBehaviour
    {
        Text _target;
        string _value;
        int _maxLength;
        Action<string> _done;
        TouchScreenKeyboard _kb;
        bool _active;

        public bool Active => _active;

        public void Begin(Text target, string initial, int maxLength, Action<string> done)
        {
            _target = target;
            _value = initial ?? "";
            _maxLength = maxLength;
            _done = done;
            _active = true;
            if (TouchScreenKeyboard.isSupported)
                _kb = TouchScreenKeyboard.Open(_value, TouchScreenKeyboardType.Default, false, false, false, false, "Tên của bé", maxLength);
        }

        public void Commit()
        {
            if (!_active) return;
            _active = false;
            _kb = null;
            _value = _value.Trim();
            _target.text = _value;
            _done?.Invoke(_value);
        }

        void Update()
        {
            if (!_active) return;
            if (_kb != null)
            {
                _value = _kb.text ?? _value;
                if (_kb.status == TouchScreenKeyboard.Status.Done || _kb.status == TouchScreenKeyboard.Status.LostFocus) { Commit(); return; }
                if (_kb.status == TouchScreenKeyboard.Status.Canceled) { _active = false; _kb = null; return; }
            }
            else
            {
                foreach (char c in InputCompat.InputString)
                {
                    if (c == '\b') { if (_value.Length > 0) _value = _value.Substring(0, _value.Length - 1); }
                    else if (c == '\n' || c == '\r') { Commit(); return; }
                    else if (!char.IsControl(c) && _value.Length < _maxLength) _value += c;
                }
            }
            _target.text = _value + ((int)(Time.unscaledTime * 2f) % 2 == 0 ? "|" : " ");
        }
    }
}
