using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Sinh texture/sprite/material bằng code (không dùng asset ngoài).
    /// Kết quả được cache để dùng chung.
    /// </summary>
    public static class RenderUtil
    {
        /// <summary>Đọc RenderTexture (đã vẽ xong) → PNG RGB24; khôi phục RenderTexture.active, hủy texture tạm.</summary>
        public static byte[] ReadPng(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = prev;
                Object.Destroy(tex);
            }
        }

        static Material _lineMaterial;
        static Sprite _circle, _ring, _triangle, _white, _star, _rounded;

        /// <summary>
        /// Material không chiếu sáng, hỗ trợ màu đỉnh (vertex color) và độ trong suốt.
        /// Thử lần lượt shader của URP 2D rồi shader built-in.
        /// </summary>
        public static Material LineMaterial
        {
            get
            {
                if (_lineMaterial != null) return _lineMaterial;
                string[] names =
                {
                    "Universal Render Pipeline/2D/Sprite-Unlit-Default",
                    "Sprites/Default",
                    "Universal Render Pipeline/Unlit",
                    "Unlit/Color",
                };
                Shader shader = null;
                foreach (var n in names)
                {
                    shader = Shader.Find(n);
                    if (shader != null) break;
                }
                if (shader == null)
                {
                    Debug.LogError("[RenderUtil] Không tìm thấy shader unlit nào.");
                    shader = Shader.Find("Hidden/InternalErrorShader");
                }
                _lineMaterial = new Material(shader) { name = "LineMaterial (runtime)" };
                return _lineMaterial;
            }
        }

        /// <summary>Material dùng texture tròn mềm (cho particle).</summary>
        public static Material CreateSpriteMaterial(Texture tex)
        {
            var m = new Material(LineMaterial) { mainTexture = tex };
            return m;
        }

        // Sprite: ưu tiên file PNG trong theme (Assets/Art/UI, thay được), không có thì vẽ bằng code.
        static Sprite Themed(string name)
        {
            var th = VeCuChiTay.UI.UIThemeAsset.ActiveOrNull;
            return th != null ? th.FindSprite(name) : null;
        }

        static Sprite Or(Sprite a, Sprite b) => a != null ? a : b;

        public static Sprite Circle => Or(Themed("Circle"), ProceduralCircle);
        public static Sprite ProceduralCircle => _circle != null ? _circle : (_circle = MakeSprite(CircleTexture(128, 0f), "Circle"));
        public static Sprite Ring => Or(Themed("Ring"), ProceduralRing);
        public static Sprite ProceduralRing => _ring != null ? _ring : (_ring = MakeSprite(CircleTexture(128, 0.78f), "Ring"));
        public static Sprite Triangle => Or(Themed("Triangle"), ProceduralTriangle);
        public static Sprite ProceduralTriangle => _triangle != null ? _triangle : (_triangle = MakeSprite(TriangleTexture(64), "Triangle"));
        public static Sprite Star => Or(Themed("Star"), ProceduralStar);
        public static Sprite ProceduralStar => _star != null ? _star : (_star = MakeSprite(StarTexture(128), "Star"));
        /// <summary>
        /// Hình chữ nhật bo góc dạng 9-slice (Image.Type.Sliced): 4 góc giữ nguyên bán kính,
        /// phần giữa co giãn → nút bo tròn ở mọi kích thước.
        /// </summary>
        public const int RoundedRectRadius = 26;

        public static Sprite RoundedRect => Or(Themed("RoundedRect"), ProceduralRoundedRect);

        public static Sprite ProceduralRoundedRect
        {
            get
            {
                if (_rounded != null) return _rounded;
                const int size = 64, radius = 26;
                var tex = NewTexture(size, "RoundedTex");
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // khoảng cách tới hình chữ nhật thu nhỏ (signed distance của rounded box)
                    float cx = Mathf.Max(Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                    float cy = Mathf.Max(Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius), 0f);
                    float d = Mathf.Sqrt(cx * cx + cy * cy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply();
                _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                _rounded.name = "RoundedRect";
                return _rounded;
            }
        }

        public static Sprite White => Or(Themed("White"), ProceduralWhite);
        public static Sprite ProceduralWhite => _white != null ? _white : (_white = MakeSprite(SolidTexture(4), "White"));

        static Sprite MakeSprite(Texture2D tex, string name)
        {
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            s.name = name;
            return s;
        }

        static Texture2D NewTexture(int size, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            return tex;
        }

        /// <summary>
        /// Texture hình tròn khử răng cưa. innerRatio &gt; 0 tạo hình vành khuyên (ring).
        /// Alpha = độ phủ của pixel theo khoảng cách tới biên (làm mềm 1.5 px).
        /// </summary>
        public static Texture2D CircleTexture(int size, float innerRatio)
        {
            var tex = NewTexture(size, innerRatio > 0 ? "RingTex" : "CircleTex");
            var px = new Color32[size * size];
            float r = size * 0.5f - 1f, rIn = r * innerRatio, c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01((r - d) / 1.5f);
                if (innerRatio > 0) a *= Mathf.Clamp01((d - rIn) / 1.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Texture tam giác cân hướng sang phải (dùng làm mũi tên chỉ hướng).</summary>
        public static Texture2D TriangleTexture(int size)
        {
            var tex = NewTexture(size, "TriangleTex");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Tam giác: đỉnh tại (size, size/2), đáy là cạnh trái.
                float u = x / (float)(size - 1);
                float halfH = (1f - u) * 0.5f;
                float v = Mathf.Abs(y / (float)(size - 1) - 0.5f);
                float a = Mathf.Clamp01((halfH - v) * size / 1.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Texture ngôi sao 5 cánh: kiểm tra từng pixel có nằm trong đa giác 10 đỉnh
        /// (xen kẽ bán kính ngoài/trong) hay không, lấy mẫu 4x4 mỗi pixel để khử răng cưa.
        /// </summary>
        public static Texture2D StarTexture(int size)
        {
            var tex = NewTexture(size, "StarTex");
            var poly = new Vector2[10];
            float c = (size - 1) * 0.5f, rOut = size * 0.48f, rIn = rOut * 0.42f;
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? rOut : rIn;
                poly[i] = new Vector2(c + Mathf.Cos(a) * r, c + Mathf.Sin(a) * r - size * 0.03f);
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (PointInPolygon(new Vector2(x + (sx + 0.5f) / 4f - 0.5f, y + (sy + 0.5f) / 4f - 0.5f), poly)) inside++;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 16));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Thuật toán bắn tia (ray casting): đếm số cạnh cắt tia ngang từ điểm sang phải.</summary>
        static bool PointInPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        static Texture2D SolidTexture(int size)
        {
            var tex = NewTexture(size, "WhiteTex");
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Tạo LineRenderer cấu hình sẵn (world space, bo tròn đầu/góc).</summary>
        public static LineRenderer CreateLine(Transform parent, string name, Color color, float width, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial;
            lr.useWorldSpace = true;
            lr.startColor = lr.endColor = color;
            lr.startWidth = lr.endWidth = width;
            lr.numCapVertices = 6;
            lr.numCornerVertices = 4;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.sortingOrder = sortingOrder;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;
            return lr;
        }

        /// <summary>Tạo SpriteRenderer với sprite sinh sẵn.</summary>
        public static SpriteRenderer CreateSprite(Transform parent, string name, Sprite sprite, Color color, float size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sharedMaterial = LineMaterial;
            sr.sortingOrder = sortingOrder;
            go.transform.localScale = Vector3.one * size;
            return sr;
        }
    }
}
