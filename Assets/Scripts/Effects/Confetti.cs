using UnityEngine;
using VeCuChiTay.Core;
using VeCuChiTay.UI;

namespace VeCuChiTay.Effects
{
    /// <summary>
    /// Pháo giấy: các mảnh giấy màu tươi bắn lên từ đáy vùng chơi, rơi xuống theo trọng lực, xoay và mờ dần.
    /// ParticleSystem dựng bằng code; màu ngẫu nhiên từ gradient các màu tươi.
    /// </summary>
    public class Confetti : MonoBehaviour
    {
        ParticleSystem _ps;

        void Awake()
        {
            var go = new GameObject("ConfettiParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 13f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var g = new Gradient();
            var keys = new GradientColorKey[Mathf.Min(7, UITheme.Bright.Length)];
            for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(UITheme.Bright[i], i / (float)(keys.Length - 1));
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = _ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 160), new ParticleSystem.Burst(0.3f, 120) });

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // hướng lên trên (trục +Y)

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);

            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = RenderUtil.CreateSpriteMaterial(RenderUtil.White.texture);
            r.sortingOrder = 70;
        }

        /// <summary>Bắn pháo giấy từ đáy vùng chơi.</summary>
        public void Play()
        {
            Rect area = PlayArea.Instance != null ? PlayArea.Instance.WorldRect : new Rect(-8, -5, 16, 10);
            _ps.transform.position = new Vector3(area.center.x, area.yMin - 0.3f, 0f);
            var shape = _ps.shape;
            shape.radius = area.width * 0.35f;
            _ps.Clear(true);
            _ps.Play(true);
        }
    }
}
