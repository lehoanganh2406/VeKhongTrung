using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>Enter / Next trên bàn phím → chuyển sang ô kế tiếp; ô cuối → gọi Submit.</summary>
    public class FormNavigator : MonoBehaviour
    {
        readonly List<InputField> _fields = new List<InputField>();
        public Action Submit;

        public void Set(Action submit, params InputField[] fields)
        {
            Submit = submit;
            _fields.Clear();
            _fields.AddRange(fields);
            for (int i = 0; i < fields.Length; i++)
            {
                int idx = i;
                fields[i].onSubmit.RemoveAllListeners();
                fields[i].onSubmit.AddListener(_ => Next(idx));
            }
        }

        void Next(int i)
        {
            for (int k = i + 1; k < _fields.Count; k++)
                if (_fields[k] != null && _fields[k].gameObject.activeInHierarchy)
                {
                    _fields[k].Select();
                    _fields[k].ActivateInputField();
                    return;
                }
            Submit?.Invoke();
        }

        public void FocusFirst()
        {
            if (Application.isMobilePlatform) return;   // điện thoại: không tự bật bàn phím che màn hình
            foreach (var f in _fields)
                if (f != null && f.gameObject.activeInHierarchy) { f.Select(); f.ActivateInputField(); return; }
        }
    }
}
