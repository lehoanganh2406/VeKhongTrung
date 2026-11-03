using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>
    /// Sinh texture/sprite/material bằng code (không dùng asset ngoài).
    /// Kết quả được cache để dùng chung.
    /// </summary>
    public static class RenderUtil
    {
        static Material _lineMaterial;
        static Sprite _circle, _ring, _triangle, _white;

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

        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeSprite(CircleTexture(128, 0f), "Circle"));
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeSprite(CircleTexture(128, 0.78f), "Ring"));
        public static Sprite Triangle => _triangle != null ? _triangle : (_triangle = MakeSprite(TriangleTexture(64), "Triangle"));
        public static Sprite White => _white != null ? _white : (_white = MakeSprite(SolidTexture(4), "White"));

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
