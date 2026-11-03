using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Drawing
{
    /// <summary>
    /// Một nét vẽ: danh sách điểm (world) + LineRenderer hiển thị.
    /// </summary>
    public class Stroke
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public LineRenderer Line { get; private set; }
        public Color Color { get; private set; }
        public float Width { get; private set; }
        /// <summary>Hình đã nhận dạng (nếu nét được nắn), để thống kê.</summary>
        public string RecognizedAs;

        public bool IsAlive => Line != null;
        public int Count => Points.Count;
        public Vector2 Last => Points[Points.Count - 1];

        public Stroke(Transform parent, Color color, float width, int sortingOrder, string name = "Stroke")
        {
            Color = color;
            Width = width;
            Line = RenderUtil.CreateLine(parent, name, color, width, sortingOrder);
        }

        public void AddPoint(Vector2 p)
        {
            Points.Add(p);
            if (Points.Count <= 2) { Refresh(); return; }
            Line.positionCount = Points.Count;
            Line.SetPosition(Points.Count - 1, p);
        }

        public void SetPoints(IList<Vector2> pts)
        {
            Points.Clear();
            Points.AddRange(pts);
            Refresh();
        }

        /// <summary>Giữ lại `count` điểm đầu (cắt bỏ phần đuôi).</summary>
        public void TrimTo(int count)
        {
            count = Mathf.Clamp(count, 1, Points.Count);
            if (count < Points.Count) Points.RemoveRange(count, Points.Count - count);
            Refresh();
        }

        public void SetColor(Color c)
        {
            Color = c;
            if (Line != null) Line.startColor = Line.endColor = c;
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
            Line.positionCount = Points.Count;
            for (int i = 0; i < Points.Count; i++) Line.SetPosition(i, Points[i]);
        }

        public void Destroy()
        {
            if (Line != null) Object.Destroy(Line.gameObject);
            Line = null;
        }
    }
}
