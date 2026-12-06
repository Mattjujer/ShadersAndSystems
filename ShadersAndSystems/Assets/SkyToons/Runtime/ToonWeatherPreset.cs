using UnityEngine;

namespace ShadersAndSystems.Sky
{
    [CreateAssetMenu(menuName = "Shaders and Systems/Toon weather")]
    public sealed class ToonWeatherPreset : ScriptableObject
    {
        public string displayName;
        public Material skyMaterial;
        public Color zenith, horizon, ground, cloudLight, cloudShadow, sunColor;
        [Range(0, 1)] public float coverage = 0.35f;
        [Range(0.2f, 4)] public float density = 1.5f;
        [Range(0, 1)] public float sunVisibility = 1;
        public Vector3 sunRotation = new Vector3(32, 210, 0);
        public float sunIntensity = 1.3f;
        public Color ambientColor = new Color(0.45f, 0.55f, 0.7f);
        public Color fogColor = new Color(0.65f, 0.8f, 0.9f);
        public float fogDensity = 0.001f;
        public ToonCloudSettings clouds = new ToonCloudSettings();
        [HideInInspector] public int cloudSettingsVersion;
        [Tooltip("Velocidad del viento en metros por segundo en X/Z.")]
        public Vector2 wind = new Vector2(2, 0.4f);
        [Range(0, 900)] public float rainRate;
    }
}
