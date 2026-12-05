using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Một nét vẽ: danh sách điểm (world) + LineRenderer hiển thị.
    /// Tối ưu cho điện thoại:
    /// - Dùng lại một mảng Vector3 đệm khi cập nhật LineRenderer (không cấp phát mỗi frame).
    /// - Độ dài nét được cộng dồn khi thêm điểm (không phải tính lại).
    /// - Vượt GameConfig.MaxPointsPerStroke điểm → gộp bớt (bỏ xen kẽ một điểm ở 2/3 đầu nét).
    /// </summary>
    public class Stroke
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public LineRenderer Line { get; private set; }
        public Color Color { get; private set; }
        public float Width { get; private set; }
        /// <summary>Hình đã nhận dạng (nếu nét được nắn), để thống kê.</summary>
        public string RecognizedAs;
        /// <summary>Thời điểm kết thúc nét (Time.time), dùng để gom nhóm nét.</summary>
        public float EndTime;
        /// <summary>Số thứ tự tạo nét (DrawingManager) — để Hoàn tác biết nét mới hơn hay lần tẩy mới hơn.</summary>
        public int Serial;
        /// <summary>Lớp vẽ (DrawingManager): thứ tạo sau nằm trên — nét vẽ sau khi dán nhãn đè lên nhãn.</summary>
        public int Layer { get; private set; }

        public bool IsAlive => Line != null;
        public int Count => Points.Count;
        public Vector2 Last => Points[Points.Count - 1];
        public float Length { get; private set; }

        Vector3[] _buffer = new Vector3[64];

        public Stroke(Transform parent, Color color, float width, int sortingOrder, string name = "Stroke")
        {
            Color = color;
            Width = width;
            Line = RenderUtil.CreateLine(parent, name, color, width, sortingOrder);
        }

        public void AddPoint(Vector2 p)
        {
            if (Points.Count > 0) Length += Vector2.Distance(Points[Points.Count - 1], p);
            Points.Add(p);
            if (Points.Count > GameConfig.MaxPointsPerStroke)
            {
                Decimate();
                return;
            }
            if (Points.Count <= 2) { Refresh(); return; }
            Line.positionCount = Points.Count;
            Line.SetPosition(Points.Count - 1, p);
        }

        /// <summary>Gộp điểm: bỏ mỗi điểm thứ hai trong 2/3 đầu nét (phần cuối giữ nguyên để nắn hình chính xác).</summary>
        void Decimate()
        {
            int limit = Points.Count * 2 / 3;
            var kept = new List<Vector2>(Points.Count);
            for (int i = 0; i < Points.Count; i++)
                if (i >= limit || i % 2 == 0 || i == 0) kept.Add(Points[i]);
            Points.Clear();
            Points.AddRange(kept);
            RecomputeLength();
            Refresh();
        }

        public void SetPoints(IList<Vector2> pts)
        {
            Points.Clear();
            Points.AddRange(pts);
            RecomputeLength();
            Refresh();
        }

        /// <summary>Dời cả nét đi `d` (world) — kéo nét sang chỗ khác ở chế độ Tự do. Độ dài không đổi.</summary>
        public void Translate(Vector2 d)
        {
            if (d == Vector2.zero) return;
            for (int i = 0; i < Points.Count; i++) Points[i] += d;
            Refresh();
        }

        /// <summary>Giữ lại `count` điểm đầu (cắt bỏ phần đuôi).</summary>
        public void TrimTo(int count)
        {
            count = Mathf.Clamp(count, 1, Points.Count);
            if (count < Points.Count) Points.RemoveRange(count, Points.Count - count);
            RecomputeLength();
            Refresh();
        }

        void RecomputeLength()
        {
            float l = 0f;
            for (int i = 1; i < Points.Count; i++) l += Vector2.Distance(Points[i - 1], Points[i]);
            Length = l;
        }

        public void SetColor(Color c)
        {
            Color = c;
            if (Line != null) Line.startColor = Line.endColor = c;
        }

        public void SetWidth(float w)
        {
            Width = w;
            if (Line != null) Line.startWidth = Line.endWidth = w;
        }

        /// <summary>Đặt lớp + sorting order của LineRenderer.</summary>
        public void SetLayer(int layer, int sortingOrder)
        {
            Layer = layer;
            if (Line != null) Line.sortingOrder = sortingOrder;
        }

        public void SetVisible(bool visible)
        {
            if (Line != null) Line.enabled = visible;
        }

        public void SetLoop(bool loop)
        {
            if (Line != null) Line.loop = loop;
        }

        /// <summary>Cập nhật toàn bộ LineRenderer. Nét 1 điểm vẽ thành chấm tròn (2 vị trí trùng nhau).</summary>
        public void Refresh()
        {
            if (Line == null) return;
            if (Points.Count == 1)
            {
                Line.positionCount = 2;
                Line.SetPosition(0, Points[0]);
                Line.SetPosition(1, Points[0] + new Vector2(0.001f, 0f));
                return;
            }
            int n = Points.Count;
            if (_buffer.Length < n) _buffer = new Vector3[Mathf.NextPowerOfTwo(n)];
            for (int i = 0; i < n; i++) _buffer[i] = Points[i];
            Line.positionCount = n;
            Line.SetPositions(_buffer);
        }

        public void Destroy()
        {
            if (Line != null) Object.Destroy(Line.gameObject);
            Line = null;
        }
    }
}
