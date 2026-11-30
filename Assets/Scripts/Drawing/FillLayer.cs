using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Lớp màu tô (nằm DƯỚI các nét vẽ, trên giấy/ảnh nền): MỘT texture phủ khung nhìn camera, mỗi ô lưới FloodFill = 1 pixel
    /// (lọc song tuyến → mép mềm). Mỗi lần tô / tẩy ghi lại (chỉ số pixel, màu cũ) để Hoàn tác.
    /// </summary>
    public class FillLayer
    {
        public const int Resolution = 640;   // số ô cạnh dài của khung nhìn

        /// <summary>Thay đổi pixel (để hoàn tác).</summary>
        public class Change
        {
            public readonly List<int> Index = new List<int>();
            public readonly List<Color32> Old = new List<Color32>();
            public bool Empty => Index.Count == 0;
        }

        readonly Transform _parent;
        readonly int _sortingOrder;
        GameObject _go;
        SpriteRenderer _sr;
        Texture2D _tex;
        Color32[] _px;
        FloodFill.Grid _grid;
        bool _dirty;

        public FillLayer(Transform parent, int sortingOrder)
        {
            _parent = parent;
            _sortingOrder = sortingOrder;
        }

        public bool HasGrid => _px != null;
        public FloodFill.Grid Grid => _grid;
        public bool IsEmpty { get; private set; } = true;

        /// <summary>Tạo lưới theo khung nhìn hiện tại (lần tô đầu tiên / sau khi xóa hết).</summary>
        public void EnsureGrid(Rect view)
        {
            if (_px != null) return;
            _grid = FloodFill.MakeGrid(view, Resolution);
            _px = new Color32[_grid.W * _grid.H];
            _tex = new Texture2D(_grid.W, _grid.H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FillLayer" };
            if (_go == null)
            {
                _go = new GameObject("FillLayer");
                _go.transform.SetParent(_parent, false);
                _sr = _go.AddComponent<SpriteRenderer>();
                _sr.sortingOrder = _sortingOrder;
            }
            var rect = _grid.Area;
            _sr.sprite = Sprite.Create(_tex, new Rect(0, 0, _grid.W, _grid.H), new Vector2(0.5f, 0.5f), _grid.W / rect.width);
            _go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);
            _dirty = true;
            Apply();
        }

        /// <summary>Tô các ô bằng màu c (c.a = 0 → xóa màu tô, "Không màu") → bản ghi thay đổi.</summary>
        public Change Paint(List<int> cells, Color c)
        {
            var ch = new Change();
            if (_px == null) return ch;
            var c32 = (Color32)c;
            c32 = c.a <= 0.001f ? new Color32(0, 0, 0, 0) : new Color32(c32.r, c32.g, c32.b, 255);
            foreach (int i in cells)
            {
                var old = _px[i];
                if (old.r == c32.r && old.g == c32.g && old.b == c32.b && old.a == c32.a) continue;
                ch.Index.Add(i);
                ch.Old.Add(old);
                _px[i] = c32;
            }
            if (!ch.Empty) { _dirty = true; if (c32.a != 0) IsEmpty = false; }
            return ch;
        }

        /// <summary>Cục tẩy: xóa màu tô trong viên nang a→b bán kính r; ghi thay đổi vào `into`.</summary>
        public void EraseCapsule(Vector2 a, Vector2 b, float r, Change into)
        {
            if (_px == null || IsEmpty) return;
            var mask = new bool[_px.Length];
            FloodFill.StampStroke(mask, _grid, new[] { a, b }, r);
            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i] || _px[i].a == 0) continue;
                into.Index.Add(i);
                into.Old.Add(_px[i]);
                _px[i] = clear;
                _dirty = true;
            }
        }

        public void Revert(Change ch)
        {
            if (ch == null || _px == null) return;
            for (int i = ch.Index.Count - 1; i >= 0; i--) _px[ch.Index[i]] = ch.Old[i];
            _dirty = true;
        }

        public void Clear()
        {
            _px = null;
            IsEmpty = true;
            if (_go != null) { Object.Destroy(_go); _go = null; }
            if (_tex != null) { Object.Destroy(_tex); _tex = null; }
        }

        public void SetVisible(bool v) { if (_sr != null) _sr.enabled = v; }

        /// <summary>Đẩy pixel lên GPU (gọi mỗi khung hình nếu có thay đổi).</summary>
        public void Apply()
        {
            if (!_dirty || _tex == null) return;
            _dirty = false;
            _tex.SetPixels32(_px);
            _tex.Apply(false);
            bool any = false;
            foreach (var p in _px) if (p.a != 0) { any = true; break; }
            IsEmpty = !any;
        }
    }
}
