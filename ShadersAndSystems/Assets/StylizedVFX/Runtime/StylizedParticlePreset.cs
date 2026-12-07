using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadersAndSystems.VFX
{
    /// <summary>
    /// Artist-level description of a particle effect. A preset configures every ParticleSystem
    /// module it needs; effects using it update live when the preset changes.
    /// </summary>
    [CreateAssetMenu(menuName = "Shaders and Systems/Stylized Particle Preset", order = 1)]
    public sealed class StylizedParticlePreset : ScriptableObject
    {
        public enum EmitterShape { Cone, Sphere, Box, Circle }

        public static event Action<StylizedParticlePreset> Changed;

        [Header("Identidad")]
        public string displayName = "Nuevo efecto";
        [TextArea(2, 4)] public string notes;
        [Tooltip("Material con ShadersAndSystems/Stylized Particle (forma, erosion, color de borde, luz toon).")]
        public Material material;

        [Header("Emision")]
        [Min(0)] public float rate = 10;
        [Tooltip("Particulas que salen de golpe al iniciar (0 = ninguna).")]
        [Min(0)] public int burst;
        [Min(1)] public int maxParticles = 200;
        public Vector2 lifetime = new Vector2(1.5f, 2.5f);
        public bool loop = true;
        [Tooltip("Empieza ya simulado, como si llevara tiempo encendido.")]
        public bool prewarm = true;

        [Header("Forma del emisor")]
        public EmitterShape shape = EmitterShape.Cone;
        [Tooltip("Apunta el emisor hacia arriba (humo, fuego).")]
        public bool emitUpward = true;
        [Min(0)] public float radius = 0.3f;
        [Range(0, 90)] public float coneAngle = 12;
        public Vector3 boxSize = new Vector3(4, 1, 4);

        [Header("Movimiento")]
        public Vector2 speed = new Vector2(0.5f, 1);
        [Tooltip("Positivo = cae, negativo = sube.")]
        public float gravity;
        [Tooltip("Fuerza constante en metros/s^2 (viento).")]
        public Vector3 wind;
        [Min(0)] public float drag = 0.5f;
        [Min(0)] public float turbulence = 0.3f;
        [Min(0.01f)] public float turbulenceFrequency = 0.5f;

        [Header("Aspecto")]
        public Vector2 size = new Vector2(0.4f, 0.7f);
        public AnimationCurve sizeOverLife = AnimationCurve.EaseInOut(0, 0.6f, 1, 1.2f);
        [Tooltip("Rotacion inicial aleatoria.")]
        public bool randomRotation = true;
        [Tooltip("Grados por segundo (min, max).")]
        public Vector2 spin = new Vector2(-20, 20);
        [Tooltip("Cada particula elige un color entre estos dos.")]
        public Color colorA = Color.white;
        public Color colorB = Color.white;
        [Tooltip("RGB tine con la edad. Alfa = erosion (material en 'Erode') o transparencia ('Fade').")]
        public Gradient colorOverLife = DefaultLife();
        [Tooltip("Particulas estiradas por la velocidad (chispas, lluvia).")]
        public bool stretched;
        [Min(0)] public float stretch = 0.15f;

        [Header("Integracion con el Stylized Look")]
        [Range(0, 1), Tooltip("1 = solo aparece segun las 'Luces practicas' del perfil (luciernagas de noche).")]
        public float followPracticalLights;
        [Range(0, 1), Tooltip("1 = solo aparece con sol fuerte (polvo en la luz del dia).")]
        public float followSunlight;

        public static Gradient DefaultLife()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0.6f, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0, 1) });
            return g;
        }

        static readonly List<ParticleSystemVertexStream> Streams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX
        };

        /// <summary>Writes the preset into a ParticleSystem. <paramref name="emissionScale"/> scales the rate.</summary>
        public void Apply(ParticleSystem system, float emissionScale = 1)
        {
            var main = system.main;
            main.loop = loop;
            main.prewarm = prewarm && loop;
            main.duration = Mathf.Max(1, lifetime.y);
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(0.05f, lifetime.x), Mathf.Max(lifetime.x, lifetime.y));
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, Mathf.Max(speed.x, speed.y));
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, Mathf.Max(size.x, size.y));
            main.startRotation = randomRotation ? new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2) : new ParticleSystem.MinMaxCurve(0);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.gravityModifier = gravity;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.playOnAwake = true;

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate * Mathf.Max(0, emissionScale);
            emission.SetBursts(burst > 0 ? new[] { new ParticleSystem.Burst(0, (short)burst) } : Array.Empty<ParticleSystem.Burst>());

            var emitter = system.shape;
            emitter.enabled = true;
            emitter.rotation = emitUpward ? new Vector3(-90, 0, 0) : Vector3.zero;
            emitter.radius = radius;
            emitter.angle = coneAngle;
            emitter.scale = shape == EmitterShape.Box ? boxSize : Vector3.one;
            emitter.shapeType = shape switch
            {
                EmitterShape.Sphere => ParticleSystemShapeType.Sphere,
                EmitterShape.Box => ParticleSystemShapeType.Box,
                EmitterShape.Circle => ParticleSystemShapeType.Circle,
                _ => ParticleSystemShapeType.Cone
            };

            var force = system.forceOverLifetime;
            force.enabled = wind.sqrMagnitude > 0;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = wind.x; force.y = wind.y; force.z = wind.z;

            var limit = system.limitVelocityOverLifetime;
            limit.enabled = drag > 0;
            limit.limit = 1000;
            limit.drag = drag;

            var noise = system.noise;
            noise.enabled = turbulence > 0;
            noise.strength = turbulence;
            noise.frequency = turbulenceFrequency;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var sizeModule = system.sizeOverLifetime;
            sizeModule.enabled = true;
            sizeModule.size = new ParticleSystem.MinMaxCurve(1, sizeOverLife);

            var rotation = system.rotationOverLifetime;
            rotation.enabled = Mathf.Abs(spin.x) + Mathf.Abs(spin.y) > 0.01f;
            rotation.z = new ParticleSystem.MinMaxCurve(spin.x * Mathf.Deg2Rad, Mathf.Max(spin.x, spin.y) * Mathf.Deg2Rad);

            var color = system.colorOverLifetime;
            color.enabled = true;
            color.color = colorOverLife ?? DefaultLife();

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.velocityScale = stretched ? stretch : 0;
            renderer.lengthScale = stretched ? 1.5f : 2;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.maxParticleSize = 2;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.SetActiveVertexStreams(Streams);
        }

        void OnValidate() => Changed?.Invoke(this);
        public void NotifyChanged() => Changed?.Invoke(this);
    }
}
