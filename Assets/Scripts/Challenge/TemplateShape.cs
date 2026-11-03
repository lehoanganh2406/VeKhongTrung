using System.Collections.Generic;
using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.Shapes;

namespace VeCuChiTay.Challenge
{
    /// <summary>
    /// Hình mẫu của một màn chơi: gồm một hoặc nhiều nét (mỗi nét là đường gấp khúc dày điểm, world unit).
    /// Nét kín đã được thêm điểm đầu vào cuối.
    /// </summary>
    public class TemplateShape
    {
        public int Index;
        public string Name;
        public readonly List<List<Vector2>> Strokes = new List<List<Vector2>>();

        /// <summary>Kích thước mẫu = đường chéo khung bao của tất cả các nét (dùng để chuẩn hóa điểm số).</summary>
        public float Size
        {
            get
            {
                var all = AllPoints();
                return all.Count == 0 ? 1f : Mathf.Max(0.5f, StrokeMath.Diagonal(StrokeMath.BoundingBox(all)));
            }
        }

        public float TotalLength
        {
            get
            {
                float l = 0f;
                foreach (var s in Strokes) l += StrokeMath.PathLength(s);
                return l;
            }
        }

        /// <summary>Bản sao đã đặt vào vùng chơi (tịnh tiến + co đều).</summary>
        public TemplateShape Placed(Placement p)
        {
            var t = new TemplateShape { Index = Index, Name = Name };
            foreach (var s in Strokes) t.Strokes.Add(p.Apply(s));
            return t;
        }

        public Rect Bounds => StrokeMath.BoundingBox(AllPoints());

        public List<Vector2> AllPoints()
        {
            var all = new List<Vector2>();
            foreach (var s in Strokes) all.AddRange(s);
            return all;
        }
    }
}
