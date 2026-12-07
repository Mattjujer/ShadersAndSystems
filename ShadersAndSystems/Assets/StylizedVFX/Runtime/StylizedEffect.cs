using UnityEngine;

namespace ShadersAndSystems.VFX
{
    /// <summary>
    /// Keeps a ParticleSystem in sync with its preset and with the active Stylized Look:
    /// practical-light effects (fireflies) and sunlight effects (dust) scale their emission.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(ParticleSystem))]
    public sealed class StylizedEffect : MonoBehaviour
    {
        static readonly int LookPractical = Shader.PropertyToID("_LookPractical");

        public StylizedParticlePreset preset;
        [Tooltip("Multiplica la emision del preset en esta instancia.")]
        [Min(0)] public float emissionMultiplier = 1;

        ParticleSystem system;
        float appliedScale = -1;

        public ParticleSystem System => system ? system : system = GetComponent<ParticleSystem>();

        /// <summary>Current emission scale from the look (1 when the effect does not follow it).</summary>
        public float LookScale
        {
            get
            {
                if (!preset) return 1;
                float practical = Mathf.Clamp01(Shader.GetGlobalVector(LookPractical).w);
                var sun = RenderSettings.sun;
                float sunlight = sun && sun.isActiveAndEnabled ? Mathf.Clamp01((sun.intensity - 0.6f) / 0.5f) : 1;
                return Mathf.Lerp(1, practical, preset.followPracticalLights) * Mathf.Lerp(1, sunlight, preset.followSunlight);
            }
        }

        void OnEnable()
        {
            StylizedParticlePreset.Changed += OnPresetChanged;
            Apply();
        }

        void OnDisable() => StylizedParticlePreset.Changed -= OnPresetChanged;
        void OnValidate() => appliedScale = -1;

        void OnPresetChanged(StylizedParticlePreset changed)
        {
            if (changed == preset) Apply();
        }

        /// <summary>Re-applies the whole preset (all modules, material and look scaling).</summary>
        public void Apply()
        {
            if (!preset) return;
            float scale = LookScale * emissionMultiplier;
            // Duration and prewarm can only change while stopped.
            bool playing = System.isPlaying;
            if (playing) System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            preset.Apply(System, scale);
            if (playing || Application.isPlaying) System.Play(true);
            appliedScale = scale;
        }

        /// <summary>Only refreshes the emission rate from the look; cheap enough to run every frame.</summary>
        public void RefreshLookScaling()
        {
            if (!preset) return;
            float scale = LookScale * emissionMultiplier;
            if (Mathf.Abs(scale - appliedScale) < 0.01f) return;
            var emission = System.emission;
            emission.rateOverTime = preset.rate * scale;
            appliedScale = scale;
        }

        void Update()
        {
            if (appliedScale < 0) Apply();
            else RefreshLookScaling();
        }
    }
}
