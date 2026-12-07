using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>Shared swatch drawing for the profile inspector and the Look Manager.</summary>
    static class LookPreview
    {
        static readonly Dictionary<StylizedLookProfile, Texture2D> Ramps = new();
        static readonly Color[] Buffer = new Color[StylizedLookProfile.RampWidth];

        public static Texture2D Ramp(StylizedLookProfile profile)
        {
            if (!Ramps.TryGetValue(profile, out var texture) || !texture)
            {
                texture = new Texture2D(StylizedLookProfile.RampWidth, 1, TextureFormat.RGBA32, false, true)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                Ramps[profile] = texture;
            }
            profile.BakeRamp(Buffer);
            // Show what the ramp means: shadow color on the dark end, sun color on the lit end.
            // Mirrors the shader: sun * lerp(shadowColor, 1, ramp), per channel.
            var shadow = profile.shadowColor;
            for (int i = 0; i < Buffer.Length; i++)
            {
                var r = Buffer[i];
                Buffer[i] = new Color(Mathf.Lerp(shadow.r, 1, r.r), Mathf.Lerp(shadow.g, 1, r.g), Mathf.Lerp(shadow.b, 1, r.b), 1) * profile.sunColor;
            }
            texture.SetPixels(Buffer); texture.Apply(false);
            return texture;
        }

        /// <summary>Sky gradient, sun, shadow, ramp and fog in one strip: the "color script" of the mood.</summary>
        public static void Strip(Rect rect, StylizedLookProfile profile)
        {
            if (!profile) return;
            float w = rect.width;
            var sky = new Rect(rect.x, rect.y, w * 0.28f, rect.height);
            EditorGUI.DrawRect(new Rect(sky.x, sky.y, sky.width, sky.height * 0.5f), profile.skyZenith);
            EditorGUI.DrawRect(new Rect(sky.x, sky.y + sky.height * 0.5f, sky.width, sky.height * 0.5f), profile.skyHorizon);
            var ramp = new Rect(sky.xMax + 2, rect.y, w * 0.44f, rect.height);
            EditorGUI.DrawPreviewTexture(ramp, Ramp(profile));
            float x = ramp.xMax + 2, cell = (rect.xMax - x - 6) / 4;
            Swatch(new Rect(x, rect.y, cell, rect.height), profile.sunColor, "Sol");
            Swatch(new Rect(x + (cell + 2), rect.y, cell, rect.height), profile.shadowColor, "Sombra");
            Swatch(new Rect(x + (cell + 2) * 2, rect.y, cell, rect.height), profile.rimColor * Mathf.Clamp01(profile.rimStrength + 0.3f), "Rim");
            Swatch(new Rect(x + (cell + 2) * 3, rect.y, cell, rect.height), profile.FogFar, "Niebla");
        }

        static void Swatch(Rect rect, Color color, string tooltip)
        {
            color.a = 1;
            EditorGUI.DrawRect(rect, color);
            GUI.Label(rect, new GUIContent(string.Empty, tooltip));
        }
    }

    [CustomEditor(typeof(StylizedLookProfile))]
    public sealed class StylizedLookProfileEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var profile = (StylizedLookProfile)target;
            var rect = GUILayoutUtility.GetRect(10, 34, GUILayout.ExpandWidth(true));
            LookPreview.Strip(rect, profile);
            EditorGUILayout.LabelField("Cielo  |  Rampa sombra -> luz  |  Sol  Sombra  Rim  Niebla", EditorStyles.centeredGreyMiniLabel);

            var controller = Object.FindAnyObjectByType<StylizedLookController>();
            if (controller && controller.profiles != null && System.Array.IndexOf(controller.profiles, profile) is int index && index >= 0)
            {
                using (new EditorGUI.DisabledScope(controller.ActiveIndex == index && !Application.isPlaying))
                    if (GUILayout.Button(controller.ActiveIndex == index ? "Activo en la escena" : "Aplicar en la escena"))
                        controller.SetProfile(index);
            }
            EditorGUILayout.Space(4);
            DrawDefaultInspector();
        }
    }
}
