using System;
using UnityEngine;

namespace ShadersAndSystems.Look
{
    /// <summary>
    /// One art-directed "mood" for the whole scene: toon light, colored shadows, rim,
    /// stylized fog, outlines, sky colors and grading. Shaders read it through globals,
    /// so changing a profile restyles every Stylized Lit material at once.
    /// </summary>
    [CreateAssetMenu(menuName = "Shaders and Systems/Stylized Look Profile", order = 0)]
    public sealed class StylizedLookProfile : ScriptableObject
    {
        public const int RampWidth = 256;

        /// <summary>Raised when any profile is edited, so live controllers refresh in edit mode.</summary>
        public static event Action<StylizedLookProfile> Changed;

        [Header("Identidad")]
        public string displayName = "Nuevo look";
        [TextArea(2, 4)] public string notes;

        [Header("Sol / luz principal")]
        public Color sunColor = new Color(1, 0.95f, 0.84f);
        [Range(0, 3)] public float sunIntensity = 1.25f;
        [Range(-10, 90), Tooltip("Altura del sol sobre el horizonte, en grados.")]
        public float sunElevation = 42;
        [Range(0, 360), Tooltip("Direccion desde la que llega la luz, en grados.")]
        public float sunAzimuth = 215;

        [Header("Sombreado toon")]
        [Tooltip("Forma de la transicion luz/sombra. Izquierda = lado oscuro, derecha = lado iluminado. " +
                 "Negro usa el color de sombra, blanco usa la luz del sol. Los colores intermedios tinen la banda.")]
        public Gradient shadowRamp = DefaultRamp();
        [Tooltip("Color de la luz en la sombra. Las sombras de color (no grises) son la base del look estilizado.")]
        public Color shadowColor = new Color(0.42f, 0.42f, 0.62f);
        [Range(0, 1), Tooltip("Cuanto oscurecen las sombras proyectadas (0 = no se ven, 1 = igual que el lado oscuro).")]
        public float castShadowStrength = 1;

        [Header("Luz ambiente (cielo / horizonte / suelo)")]
        public Color ambientSky = new Color(0.36f, 0.45f, 0.6f);
        public Color ambientEquator = new Color(0.32f, 0.36f, 0.4f);
        public Color ambientGround = new Color(0.22f, 0.2f, 0.18f);
        [Range(0, 2)] public float ambientIntensity = 0.55f;

        [Header("Rim light (contorno iluminado)")]
        public Color rimColor = new Color(1, 0.96f, 0.86f);
        [Range(0, 2)] public float rimStrength = 0.45f;
        [Range(0, 1), Tooltip("Ancho del borde iluminado.")]
        public float rimWidth = 0.28f;
        [Range(0.001f, 0.5f)] public float rimSoftness = 0.04f;
        [Range(0, 1), Tooltip("1 = el rim solo aparece en el lado iluminado.")]
        public float rimOnLitSide = 0.7f;

        [Header("Brillo especular toon")]
        public Color specularColor = new Color(1, 1, 0.94f);
        [Range(0, 2)] public float specularStrength = 0.35f;
        [Range(0, 1), Tooltip("Tamano del brillo: valores bajos = punto pequeno.")]
        public float specularSize = 0.12f;
        [Range(0.001f, 0.3f)] public float specularSoftness = 0.02f;

        [Header("Niebla estilizada")]
        public bool fogEnabled = true;
        [Tooltip("Color de la niebla cerca del inicio.")]
        public Color fogNearColor = new Color(0.72f, 0.84f, 0.9f);
        [Tooltip("Color de la niebla en la distancia.")]
        public Color fogFarColor = new Color(0.72f, 0.88f, 0.97f);
        [Tooltip("Usa el color del horizonte del cielo como color lejano, para que el fondo se funda con el cielo.")]
        public bool fogFarFromHorizon = true;
        [Min(0)] public float fogStart = 25;
        [Min(0.1f)] public float fogEnd = 220;
        [Range(0, 1), Tooltip("Opacidad maxima de la niebla en la distancia.")]
        public float fogMaxOpacity = 0.85f;
        [Range(0, 3), Tooltip("Curva de la niebla: <1 aparece antes, >1 se concentra al fondo.")]
        public float fogCurve = 1.2f;
        [Space]
        public Color heightFogColor = new Color(0.8f, 0.88f, 0.92f);
        [Tooltip("Altura (mundo) por debajo de la cual se acumula la niebla baja.")]
        public float heightFogBase = 1.5f;
        [Min(0.01f), Tooltip("Metros por encima de la base en que la niebla desaparece.")]
        public float heightFogFalloff = 6;
        [Range(0, 1)] public float heightFogOpacity = 0;
        [Min(0.01f), Tooltip("La niebla baja empieza a verse desde esta distancia a la camara.")]
        public float heightFogDistance = 30;

