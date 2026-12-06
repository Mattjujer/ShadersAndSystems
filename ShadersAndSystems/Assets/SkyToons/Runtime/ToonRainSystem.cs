using UnityEngine;
using UnityEngine.Rendering;

namespace ShadersAndSystems.Sky
{
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class ToonRainSystem : MonoBehaviour
    {
        public Camera viewer;
        public Material material;
        public const int ParticleLimit = 1200;
        public const float Lifetime = 1.3f;
        ParticleSystem pool;
        public int LiveParticles => pool ? pool.particleCount : 0;
        public ParticleSystem Pool => pool;
        void Awake() { Configure(); pool.Play(); }
        void OnDisable() { if (pool) pool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        public void Configure()
        {
            pool = GetComponent<ParticleSystem>();
            pool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pool.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = ParticleLimit;
            main.startLifetime = Lifetime; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(0.025f,0.045f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startColor = Color.white;
            var emission = pool.emission; emission.enabled = true; emission.rateOverTime = 0;
            var shape = pool.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(28,1,28);
            var velocity = pool.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0); velocity.y = new ParticleSystem.MinMaxCurve(-22); velocity.z = new ParticleSystem.MinMaxCurve(0);
            var color = pool.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(0,0),new GradientAlphaKey(0.7f,0.1f),new GradientAlphaKey(0.7f,0.8f),new GradientAlphaKey(0,1) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            var collision = pool.collision; collision.enabled = false;
            var trails = pool.trails; trails.enabled = false;
            var noise = pool.noise; noise.enabled = false;
            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material; renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f; renderer.lengthScale = 1.5f; renderer.cameraVelocityScale = 0;
            renderer.maxParticleSize = 0.025f; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        public void SetWeather(float rate, Vector2 wind)
        {
            if (!pool) pool = GetComponent<ParticleSystem>();
            var emission = pool.emission;
            emission.rateOverTime = rate * (QualitySettings.GetQualityLevel() == 0 ? 0.6f : 1);
            var velocity = pool.velocityOverLifetime;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.y * 0.8f);
        }
        public void FollowViewer()
        {
            if (!viewer) return;
            Vector3 ahead = Vector3.ProjectOnPlane(viewer.transform.forward, Vector3.up).normalized * 7;
            transform.position = viewer.transform.position + ahead + Vector3.up * 9;
        }
        void LateUpdate() => FollowViewer();
    }
}
