using UnityEngine;
using UnityEngine.Rendering;

namespace ShadersAndSystems.Water
{
    /// <summary>One shared native particle pool per water surface. Events never instantiate objects.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ParticleSystem))]
    public sealed class WaterSplashSystem : MonoBehaviour
    {
        public const int MaximumParticles = 128;
        public const int MaximumEmissionsPerFrame = 64;
        public const float MaximumLifetime = 0.95f;
        public WaterSurface water;
        public Material material;
        [Min(5)] public float emissionDistance = 55;

        ParticleSystem pool;
        ParticleSystemRenderer poolRenderer;
        MaterialPropertyBlock properties;
        Camera viewer;
        uint randomState = 0x3f09a2d1;
        int budgetFrame = -1, frameEmissions;
        public int TotalImpactBursts { get; private set; }
        public int TotalSprayBursts { get; private set; }
        public int TotalParticlesEmitted { get; private set; }
        public int PeakParticleCount { get; private set; }
        public int LiveParticleCount => pool ? pool.particleCount : 0;
        public int CurrentFrameEmissions => budgetFrame == Time.frameCount ? frameEmissions : 0;

        void Awake()
        {
            Configure();
            viewer = Camera.main;
            pool.Play();
        }

        void OnDisable()
        {
            if (pool) pool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // Called once by the editor setup or Awake, never per event/frame.
        public void Configure()
        {
            pool = GetComponent<ParticleSystem>();
            poolRenderer = GetComponent<ParticleSystemRenderer>();
            if (!water) water = GetComponentInParent<WaterSurface>();
            pool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pool.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MaximumParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.gravityModifier = 0.8f;
            main.startSpeed = 0;
            main.startLifetime = MaximumLifetime;
            main.startSize = 0.12f;
            var emission = pool.emission; emission.enabled = false;
            var shape = pool.shape; shape.enabled = false;
            var collision = pool.collision; collision.enabled = false;
            var trails = pool.trails; trails.enabled = false;
            var noise = pool.noise; noise.enabled = false;
            var size = pool.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, 0.6f), new Keyframe(0.12f, 1), new Keyframe(0.7f, 0.7f), new Keyframe(1, 0)));
            var color = pool.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0),
                new GradientColorKey(new Color(0.65f, 0.94f, 1), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.65f), new GradientAlphaKey(0, 1) });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
            poolRenderer.sharedMaterial = material;
            poolRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            poolRenderer.velocityScale = 0.06f;
            poolRenderer.lengthScale = 1.25f;
            poolRenderer.cameraVelocityScale = 0;
            poolRenderer.maxParticleSize = 0.1f;
            poolRenderer.sortMode = ParticleSystemSortMode.None;
            poolRenderer.shadowCastingMode = ShadowCastingMode.Off;
            poolRenderer.receiveShadows = false;
            poolRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            properties ??= new MaterialPropertyBlock();
            RefreshSurface();
        }

        public void RefreshSurface()
        {
            if (!poolRenderer || !water) return;
            properties ??= new MaterialPropertyBlock();
            properties.SetVector("_WaterWaves", new Vector4(water.waveHeight, water.waveLength,
                water.SimulationTime * water.waveSpeed, water.transform.position.y));
            poolRenderer.SetPropertyBlock(properties);
        }

        int Reserve(Vector3 position, int desired)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || !pool || !water || !material) return 0;
            if (!viewer) viewer = Camera.main;
            if (viewer && (viewer.transform.position - position).sqrMagnitude > emissionDistance * emissionDistance) return 0;
            if (budgetFrame != Time.frameCount) { budgetFrame = Time.frameCount; frameEmissions = 0; }
            int count = Mathf.Min(desired, Mathf.Min(MaximumParticles - pool.particleCount, MaximumEmissionsPerFrame - frameEmissions));
            if (count <= 0) return 0;
            frameEmissions += count;
            if (!pool.isPlaying) pool.Play();
            return count;
        }

        public void EmitImpact(Vector3 position, float closingSpeed, float radius)
        {
            float energy = Mathf.Clamp(closingSpeed, 1, 8);
            int count = Reserve(position, Mathf.Clamp(Mathf.RoundToInt(7 + energy * 2.5f), 8, 24));
            if (count == 0) return;
            TotalImpactBursts++;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Next()) / count * Mathf.PI * 2;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 spawn = position + outward * radius * Mathf.Lerp(0.85f, 1.15f, Next());
                spawn.y = water.HeightAt(spawn) + 0.035f;
                Vector3 velocity = outward * Mathf.Lerp(0.9f, 1.6f, Next()) * (0.65f + energy * 0.2f);
                velocity.y = Mathf.Lerp(1.5f, 2.5f, Next()) + energy * 0.16f;
                Emit(spawn, velocity, Mathf.Lerp(0.08f, 0.16f, Next()), Mathf.Lerp(0.55f, MaximumLifetime, Next()));
            }
        }

        public void EmitSpray(Vector3 position, Vector3 velocity, float radius)
        {
            int count = Reserve(position, 4);
            if (count == 0) return;
            TotalSprayBursts++;
            Vector3 forward = new Vector3(velocity.x, 0, velocity.z).normalized;
            Vector3 across = new Vector3(-forward.z, 0, forward.x);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                Vector3 spawn = position + forward * radius * 1.25f + across * side * radius * 0.95f;
                spawn += forward * Mathf.Lerp(-0.12f, 0.12f, Next());
                spawn.y = water.HeightAt(spawn) + 0.05f;
                Vector3 spray = across * side * Mathf.Lerp(0.9f, 1.5f, Next()) - forward * speed * 0.12f;
                spray.y = Mathf.Lerp(0.9f, 1.4f, Next()) + Mathf.Min(speed, 5) * 0.12f;
                Emit(spawn, spray, Mathf.Lerp(0.065f, 0.12f, Next()), Mathf.Lerp(0.3f, 0.55f, Next()));
            }
        }

        void Emit(Vector3 position, Vector3 velocity, float size, float lifetime)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = lifetime,
                startColor = Color.white, randomSeed = randomState | 1
            };
            pool.Emit(particle, 1);
            TotalParticlesEmitted++;
            PeakParticleCount = Mathf.Max(PeakParticleCount, pool.particleCount);
        }

        float Next()
        {
            randomState ^= randomState << 13;
            randomState ^= randomState >> 17;
            randomState ^= randomState << 5;
            return (randomState & 0xffffff) / 16777215f;
        }
    }
}