        [Header("Contornos (outline)")]
        public Color outlineColor = new Color(0.14f, 0.12f, 0.16f);
        [Range(0, 6), Tooltip("Grosor en pixeles a 1080p.")]
        public float outlineWidth = 1.6f;
        [Range(0, 1), Tooltip("Mezcla el color del contorno con el color del objeto (lineas de color, no negras).")]
        public float outlineUsesAlbedo = 0.6f;
        [Min(0), Tooltip("Distancia en la que el contorno empieza a afinarse.")]
        public float outlineFadeStart = 25;
        [Min(0.1f)] public float outlineFadeEnd = 90;

        [Header("Cielo (Toon Sky)")]
        [Tooltip("Material base con el shader ShadersAndSystems/Toon Sky. Se usa una copia en tiempo real; el asset no se modifica.")]
        public Material skyMaterial;
        public Color skyZenith = new Color(0.14f, 0.43f, 0.83f);
        public Color skyHorizon = new Color(0.72f, 0.9f, 0.97f);
        public Color skyGround = new Color(0.4f, 0.6f, 0.64f);
        public Color cloudLight = new Color(1, 0.98f, 0.92f);
        public Color cloudShadow = new Color(0.48f, 0.63f, 0.81f);
        public Color sunDiscColor = new Color(1, 0.91f, 0.72f);
        [Range(0, 1)] public float sunDiscVisibility = 1;
        [Range(0, 1)] public float cloudCoverage = 0.32f;
        [Range(0, 1)] public float cloudAmount = 1;
        public Vector2 wind = new Vector2(2, 0.4f);

        [Header("Luces practicas (faroles, ventanas)")]
        [Range(0, 2), Tooltip("Multiplica las luces practicas del controlador y la emision marcada como 'practica' en los materiales.")]
        public float practicalLights = 0;
        public Color practicalColor = new Color(1, 0.72f, 0.4f);

        [Header("Gradacion de color (post)")]
        [Range(-2, 2)] public float postExposure = 0;
        [Range(-50, 50)] public float contrast = 8;
        [Range(-60, 60)] public float saturation = 10;
        public Color colorFilter = Color.white;
        [Range(0, 2)] public float bloomIntensity = 0.15f;
        [Range(0.5f, 2)] public float bloomThreshold = 1.1f;
        [Range(0, 0.6f)] public float vignette = 0.18f;
        public Color vignetteColor = new Color(0.1f, 0.08f, 0.16f);

        public Color FogFar => fogFarFromHorizon ? skyHorizon : fogFarColor;
        public Quaternion SunRotation => Quaternion.Euler(sunElevation, sunAzimuth, 0);

        /// <summary>Evaluates the ramp into a linear mask/tint strip used by every Stylized Lit shader.</summary>
        public void BakeRamp(Color[] target)
        {
            var ramp = shadowRamp ?? DefaultRamp();
            for (int i = 0; i < target.Length; i++) target[i] = ramp.Evaluate(i / (target.Length - 1f));
        }

        public static Gradient DefaultRamp() => Ramp(
            (0.47f, 0), (0.5f, 0.55f), (0.66f, 0.55f), (0.69f, 1));

        /// <summary>Builds a grayscale ramp from (position, value) pairs. Close pairs make crisp bands.</summary>
        public static Gradient Ramp(params (float time, float value)[] keys)
        {
            var colors = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                colors[i] = new GradientColorKey(new Color(keys[i].value, keys[i].value, keys[i].value), keys[i].time);
            var gradient = new Gradient { mode = GradientMode.Blend };
            gradient.SetKeys(colors, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return gradient;
        }

        void OnValidate()
        {
            fogEnd = Mathf.Max(fogEnd, fogStart + 0.1f);
            outlineFadeEnd = Mathf.Max(outlineFadeEnd, outlineFadeStart + 0.1f);
            Changed?.Invoke(this);
        }

        /// <summary>Notify listeners after a scripted change (tools call this after editing values).</summary>
        public void NotifyChanged() => Changed?.Invoke(this);
    }
}
