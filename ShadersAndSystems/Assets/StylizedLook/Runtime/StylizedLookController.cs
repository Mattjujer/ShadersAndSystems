using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Look
{
    /// <summary>
    /// Applies a <see cref="StylizedLookProfile"/> to the scene: shader globals, sun, ambient,
    /// fog, a runtime copy of the toon sky and a hidden post-processing volume.
    /// Profiles blend smoothly in Play mode; in edit mode they update live while being edited.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(100)]
    public sealed class StylizedLookController : MonoBehaviour
    {
        public StylizedLookProfile[] profiles;
        public Light sun;
        [Tooltip("Faroles y ventanas: su intensidad la decide cada perfil.")]
        public Light[] practicalLights;
        [Min(0)] public float practicalBaseIntensity = 3;
        [Min(0)] public float transitionSeconds = 2.5f;
        [Tooltip("Muestra el selector de looks en Play (teclas 1-9).")]
        public bool showRuntimeSwitcher = true;
        [SerializeField] int activeIndex;

        public int ActiveIndex => activeIndex;
        public StylizedLookProfile ActiveProfile => Valid(activeIndex) ? profiles[activeIndex] : null;
        public bool IsTransitioning => blend < 1;

        /// <summary>0 normal, 1 iluminacion, 2 valores, 3 coordenada de rampa, 4 albedo plano.</summary>
        public static int DebugView
        {
            get => debugView;
            set { debugView = value; Shader.SetGlobalFloat(Ids.DebugView, value); }
        }
        static int debugView;

        static class Ids
        {
            public static readonly int Ramp = Shader.PropertyToID("_LookRamp");
            public static readonly int ShadowColor = Shader.PropertyToID("_LookShadowColor");
            public static readonly int ShadowParams = Shader.PropertyToID("_LookShadowParams");
            public static readonly int AmbientSky = Shader.PropertyToID("_LookAmbientSky");
            public static readonly int AmbientEquator = Shader.PropertyToID("_LookAmbientEquator");
            public static readonly int AmbientGround = Shader.PropertyToID("_LookAmbientGround");
            public static readonly int RimColor = Shader.PropertyToID("_LookRimColor");
            public static readonly int RimParams = Shader.PropertyToID("_LookRimParams");
            public static readonly int SpecColor = Shader.PropertyToID("_LookSpecColor");
            public static readonly int SpecParams = Shader.PropertyToID("_LookSpecParams");
            public static readonly int FogNear = Shader.PropertyToID("_LookFogNear");
            public static readonly int FogFar = Shader.PropertyToID("_LookFogFar");
            public static readonly int FogParams = Shader.PropertyToID("_LookFogParams");
            public static readonly int HeightFogColor = Shader.PropertyToID("_LookHeightFogColor");
            public static readonly int HeightFogParams = Shader.PropertyToID("_LookHeightFogParams");
            public static readonly int OutlineColor = Shader.PropertyToID("_LookOutlineColor");
            public static readonly int OutlineParams = Shader.PropertyToID("_LookOutlineParams");
            public static readonly int Practical = Shader.PropertyToID("_LookPractical");
            public static readonly int DebugView = Shader.PropertyToID("_LookDebugView");
        }

        struct LookState
        {
            public Color sunColor, shadowColor, ambientSky, ambientEquator, ambientGround, rimColor, specColor;
            public Color fogNear, fogFar, heightFogColor, outlineColor;
            public Color zenith, horizon, skyGround, cloudLight, cloudShadow, sunDisc, practicalColor, colorFilter, vignetteColor;
            public float sunIntensity, castShadow, ambientIntensity, rimStrength, rimWidth, rimSoftness, rimLit;
            public float specStrength, specSize, specSoftness, fogOn, fogStart, fogEnd, fogMax, fogCurve;
            public float heightBase, heightFalloff, heightOpacity, heightDistance;
            public float outlineWidth, outlineAlbedo, outlineFadeStart, outlineFadeEnd;
            public float sunVisibility, coverage, cloudAmount, practical;
            public float exposure, contrast, saturation, bloom, bloomThreshold, vignette;
            public Vector2 wind;
            public Quaternion sunRotation;

            public static LookState Read(StylizedLookProfile p) => new LookState
            {
                sunColor = p.sunColor, shadowColor = p.shadowColor, ambientSky = p.ambientSky, ambientEquator = p.ambientEquator,
                ambientGround = p.ambientGround, rimColor = p.rimColor, specColor = p.specularColor,
                fogNear = p.fogNearColor, fogFar = p.FogFar, heightFogColor = p.heightFogColor, outlineColor = p.outlineColor,
                zenith = p.skyZenith, horizon = p.skyHorizon, skyGround = p.skyGround, cloudLight = p.cloudLight,
                cloudShadow = p.cloudShadow, sunDisc = p.sunDiscColor, practicalColor = p.practicalColor,
                colorFilter = p.colorFilter, vignetteColor = p.vignetteColor,
                sunIntensity = p.sunIntensity, castShadow = p.castShadowStrength, ambientIntensity = p.ambientIntensity,
                rimStrength = p.rimStrength, rimWidth = p.rimWidth, rimSoftness = p.rimSoftness, rimLit = p.rimOnLitSide,
                specStrength = p.specularStrength, specSize = p.specularSize, specSoftness = p.specularSoftness,
                fogOn = p.fogEnabled ? 1 : 0, fogStart = p.fogStart, fogEnd = p.fogEnd, fogMax = p.fogMaxOpacity, fogCurve = p.fogCurve,
                heightBase = p.heightFogBase, heightFalloff = p.heightFogFalloff, heightOpacity = p.heightFogOpacity,
                heightDistance = p.heightFogDistance,
                outlineWidth = p.outlineWidth, outlineAlbedo = p.outlineUsesAlbedo,
                outlineFadeStart = p.outlineFadeStart, outlineFadeEnd = p.outlineFadeEnd,
                sunVisibility = p.sunDiscVisibility, coverage = p.cloudCoverage, cloudAmount = p.cloudAmount,
                practical = p.practicalLights, exposure = p.postExposure, contrast = p.contrast, saturation = p.saturation,
                bloom = p.bloomIntensity, bloomThreshold = p.bloomThreshold, vignette = p.vignette,
                wind = p.wind, sunRotation = p.SunRotation
            };

            public static LookState Lerp(LookState a, LookState b, float t)
            {
                Color C(Color x, Color y) => Color.Lerp(x, y, t);
                float F(float x, float y) => Mathf.Lerp(x, y, t);
                return new LookState
                {
                    sunColor = C(a.sunColor, b.sunColor), shadowColor = C(a.shadowColor, b.shadowColor),
                    ambientSky = C(a.ambientSky, b.ambientSky), ambientEquator = C(a.ambientEquator, b.ambientEquator),
                    ambientGround = C(a.ambientGround, b.ambientGround), rimColor = C(a.rimColor, b.rimColor),
                    specColor = C(a.specColor, b.specColor), fogNear = C(a.fogNear, b.fogNear), fogFar = C(a.fogFar, b.fogFar),
                    heightFogColor = C(a.heightFogColor, b.heightFogColor), outlineColor = C(a.outlineColor, b.outlineColor),
                    zenith = C(a.zenith, b.zenith), horizon = C(a.horizon, b.horizon), skyGround = C(a.skyGround, b.skyGround),
                    cloudLight = C(a.cloudLight, b.cloudLight), cloudShadow = C(a.cloudShadow, b.cloudShadow),
                    sunDisc = C(a.sunDisc, b.sunDisc), practicalColor = C(a.practicalColor, b.practicalColor),
                    colorFilter = C(a.colorFilter, b.colorFilter), vignetteColor = C(a.vignetteColor, b.vignetteColor),
                    sunIntensity = F(a.sunIntensity, b.sunIntensity), castShadow = F(a.castShadow, b.castShadow),
                    ambientIntensity = F(a.ambientIntensity, b.ambientIntensity), rimStrength = F(a.rimStrength, b.rimStrength),
                    rimWidth = F(a.rimWidth, b.rimWidth), rimSoftness = F(a.rimSoftness, b.rimSoftness), rimLit = F(a.rimLit, b.rimLit),
                    specStrength = F(a.specStrength, b.specStrength), specSize = F(a.specSize, b.specSize),
                    specSoftness = F(a.specSoftness, b.specSoftness), fogOn = F(a.fogOn, b.fogOn),
                    fogStart = F(a.fogStart, b.fogStart), fogEnd = F(a.fogEnd, b.fogEnd), fogMax = F(a.fogMax, b.fogMax),
                    fogCurve = F(a.fogCurve, b.fogCurve), heightBase = F(a.heightBase, b.heightBase),
                    heightFalloff = F(a.heightFalloff, b.heightFalloff), heightOpacity = F(a.heightOpacity, b.heightOpacity),
                    heightDistance = F(a.heightDistance, b.heightDistance),
                    outlineWidth = F(a.outlineWidth, b.outlineWidth), outlineAlbedo = F(a.outlineAlbedo, b.outlineAlbedo),
                    outlineFadeStart = F(a.outlineFadeStart, b.outlineFadeStart), outlineFadeEnd = F(a.outlineFadeEnd, b.outlineFadeEnd),
                    sunVisibility = F(a.sunVisibility, b.sunVisibility), coverage = F(a.coverage, b.coverage),
                    cloudAmount = F(a.cloudAmount, b.cloudAmount), practical = F(a.practical, b.practical),
                    exposure = F(a.exposure, b.exposure), contrast = F(a.contrast, b.contrast), saturation = F(a.saturation, b.saturation),
                    bloom = F(a.bloom, b.bloom), bloomThreshold = F(a.bloomThreshold, b.bloomThreshold), vignette = F(a.vignette, b.vignette),
                    wind = Vector2.Lerp(a.wind, b.wind, t), sunRotation = Quaternion.Slerp(a.sunRotation, b.sunRotation, t)
                };
            }
        }

        LookState from, target;
        readonly Color[] rampFrom = new Color[StylizedLookProfile.RampWidth];
        readonly Color[] rampTarget = new Color[StylizedLookProfile.RampWidth];
        readonly Color[] rampBlend = new Color[StylizedLookProfile.RampWidth * 2];
        float blend = 1;
        bool dirty = true;
        Texture2D ramp;
        Material runtimeSky, skySource;
        Material previousSkybox;
        GameObject postObject;
        VolumeProfile postProfile;
        ColorAdjustments colorAdjustments;
        Bloom bloomComponent;
        Vignette vignetteComponent;
        Vector2 windOffset;

        bool Valid(int index) => profiles != null && index >= 0 && index < profiles.Length && profiles[index];

        void OnEnable()
        {
            StylizedLookProfile.Changed += OnProfileChanged;
            previousSkybox = RenderSettings.skybox;
            ramp = new Texture2D(StylizedLookProfile.RampWidth, 2, TextureFormat.RGBA32, false, true)
            {
                name = "Stylized look ramp (runtime)", hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            CreatePost();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += OnSceneSaving;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaved += OnSceneSaved;
#endif
            Shader.SetGlobalFloat(Ids.DebugView, debugView);
            SetProfile(activeIndex, true);
        }

        void OnDisable()
        {
            StylizedLookProfile.Changed -= OnProfileChanged;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= OnSceneSaving;
            UnityEditor.SceneManagement.EditorSceneManager.sceneSaved -= OnSceneSaved;
#endif
            if (runtimeSky && RenderSettings.skybox == runtimeSky) RenderSettings.skybox = previousSkybox;
            Release(runtimeSky); Release(ramp); Release(postProfile); Release(postObject);
            runtimeSky = null; skySource = null; ramp = null; postProfile = null; postObject = null;
        }

        static void Release(Object o)
        {
            if (!o) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void OnValidate() => dirty = true;

        void OnProfileChanged(StylizedLookProfile profile)
        {
            if (profiles == null) return;
            foreach (var p in profiles) if (p == profile) { dirty = true; break; }
#if UNITY_EDITOR
            if (dirty && !Application.isPlaying) { Refresh(); UnityEditor.SceneView.RepaintAll(); }
#endif
        }

        /// <summary>Switch to a profile. Blends over <see cref="transitionSeconds"/> in Play mode.</summary>
        public void SetProfile(int index, bool immediate = false)
        {
            if (!Valid(index)) return;
            from = LookState.Lerp(from, target, Smooth(blend));
            System.Array.Copy(CurrentRamp(), rampFrom, rampFrom.Length);
            activeIndex = index;
            target = LookState.Read(profiles[index]);
            profiles[index].BakeRamp(rampTarget);
            blend = immediate || !Application.isPlaying || transitionSeconds <= 0 ? 1 : 0;
            if (blend >= 1) { from = target; System.Array.Copy(rampTarget, rampFrom, rampFrom.Length); }
            Apply(LookState.Lerp(from, target, Smooth(blend)), Smooth(blend));
            dirty = false;
        }

        /// <summary>Edit-mode preview between two profiles (used by the Look Manager window).</summary>
        public void PreviewBlend(int a, int b, float t)
        {
            if (!Valid(a) || !Valid(b)) return;
            from = LookState.Read(profiles[a]); profiles[a].BakeRamp(rampFrom);
            target = LookState.Read(profiles[b]); profiles[b].BakeRamp(rampTarget);
            activeIndex = t < 0.5f ? a : b;
            blend = 1;
            Apply(LookState.Lerp(from, target, t), t);
        }

        /// <summary>Re-reads the active profile without a transition (after editing it).</summary>
        public void Refresh() => SetProfile(activeIndex, true);

        Color[] CurrentRamp()
        {
            var result = new Color[StylizedLookProfile.RampWidth];
            float t = Smooth(blend);
            for (int i = 0; i < result.Length; i++) result[i] = Color.Lerp(rampFrom[i], rampTarget[i], t);
            return result;
        }

        static float Smooth(float t) => Mathf.SmoothStep(0, 1, t);

        void Update()
        {
            if (dirty) Refresh();
            if (!Application.isPlaying) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && profiles != null)
            {
                for (int i = 0; i < Mathf.Min(9, profiles.Length); i++)
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame) SetProfile(i);
                if (keyboard.f1Key.wasPressedThisFrame) showRuntimeSwitcher = !showRuntimeSwitcher;
            }
            var state = LookState.Lerp(from, target, Smooth(blend));
            windOffset += state.wind * Time.deltaTime;
            if (blend < 1)
            {
                blend = Mathf.Min(1, blend + Time.deltaTime / Mathf.Max(0.01f, transitionSeconds));
                Apply(LookState.Lerp(from, target, Smooth(blend)), Smooth(blend));
            }
            else if (runtimeSky) runtimeSky.SetVector("_WindOffset", new Vector4(windOffset.x, windOffset.y, 0, 0));
        }

        void Apply(LookState s, float rampT)
        {
            WriteRamp(rampT);
            Shader.SetGlobalTexture(Ids.Ramp, ramp);
            Shader.SetGlobalColor(Ids.ShadowColor, s.shadowColor);
            Shader.SetGlobalVector(Ids.ShadowParams, new Vector4(s.castShadow, 0, 0, 0));
            Shader.SetGlobalColor(Ids.AmbientSky, s.ambientSky * s.ambientIntensity);
            Shader.SetGlobalColor(Ids.AmbientEquator, s.ambientEquator * s.ambientIntensity);
            Shader.SetGlobalColor(Ids.AmbientGround, s.ambientGround * s.ambientIntensity);
            Shader.SetGlobalColor(Ids.RimColor, s.rimColor * s.rimStrength);
            Shader.SetGlobalVector(Ids.RimParams, new Vector4(s.rimWidth, s.rimSoftness, s.rimLit, 0));
            Shader.SetGlobalColor(Ids.SpecColor, s.specColor * s.specStrength);
            Shader.SetGlobalVector(Ids.SpecParams, new Vector4(1 - s.specSize * s.specSize * 0.35f, s.specSoftness * 0.1f, 0, 0));
            Shader.SetGlobalColor(Ids.FogNear, s.fogNear);
            Shader.SetGlobalColor(Ids.FogFar, s.fogFar);
            Shader.SetGlobalVector(Ids.FogParams, new Vector4(s.fogStart, Mathf.Max(s.fogEnd, s.fogStart + 0.1f), s.fogMax * s.fogOn, s.fogCurve));
            Shader.SetGlobalColor(Ids.HeightFogColor, s.heightFogColor);
            Shader.SetGlobalVector(Ids.HeightFogParams, new Vector4(s.heightBase, s.heightFalloff, s.heightOpacity * s.fogOn, s.heightDistance));
            Shader.SetGlobalColor(Ids.OutlineColor, s.outlineColor);
            Shader.SetGlobalVector(Ids.OutlineParams, new Vector4(s.outlineWidth, s.outlineAlbedo, s.outlineFadeStart, Mathf.Max(s.outlineFadeEnd, s.outlineFadeStart + 0.1f)));
            Shader.SetGlobalVector(Ids.Practical, new Vector4(s.practicalColor.r, s.practicalColor.g, s.practicalColor.b, s.practical));

            if (sun)
            {
                sun.color = s.sunColor; sun.intensity = s.sunIntensity;
                sun.shadowStrength = 1;
                sun.transform.rotation = s.sunRotation;
                RenderSettings.sun = sun;
            }
            if (practicalLights != null)
                foreach (var light in practicalLights)
                {
                    if (!light) continue;
                    light.color = s.practicalColor;
                    light.intensity = practicalBaseIntensity * s.practical;
                    light.enabled = s.practical > 0.01f;
                }

            // Built-in settings keep non-stylized shaders (water, particles) in the same mood.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.ambientSky * s.ambientIntensity;
            RenderSettings.ambientEquatorColor = s.ambientEquator * s.ambientIntensity;
            RenderSettings.ambientGroundColor = s.ambientGround * s.ambientIntensity;
            RenderSettings.fog = s.fogOn > 0.5f;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(s.fogNear, s.fogFar, 0.6f);
            RenderSettings.fogStartDistance = s.fogStart;
            RenderSettings.fogEndDistance = s.fogStart + (s.fogEnd - s.fogStart) / Mathf.Max(0.05f, s.fogMax);

            ApplySky(s);
            ApplyPost(s);
        }

        void WriteRamp(float t)
        {
            int width = StylizedLookProfile.RampWidth;
            for (int i = 0; i < width; i++)
            {
                var c = Color.Lerp(rampFrom[i], rampTarget[i], t);
                rampBlend[i] = c; rampBlend[i + width] = c;
            }
            ramp.SetPixels(rampBlend);
            ramp.Apply(false, false);
        }

        void ApplySky(LookState s)
        {
            var source = ActiveProfile ? ActiveProfile.skyMaterial : null;
            if (!source) return;
            if (!runtimeSky)
            {
                runtimeSky = new Material(source) { name = "Stylized look sky (runtime)", hideFlags = HideFlags.HideAndDontSave };
                skySource = source;
            }
            else if (skySource != source)
            {
                runtimeSky.shader = source.shader;
                runtimeSky.CopyPropertiesFromMaterial(source);
                skySource = source;
            }
            runtimeSky.SetColor("_Zenith", s.zenith); runtimeSky.SetColor("_Horizon", s.horizon);
            runtimeSky.SetColor("_Ground", s.skyGround); runtimeSky.SetColor("_CloudLight", s.cloudLight);
            runtimeSky.SetColor("_CloudShadow", s.cloudShadow); runtimeSky.SetColor("_SunColor", s.sunDisc);
            runtimeSky.SetFloat("_SunVisibility", s.sunVisibility);
            runtimeSky.SetFloat("_Coverage", s.coverage); runtimeSky.SetFloat("_CloudAmount", s.cloudAmount);
            runtimeSky.SetVector("_SunDirection", s.sunRotation * Vector3.back);
            runtimeSky.SetVector("_Wind", new Vector4(s.wind.x, s.wind.y, 0, 0));
            runtimeSky.SetVector("_WindOffset", new Vector4(windOffset.x, windOffset.y, 0, 0));
            runtimeSky.SetFloat("_UseAnimationClock", Application.isPlaying ? 1 : 0);
            RenderSettings.skybox = runtimeSky;
        }

        void CreatePost()
        {
            postObject = new GameObject("Stylized look post (runtime)") { hideFlags = HideFlags.HideAndDontSave };
            var volume = postObject.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10;
            postProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            postProfile.hideFlags = HideFlags.HideAndDontSave;
            var tone = postProfile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
            colorAdjustments = postProfile.Add<ColorAdjustments>(true);
            bloomComponent = postProfile.Add<Bloom>(true);
            vignetteComponent = postProfile.Add<Vignette>(true);
            volume.sharedProfile = postProfile;
        }

        void ApplyPost(LookState s)
        {
            if (!postProfile) return;
            colorAdjustments.postExposure.Override(s.exposure);
            colorAdjustments.contrast.Override(s.contrast);
            colorAdjustments.saturation.Override(s.saturation);
            colorAdjustments.colorFilter.Override(s.colorFilter);
            bloomComponent.intensity.Override(s.bloom);
            bloomComponent.threshold.Override(s.bloomThreshold);
            vignetteComponent.intensity.Override(s.vignette);
            vignetteComponent.color.Override(s.vignetteColor);
            vignetteComponent.smoothness.Override(0.45f);
        }

#if UNITY_EDITOR
        // The runtime sky lives only in memory; save the scene with the authored sky asset instead.
        void OnSceneSaving(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (scene == gameObject.scene && runtimeSky && RenderSettings.skybox == runtimeSky)
                RenderSettings.skybox = skySource;
        }
        void OnSceneSaved(UnityEngine.SceneManagement.Scene scene)
        {
            if (scene == gameObject.scene && runtimeSky) RenderSettings.skybox = runtimeSky;
        }
#endif

        void OnGUI()
        {
            if (!Application.isPlaying || !showRuntimeSwitcher || profiles == null) return;
            int count = profiles.Length;
            float width = Mathf.Min(Screen.width - 32, 24 + count * 132);
            GUI.Box(new Rect(16, 16, width, 92), "Stylized Look  /  Mood del juego");
            for (int i = 0; i < count; i++)
                if (profiles[i] && GUI.Button(new Rect(26 + i * 132, 44, 126, 28), (i + 1) + "  " + profiles[i].displayName))
                    SetProfile(i);
            var active = ActiveProfile;
            GUI.Label(new Rect(28, 78, width - 24, 22), blend < 1 ? "Transicion..." : active ? active.notes : "");
            GUI.Box(new Rect(16, Screen.height - 44, Mathf.Min(760, Screen.width - 32), 28),
                "1-" + count + " cambiar look | F1 ocultar panel | WASD mover | Q/E bajar/subir | Click derecho mirar | Shift rapido");
        }
    }
}
