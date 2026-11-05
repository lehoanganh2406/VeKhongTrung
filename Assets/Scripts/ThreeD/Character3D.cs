using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.ThreeD
{
    /// <summary>
    /// Nhân vật 3D dễ thương dựng từ khối cơ bản (không cần asset): thân viên nang, đầu cầu, mắt, má hồng, tai/mào —
    /// GỘP thành MỘT mesh (1 draw call). Hoạt ảnh bằng code: thở nhẹ khi đứng, NHẢY + nén/giãn khi thắng, cúi đầu khi thua.
    /// </summary>
    public class Character3D : MonoBehaviour
    {
        public enum Mood { Idle, Happy, Sad, Searching }
        Mood _mood = Mood.Idle;
        Transform _body;
        float _t, _phase;

        public static Character3D Create(Transform parent, Color color, string name)
        {
            var parts = new List<(Mesh, Matrix4x4)>
            {
                (Mesh3D.Primitive(PrimitiveType.Capsule, color), Matrix4x4.TRS(new Vector3(0, 0.75f, 0), Quaternion.identity, new Vector3(0.8f, 0.55f, 0.7f))),
                (Mesh3D.Primitive(PrimitiveType.Sphere, Color.Lerp(color, Color.white, 0.2f)), Matrix4x4.TRS(new Vector3(0, 1.55f, 0), Quaternion.identity, Vector3.one * 0.85f)),
                (Mesh3D.Primitive(PrimitiveType.Sphere, Color.white), Matrix4x4.TRS(new Vector3(-0.18f, 1.62f, -0.36f), Quaternion.identity, Vector3.one * 0.2f)),
                (Mesh3D.Primitive(PrimitiveType.Sphere, Color.white), Matrix4x4.TRS(new Vector3(0.18f, 1.62f, -0.36f), Quaternion.identity, Vector3.one * 0.2f)),
                (Mesh3D.Primitive(PrimitiveType.Sphere, new Color(0.1f, 0.1f, 0.15f)), Matrix4x4.TRS(new Vector3(-0.18f, 1.62f, -0.45f), Quaternion.identity, Vector3.one * 0.1f)),
                (Mesh3D.Primitive(PrimitiveType.Sphere, new Color(0.1f, 0.1f, 0.15f)), Matrix4x4.TRS(new Vector3(0.18f, 1.62f, -0.45f), Quaternion.identity, Vector3.one * 0.1f)),
                (Mesh3D.Primitive(PrimitiveType.Sphere, new Color(1f, 0.55f, 0.65f)), Matrix4x4.TRS(new Vector3(-0.3f, 1.46f, -0.3f), Quaternion.identity, new Vector3(0.14f, 0.08f, 0.06f))),
                (Mesh3D.Primitive(PrimitiveType.Sphere, new Color(1f, 0.55f, 0.65f)), Matrix4x4.TRS(new Vector3(0.3f, 1.46f, -0.3f), Quaternion.identity, new Vector3(0.14f, 0.08f, 0.06f))),
                (Mesh3D.Primitive(PrimitiveType.Sphere, Color.Lerp(color, Color.black, 0.15f)), Matrix4x4.TRS(new Vector3(-0.28f, 1.98f, 0), Quaternion.Euler(0, 0, 20), new Vector3(0.22f, 0.32f, 0.15f))),
                (Mesh3D.Primitive(PrimitiveType.Sphere, Color.Lerp(color, Color.black, 0.15f)), Matrix4x4.TRS(new Vector3(0.28f, 1.98f, 0), Quaternion.Euler(0, 0, -20), new Vector3(0.22f, 0.32f, 0.15f))),
            };
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Character3D>();
            var body = Mesh3D.Create("Body", Mesh3D.Combine(parts, name + "Mesh"), go.transform);
            c._body = body.transform;
            c._phase = Random.value * 10f;
            return c;
        }

        public void SetMood(Mood m)
        {
            _mood = m;
            _t = 0f;
        }

        void Update()
        {
            _t += Time.deltaTime;
            float k = _t + _phase;
            switch (_mood)
            {
                case Mood.Happy:
                {
                    // Nhảy: y = |sin| (parabol lặp), nén khi chạm đất, giãn khi bay
                    float s = Mathf.Abs(Mathf.Sin(_t * 5f));
                    float squash = 1f - 0.15f * (1f - s);
                    _body.localPosition = new Vector3(0f, s * 0.6f, 0f);
                    _body.localScale = new Vector3(1f / squash, squash, 1f / squash);
                    _body.localRotation = Quaternion.Euler(0f, _t * 180f, 0f);
                    break;
                }
                case Mood.Sad:
                    _body.localPosition = Vector3.zero;
                    _body.localScale = Vector3.one;
                    _body.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 18f, Mathf.Clamp01(_t * 2f)), 0f, Mathf.Sin(k) * 3f);
                    break;
                case Mood.Searching:
                    _body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(k * 3f)) * 0.15f, 0f);
                    _body.localRotation = Quaternion.Euler(0f, Mathf.Sin(k * 2f) * 40f, 0f);
                    _body.localScale = Vector3.one;
                    break;
                default:
                    // Thở nhẹ
                    float b = 1f + Mathf.Sin(k * 2f) * 0.02f;
                    _body.localPosition = Vector3.zero;
                    _body.localScale = new Vector3(1f, b, 1f);
                    _body.localRotation = Quaternion.Euler(0f, Mathf.Sin(k * 0.7f) * 10f, 0f);
                    break;
            }
        }
    }
}
