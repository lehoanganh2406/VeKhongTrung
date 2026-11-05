using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Tiện ích 3D dựng bằng code (không cần asset): material toon dùng chung, khối cơ bản có màu đỉnh,
    /// ghép nhiều mesh thành một (ít draw call trên điện thoại).
    /// </summary>
    public static class Mesh3D
    {
        static Material _toon;

        /// <summary>Material dùng shader AirDraw/Toon (dự phòng Unlit/Color nếu thiếu).</summary>
        public static Material Toon
        {
            get
            {
                if (_toon != null) return _toon;
                var sh = Shader.Find("AirDraw/Toon") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _toon = new Material(sh) { name = "AirDrawToon (runtime)", enableInstancing = true };
                return _toon;
            }
        }

        public static GameObject Create(string name, Mesh mesh, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Toon;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>Lấy mesh khối cơ bản của Unity (sphere, cylinder, capsule, cube) và tô một màu đỉnh.</summary>
        public static Mesh Primitive(PrimitiveType type, Color color)
        {
            var tmp = GameObject.CreatePrimitive(type);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            var m = Object.Instantiate(src);
            Object.Destroy(tmp);
            var cols = new Color[m.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = color;
            m.colors = cols;
            return m;
        }

        /// <summary>Ghép nhiều (mesh, ma trận) thành một mesh 32-bit index.</summary>
        public static Mesh Combine(List<(Mesh mesh, Matrix4x4 m)> parts, string name)
        {
            var ci = new CombineInstance[parts.Count];
            for (int i = 0; i < parts.Count; i++) ci[i] = new CombineInstance { mesh = parts[i].mesh, transform = parts[i].m };
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(ci, true, true);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
