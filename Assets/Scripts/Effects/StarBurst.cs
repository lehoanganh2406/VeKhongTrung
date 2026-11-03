using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Effects
{
    /// <summary>
    /// Pháo hoa ngôi sao khi đạt 3 sao: ParticleSystem dựng hoàn toàn bằng code,
    /// bắn một loạt (burst) hạt hình sao màu vàng/trắng, rơi nhẹ theo trọng lực và mờ dần.
    /// </summary>
    public class StarBurst : MonoBehaviour
    {
        ParticleSystem _ps;

        void Awake()
        {
            var go = new GameObject("StarBurstParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.2f), new Color(1f, 1f, 0.9f));
            main.maxParticles = 400;

            var emission = _ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90), new ParticleSystem.Burst(0.25f, 60) });

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;   // vòng tròn trong mặt phẳng XY
            shape.radius = 0.4f;

            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = RenderUtil.CreateSpriteMaterial(RenderUtil.Star.texture);
            r.sortingOrder = 50;
        }

        public void Play(Vector2 position)
        {
            _ps.transform.position = position;
            _ps.Clear(true);
            _ps.Play(true);
        }
    }
}
