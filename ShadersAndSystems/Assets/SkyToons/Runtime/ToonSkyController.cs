using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ShadersAndSystems.Sky
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ToonSkyController : MonoBehaviour
    {
        public ToonWeatherPreset[] presets;
        public Light sun;
        public ToonRainSystem rain;
        [Min(0)] public float transitionSeconds = 3;
        [Header("Controles globales (sin modificar los presets)")]
        [Range(0,1), InspectorName("Cantidad de grupos")]
        public float amountMultiplier = 1;
        [Range(0.5f,1.8f), InspectorName("Tamano")]
        public float sizeMultiplier = 1;
        [Range(0,4), InspectorName("Velocidad de desplazamiento")]
        public float windSpeedMultiplier = 1;
        [Range(0,4), InspectorName("Velocidad de deformacion")]
        public float deformationSpeedMultiplier = 1;
        public bool showControls;
        [SerializeField] int selectedPreset;
        public int SelectedPreset => selectedPreset;
        public Material RuntimeMaterial => runtimeMaterial;
        public const int PCSteps = 32, MobileSteps = 16;
        public const int PCMaximumSteps = 48, MobileMaximumSteps = 24;
        Material runtimeMaterial, previousSky;
        bool refresh = true;
        float blend = 1;
        Vector2 windOffset;
        float morphPhase;
        Vector2 controlsScroll;
        WeatherState from, target;

        struct WeatherState
        {
            public Color zenith, horizon, ground, light, shadow, sun, ambient, fog;
            public float coverage, density, visibility, intensity, fogDensity, rainRate;
            public float cloudBottom, cloudThickness, cloudScale;
            public float edgeSoftness, shadowStrength, amount, size, deformation, deformationSpeed;
            public Vector2 wind;
            public Quaternion rotation;
            public static WeatherState Read(ToonWeatherPreset p)
            {
                var c = p.clouds ?? new ToonCloudSettings();
                return new WeatherState {
                zenith = p.zenith, horizon = p.horizon, ground = p.ground, light = p.cloudLight,
                shadow = p.cloudShadow, sun = p.sunColor, ambient = p.ambientColor, fog = p.fogColor,
                coverage = p.coverage, density = p.density, visibility = p.sunVisibility,
                intensity = p.sunIntensity, fogDensity = p.fogDensity, rainRate = p.rainRate,
                wind = p.wind, rotation = Quaternion.Euler(p.sunRotation),
                cloudBottom = c.bottom, cloudThickness = c.thickness, cloudScale = c.scale,
                edgeSoftness = c.edgeSoftness, shadowStrength = c.shadowStrength,
                amount = c.amount, size = c.size, deformation = c.deformation, deformationSpeed = c.deformationSpeed
                };
            }
            public static WeatherState Lerp(WeatherState a, WeatherState b, float t) => new WeatherState {
                zenith = Color.Lerp(a.zenith,b.zenith,t), horizon = Color.Lerp(a.horizon,b.horizon,t),
                ground = Color.Lerp(a.ground,b.ground,t), light = Color.Lerp(a.light,b.light,t),
                shadow = Color.Lerp(a.shadow,b.shadow,t), sun = Color.Lerp(a.sun,b.sun,t),
                ambient = Color.Lerp(a.ambient,b.ambient,t), fog = Color.Lerp(a.fog,b.fog,t),
                coverage = Mathf.Lerp(a.coverage,b.coverage,t), density = Mathf.Lerp(a.density,b.density,t),
                visibility = Mathf.Lerp(a.visibility,b.visibility,t), intensity = Mathf.Lerp(a.intensity,b.intensity,t),
                fogDensity = Mathf.Lerp(a.fogDensity,b.fogDensity,t), rainRate = Mathf.Lerp(a.rainRate,b.rainRate,t),
                wind = Vector2.Lerp(a.wind,b.wind,t), rotation = Quaternion.Slerp(a.rotation,b.rotation,t),
                cloudBottom = Mathf.Lerp(a.cloudBottom,b.cloudBottom,t), cloudThickness = Mathf.Lerp(a.cloudThickness,b.cloudThickness,t),
                cloudScale = Mathf.Lerp(a.cloudScale,b.cloudScale,t),
                edgeSoftness = Mathf.Lerp(a.edgeSoftness,b.edgeSoftness,t), shadowStrength = Mathf.Lerp(a.shadowStrength,b.shadowStrength,t),
                amount = Mathf.Lerp(a.amount,b.amount,t), size = Mathf.Lerp(a.size,b.size,t),
                deformation = Mathf.Lerp(a.deformation,b.deformation,t), deformationSpeed = Mathf.Lerp(a.deformationSpeed,b.deformationSpeed,t)
            };
        }

        void OnEnable()
        {
            previousSky = RenderSettings.skybox;
            windOffset = Vector2.zero; morphPhase = 0;
            refresh = true;
            if (Application.isPlaying && presets != null && presets.Length > 0 && presets[0] && presets[0].skyMaterial)
            {
                runtimeMaterial = new Material(presets[0].skyMaterial) { name = "SkyToons runtime", hideFlags = HideFlags.HideAndDontSave };
                SelectWeather(selectedPreset, true);
            }
        }
        void OnDisable()
        {
            if (runtimeMaterial)
            {
                if (RenderSettings.skybox == runtimeMaterial) RenderSettings.skybox = previousSky;
                if (Application.isPlaying) Destroy(runtimeMaterial); else DestroyImmediate(runtimeMaterial);
            }
            runtimeMaterial = null;
        }
        void OnValidate() => refresh = true;
        public void SelectWeather(int index, bool immediate = false)
        {
            if (presets == null || presets.Length == 0) return;
            index = Mathf.Clamp(index, 0, presets.Length - 1);
            if (!presets[index]) return;
            from = WeatherState.Lerp(from, target, Mathf.SmoothStep(0, 1, blend));
            target = WeatherState.Read(presets[index]);
            selectedPreset = index;
            blend = immediate || !Application.isPlaying || transitionSeconds <= 0 ? 1 : 0;
            if (blend == 1) from = target;
            if (!Application.isPlaying) RenderSettings.skybox = presets[index].skyMaterial;
            Apply(WeatherState.Lerp(from, target, blend));
            refresh = false;
        }
        void Update()
        {
            if (refresh) SelectWeather(selectedPreset, true);
            if (!Application.isPlaying) return;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame) SelectWeather(0);
                if (k.digit2Key.wasPressedThisFrame) SelectWeather(1);
                if (k.digit3Key.wasPressedThisFrame) SelectWeather(2);
                if (k.digit4Key.wasPressedThisFrame) SelectWeather(3);
            }
            blend = Mathf.Min(1, blend + Time.deltaTime / Mathf.Max(transitionSeconds, 0.01f));
            var state = WeatherState.Lerp(from,target,Mathf.SmoothStep(0,1,blend));
            // Integrated clocks avoid jumps when a speed slider or weather preset changes.
            windOffset += state.wind*Mathf.Max(0,windSpeedMultiplier)*Time.deltaTime;
            morphPhase += state.deformationSpeed*Mathf.Max(0,deformationSpeedMultiplier)*0.075f*Time.deltaTime;
            Apply(state);
        }
        void Apply(WeatherState s)
        {
            if (sun) { sun.color = s.sun; sun.intensity = s.intensity; sun.transform.rotation = s.rotation; RenderSettings.sun = sun; }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = s.ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = s.fog;
            RenderSettings.fogDensity = s.fogDensity;
            if (runtimeMaterial)
            {
                WriteMaterial(runtimeMaterial, s);
                runtimeMaterial.SetFloat("_CloudAmount",s.amount*Mathf.Clamp01(amountMultiplier));
                runtimeMaterial.SetFloat("_CloudSize",Mathf.Clamp(s.size*sizeMultiplier,0.45f,1.8f));
                runtimeMaterial.SetFloat("_MorphSpeed",s.deformationSpeed*Mathf.Max(0,deformationSpeedMultiplier));
                runtimeMaterial.SetVector("_Wind",new Vector4(s.wind.x,s.wind.y,0,0)*Mathf.Max(0,windSpeedMultiplier));
                runtimeMaterial.SetVector("_WindOffset",new Vector4(windOffset.x,windOffset.y,0,0));
                runtimeMaterial.SetFloat("_MorphPhase",morphPhase);
                runtimeMaterial.SetFloat("_UseAnimationClock",1);
                runtimeMaterial.SetFloat("_StepCount", QualitySettings.GetQualityLevel() == 0 ? MobileSteps : PCSteps);
                runtimeMaterial.SetFloat("_MaxSteps", QualitySettings.GetQualityLevel() == 0 ? MobileMaximumSteps : PCMaximumSteps);
                RenderSettings.skybox = runtimeMaterial;
            }
            if (rain) rain.SetWeather(s.rainRate, s.wind*Mathf.Max(0,windSpeedMultiplier));
        }
        static void WriteMaterial(Material m, WeatherState s)
        {
            m.SetColor("_Zenith",s.zenith); m.SetColor("_Horizon",s.horizon); m.SetColor("_Ground",s.ground);
            m.SetColor("_CloudLight",s.light); m.SetColor("_CloudShadow",s.shadow); m.SetColor("_SunColor",s.sun);
            m.SetFloat("_Coverage",s.coverage); m.SetFloat("_Density",s.density); m.SetFloat("_SunVisibility",s.visibility);
            m.SetFloat("_CloudBottom",s.cloudBottom); m.SetFloat("_CloudThickness",s.cloudThickness); m.SetFloat("_CloudScale",s.cloudScale);
            m.SetFloat("_CloudAmount",s.amount); m.SetFloat("_CloudSize",s.size);
            m.SetFloat("_MorphStrength",s.deformation); m.SetFloat("_MorphSpeed",s.deformationSpeed);
            m.SetFloat("_EdgeSoftness",s.edgeSoftness); m.SetFloat("_ShadowStrength",s.shadowStrength);
            m.SetVector("_SunDirection", s.rotation * Vector3.back); m.SetVector("_Wind",new Vector4(s.wind.x,s.wind.y,0,0));
        }
        public static void ConfigureMaterial(ToonWeatherPreset preset)
        {
            if (preset && preset.skyMaterial)
            {
                WriteMaterial(preset.skyMaterial, WeatherState.Read(preset));
                preset.skyMaterial.SetFloat("_UseAnimationClock",0);
            }
        }
        void OnGUI()
        {
            if (!Application.isPlaying || presets == null) return;
            GUI.Box(new Rect(16,16,410,92), "SkyToons  /  Clima toon");
            for (int i = 0; i < presets.Length; i++)
                if (presets[i] && GUI.Button(new Rect(26 + i * 98,46,94,28), (i+1) + " " + presets[i].displayName)) SelectWeather(i);
            GUI.Label(new Rect(28,80,390,22), blend < 1 ? "Cambiando el clima..." : presets[selectedPreset].displayName);
            if (GUI.Button(new Rect(436,16,144,30),showControls ? "Cerrar ajustes" : "Ajustes del cielo")) showControls = !showControls;
            if (showControls)
            {
                GUILayout.BeginArea(new Rect(16,118,330,Mathf.Max(120,Mathf.Min(400,Screen.height-180))),GUI.skin.box);
                controlsScroll = GUILayout.BeginScrollView(controlsScroll);
                GUILayout.Label("Controles globales del cielo");
                amountMultiplier = Slider("Cantidad",amountMultiplier,0,1);
                sizeMultiplier = Slider("Tamano",sizeMultiplier,0.5f,1.8f);
                windSpeedMultiplier = Slider("Desplazamiento",windSpeedMultiplier,0,4);
                deformationSpeedMultiplier = Slider("Deformacion",deformationSpeedMultiplier,0,4);
                GUILayout.Label("Colores, volumen, viento y clima:\nseleccionar SkyToons en el Inspector.");
                if (GUILayout.Button("Restablecer multiplicadores"))
                    amountMultiplier = sizeMultiplier = windSpeedMultiplier = deformationSpeedMultiplier = 1;
                GUILayout.EndScrollView(); GUILayout.EndArea();
            }
            GUI.Box(new Rect(16,Screen.height-44,Mathf.Min(740,Screen.width-32),28), "WASD mover | Q/E bajar/subir | Click derecho mirar | Shift rapido | R reiniciar | 1-4 clima");
        }
        static float Slider(string label,float value,float minimum,float maximum)
        {
            GUILayout.Label(label+": "+value.ToString("0.00"));
            return GUILayout.HorizontalSlider(value,minimum,maximum);
        }
    }
}
