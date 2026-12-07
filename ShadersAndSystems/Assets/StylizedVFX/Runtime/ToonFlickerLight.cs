using UnityEngine;

namespace ShadersAndSystems.VFX
{
    /// <summary>Stepped fire flicker: holds a few discrete brightness levels instead of a smooth wobble.</summary>
    [ExecuteAlways, RequireComponent(typeof(Light))]
    public sealed class ToonFlickerLight : MonoBehaviour
    {
        [Min(0)] public float baseIntensity = 2.5f;
        [Range(0, 1)] public float amount = 0.3f;
        [Min(0.1f)] public float changesPerSecond = 9;
        [Range(2, 6)] public int steps = 3;
        public int seed = 3;

        Light target;

        void OnEnable() => target = GetComponent<Light>();

        void Update()
        {
            float time = Application.isPlaying ? Time.time : 0;
            int tick = Mathf.FloorToInt(time * changesPerSecond);
            float noise = Mathf.PerlinNoise(tick * 0.37f + seed * 13.1f, seed);
            float stepped = Mathf.Round(noise * (steps - 1)) / (steps - 1);
            target.intensity = baseIntensity * (1 - amount + stepped * amount * 2);
        }
    }
}
