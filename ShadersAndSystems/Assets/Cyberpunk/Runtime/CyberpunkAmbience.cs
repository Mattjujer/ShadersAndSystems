using UnityEngine;

namespace ShadersAndSystems.Cyberpunk
{
    /// <summary>Subtle practical-light animation. All scene geometry and materials are saved assets.</summary>
    public sealed class CyberpunkAmbience : MonoBehaviour
    {
        public Light[] flickeringLights;
        float[] intensities;
        void OnEnable()
        {
            intensities = new float[flickeringLights.Length];
            for (int i = 0; i < intensities.Length; i++)
                if (flickeringLights[i]) intensities[i] = flickeringLights[i].intensity;
        }
        void Update()
        {
            for (int i = 0; i < intensities.Length; i++)
            {
                var lamp = flickeringLights[i];
                if (lamp) lamp.intensity = intensities[i] * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 2.4f, i * 7.2f));
            }
        }
        void OnDisable()
        {
            if (intensities == null) return;
            for (int i = 0; i < intensities.Length; i++)
                if (flickeringLights[i]) flickeringLights[i].intensity = intensities[i];
        }
    }
}
