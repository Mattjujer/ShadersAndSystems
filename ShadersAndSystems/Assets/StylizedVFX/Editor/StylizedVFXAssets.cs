using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.VFX.Editor
{
    /// <summary>Procedural shape fields and the default preset library (created once, never overwritten).</summary>
    public static class StylizedVFXAssets
    {
        public const string Root = "Assets/StylizedVFX";
        public const string TextureFolder = Root + "/Textures";
        public const string MaterialFolder = Root + "/Materials";
        public const string PresetFolder = Root + "/Presets";
        public const string ParticleShader = "ShadersAndSystems/Stylized Particle";
        public const string ShaftShader = "ShadersAndSystems/Stylized Light Shaft";
        public const string FogShader = "ShadersAndSystems/Stylized Fog Card";
        const int Size = 128;

        // ------------------------------------------------------------------ shape fields

        [MenuItem("Tools/Stylized VFX/Rebake shape textures", priority = 40)]
        public static void BakeTextures()
        {
            Directory.CreateDirectory(TextureFolder);
            Bake("Puff", PuffField);
            Bake("Flame", FlameField);
            Bake("Leaf", LeafField);
            Bake("Dot", p => Mathf.Clamp01(1 - p.magnitude));
            Bake("Sparkle", p =>
            {
                float star = 1 - Mathf.Sqrt(Mathf.Abs(p.x * p.y)) * 3.2f - p.magnitude * 0.9f;
                return Mathf.Clamp01(Mathf.Max(star, 0.55f - p.magnitude * 1.4f));
            });
            AssetDatabase.SaveAssets();
        }

        public static Texture2D Texture(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{name}.asset");
            if (!texture) { BakeTextures(); texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{name}.asset"); }
            return texture;
        }

        static float Noise(Vector2 p, float scale, float seed) =>
            Mathf.PerlinNoise(p.x * scale + seed, p.y * scale + seed * 1.7f) * 0.65f +
            Mathf.PerlinNoise(p.x * scale * 2.1f + seed * 3, p.y * scale * 2.1f) * 0.35f;

        // Lumpy cloud: union of overlapping circles. Value is the distance into the shape,
        // so eroding with particle alpha shrinks the puff from its edges inward.
        static float PuffField(Vector2 p)
        {
            Vector3[] lobes = { new(0, -0.05f, 0.62f), new(-0.38f, -0.18f, 0.42f), new(0.4f, -0.15f, 0.44f), new(-0.15f, 0.35f, 0.42f), new(0.25f, 0.3f, 0.38f) };
            float value = 0;
            foreach (var l in lobes) value = Mathf.Max(value, 1 - Vector2.Distance(p, new Vector2(l.x, l.y)) / l.z);
            return Mathf.Clamp01(value * 0.85f + (Noise(p, 2.4f, 4) - 0.5f) * 0.25f);
        }

        static float FlameField(Vector2 p)
        {
            float y = (p.y + 1) * 0.5f;                       // 0 bottom, 1 top
            float halfWidth = Mathf.Lerp(0.62f, 0.04f, Mathf.Pow(y, 0.85f));
            float body = 1 - Mathf.Abs(p.x) / Mathf.Max(halfWidth, 0.01f);
            float bottom = Mathf.Clamp01((y - 0.04f) * 4);
            float roundBase = 1 - new Vector2(p.x / 0.62f, (p.y + 0.45f) / 0.55f).magnitude;
            return Mathf.Clamp01(Mathf.Max(body * bottom * (1 - y * 0.35f), roundBase) + (Noise(p, 3, 9) - 0.5f) * 0.2f);
        }

        static float LeafField(Vector2 p)
        {
            var q = new Vector2(p.x * 1.8f, p.y);
            float body = 1 - q.magnitude;
            float tip = 1 - Mathf.Abs(p.x) * 2.2f - Mathf.Abs(p.y);
            return Mathf.Clamp01(Mathf.Max(body, tip * 0.8f) * 3);
        }

        static void Bake(string name, Func<Vector2, float> field)
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2((x + 0.5f) / Size * 2 - 1, (y + 0.5f) / Size * 2 - 1);
                byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(field(p)) * 255);
                pixels[y * Size + x] = new Color32(v, v, v, 255);
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
                { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels); texture.Apply(true);
            string path = $"{TextureFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) { EditorUtility.CopySerialized(texture, existing); UnityEngine.Object.DestroyImmediate(texture); EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(texture, path);
        }

        // ------------------------------------------------------------------ materials

        public static Material Material(string name, string shader, Action<Material> setup)
        {
            Directory.CreateDirectory(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find(shader)) { name = name };
            setup?.Invoke(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material Particle(string name, string texture, Action<Material> setup) => Material(name, ParticleShader, m =>
        {
            m.SetTexture("_ShapeTex", Texture(texture));
            setup?.Invoke(m);
        });

        // ------------------------------------------------------------------ preset library

        static Gradient Life(params (float t, float a)[] alpha) => Life(Color.white, Color.white, alpha);

        static Gradient Life(Color start, Color end, params (float t, float a)[] alpha)
        {
            var g = new Gradient();
            var keys = new GradientAlphaKey[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) keys[i] = new GradientAlphaKey(alpha[i].a, alpha[i].t);
            g.SetKeys(new[] { new GradientColorKey(start, 0), new GradientColorKey(end, 1) }, keys);
            return g;
        }

        static StylizedParticlePreset Preset(string file, Action<StylizedParticlePreset> setup)
        {
            Directory.CreateDirectory(PresetFolder);
            string path = $"{PresetFolder}/{file}.asset";
            var preset = AssetDatabase.LoadAssetAtPath<StylizedParticlePreset>(path);
            if (preset) return preset;
            preset = ScriptableObject.CreateInstance<StylizedParticlePreset>();
            setup(preset);
            AssetDatabase.CreateAsset(preset, path);
            return preset;
        }

        /// <summary>Creates any missing library presets; existing ones keep the artist's edits.</summary>
        public static Dictionary<string, StylizedParticlePreset> EnsureLibrary()
        {
            var library = new Dictionary<string, StylizedParticlePreset>();
            library["Smoke"] = Preset("Chimney smoke", p =>
            {
                p.displayName = "Humo de chimenea"; p.notes = "Bocanadas toon iluminadas que se erosionan al subir y se van con el viento.";
                p.material = Particle("VFX Smoke", "Puff", m =>
                {
                    m.SetColor("_Color", new Color(0.92f, 0.92f, 0.95f)); m.SetFloat("_Lit", 1); m.SetFloat("_Softness", 0.05f);
                    m.SetFloat("_NoiseStrength", 0.3f);
                });
                p.rate = 3.5f; p.maxParticles = 60; p.lifetime = new Vector2(4.5f, 6);
                p.shape = StylizedParticlePreset.EmitterShape.Cone; p.radius = 0.2f; p.coneAngle = 8;
                p.speed = new Vector2(0.7f, 1.1f); p.wind = new Vector3(0.35f, 0.08f, 0.12f); p.drag = 0.3f; p.turbulence = 0.25f;
                p.size = new Vector2(0.7f, 1.1f); p.sizeOverLife = AnimationCurve.EaseInOut(0, 0.5f, 1, 2.4f);
                p.spin = new Vector2(-15, 15); p.colorA = Color.white; p.colorB = new Color(0.86f, 0.87f, 0.92f);
                p.colorOverLife = Life((0, 0.55f), (0.12f, 1), (0.55f, 0.85f), (1, 0));
            });
            library["Flames"] = Preset("Campfire flames", p =>
            {
                p.displayName = "Fuego de fogata"; p.notes = "Llamas con nucleo amarillo y borde rojo; erosion dura, sin luz.";
                p.material = Particle("VFX Flames", "Flame", m =>
                {
                    m.SetColor("_Color", new Color(2.2f, 0.95f, 0.25f)); m.SetColor("_CoreColor", new Color(2.6f, 2.1f, 0.8f));
                    m.SetFloat("_CoreThreshold", 0.5f); m.SetColor("_EdgeColor", new Color(1.8f, 0.3f, 0.12f)); m.SetFloat("_EdgeWidth", 0.12f);
                    m.SetFloat("_Softness", 0.03f); m.SetFloat("_NoiseStrength", 0.35f); m.SetFloat("_NoiseSpeed", 1.4f);
                    m.SetFloat("_SoftDistance", 0.15f); m.SetFloat("_FogAmount", 0.6f);
                });
                p.rate = 16; p.maxParticles = 60; p.lifetime = new Vector2(0.55f, 0.85f);
                p.shape = StylizedParticlePreset.EmitterShape.Cone; p.radius = 0.25f; p.coneAngle = 6;
                p.speed = new Vector2(0.8f, 1.4f); p.gravity = -0.1f; p.drag = 0.8f; p.turbulence = 0.4f; p.turbulenceFrequency = 1.2f;
                p.size = new Vector2(0.55f, 0.9f); p.sizeOverLife = AnimationCurve.EaseInOut(0, 1, 1, 0.45f);
                p.randomRotation = false; p.spin = Vector2.zero;
                p.colorOverLife = Life((0, 0.7f), (0.1f, 1), (0.6f, 0.75f), (1, 0));
            });
            library["Sparks"] = Preset("Campfire sparks", p =>
            {
                p.displayName = "Chispas"; p.notes = "Chispas aditivas estiradas que suben con turbulencia.";
                p.material = Particle("VFX Sparks", "Dot", m =>
                {
                    m.SetColor("_Color", new Color(3, 1.4f, 0.4f)); m.SetFloat("_AlphaMode", 1); m.SetFloat("_DstBlend", 1);
                    m.SetFloat("_Softness", 0.35f); m.SetFloat("_NoiseStrength", 0); m.SetFloat("_SoftDistance", 0); m.SetFloat("_FogAmount", 1);
                });
                p.rate = 7; p.maxParticles = 80; p.lifetime = new Vector2(1, 1.8f);
                p.shape = StylizedParticlePreset.EmitterShape.Cone; p.radius = 0.3f; p.coneAngle = 20;
                p.speed = new Vector2(1.5f, 3); p.gravity = -0.15f; p.drag = 0.6f; p.turbulence = 1.2f; p.turbulenceFrequency = 1.5f;
                p.size = new Vector2(0.05f, 0.09f); p.sizeOverLife = AnimationCurve.Linear(0, 1, 1, 0.4f);
                p.randomRotation = false; p.spin = Vector2.zero; p.stretched = true; p.stretch = 0.045f;
                p.colorOverLife = Life(Color.white, new Color(1, 0.5f, 0.3f), (0, 1), (0.7f, 1), (1, 0));
            });
            library["Embers smoke"] = Preset("Campfire smoke", p =>
            {
                p.displayName = "Humo de fogata"; p.notes = "Humo oscuro y espeso con borde marcado, iluminado por la escena.";
                p.material = Particle("VFX Dark smoke", "Puff", m =>
                {
                    m.SetColor("_Color", new Color(0.45f, 0.43f, 0.46f)); m.SetFloat("_Lit", 0.8f);
                    m.SetColor("_EdgeColor", new Color(0.3f, 0.28f, 0.32f)); m.SetFloat("_EdgeWidth", 0.08f); m.SetFloat("_Softness", 0.04f);
                });
                p.rate = 2.5f; p.maxParticles = 40; p.lifetime = new Vector2(3, 4.5f);
                p.radius = 0.2f; p.coneAngle = 10; p.speed = new Vector2(1, 1.4f); p.wind = new Vector3(0.25f, 0, 0.1f);
                p.drag = 0.4f; p.turbulence = 0.3f; p.size = new Vector2(0.5f, 0.8f); p.sizeOverLife = AnimationCurve.EaseInOut(0, 0.4f, 1, 2);
                p.colorOverLife = Life((0, 0.4f), (0.15f, 1), (0.5f, 0.8f), (1, 0));
            });
            library["Leaves"] = Preset("Falling leaves", p =>
            {
                p.displayName = "Hojas cayendo"; p.notes = "Hojas iluminadas que caen girando y flotan con la turbulencia.";
                p.material = Particle("VFX Leaves", "Leaf", m =>
                {
                    m.SetFloat("_AlphaMode", 1); m.SetFloat("_Lit", 0.9f); m.SetFloat("_Softness", 0.08f); m.SetFloat("_NoiseStrength", 0);
                    m.SetColor("_EdgeColor", new Color(0.25f, 0.35f, 0.12f)); m.SetFloat("_EdgeWidth", 0.12f); m.SetFloat("_SoftDistance", 0.1f);
                });
                p.rate = 5; p.maxParticles = 120; p.lifetime = new Vector2(7, 10); p.emitUpward = false;
                p.shape = StylizedParticlePreset.EmitterShape.Box; p.boxSize = new Vector3(40, 1, 36);
                p.speed = new Vector2(0, 0.1f); p.gravity = 0.04f; p.wind = new Vector3(0.12f, 0, 0.05f); p.drag = 0.9f;
                p.turbulence = 0.7f; p.turbulenceFrequency = 0.35f;
                p.size = new Vector2(0.22f, 0.32f); p.sizeOverLife = AnimationCurve.Linear(0, 1, 1, 1);
                p.spin = new Vector2(-160, 160); p.colorA = new Color(0.45f, 0.72f, 0.3f); p.colorB = new Color(0.95f, 0.72f, 0.25f);
                p.colorOverLife = Life((0, 0), (0.08f, 1), (0.85f, 1), (1, 0));
            });
            library["Dust"] = Preset("Sunlit dust", p =>
            {
                p.displayName = "Polvo en el sol"; p.notes = "Motas que brillan solo con sol fuerte (siguen el perfil de Look).";
                p.material = Particle("VFX Dust", "Dot", m =>
                {
                    m.SetColor("_Color", new Color(1.2f, 1.1f, 0.9f)); m.SetFloat("_AlphaMode", 1); m.SetFloat("_DstBlend", 1);
                    m.SetFloat("_Softness", 0.3f); m.SetFloat("_NoiseStrength", 0); m.SetFloat("_SoftDistance", 0);
                });
                p.rate = 14; p.maxParticles = 220; p.lifetime = new Vector2(5, 8); p.emitUpward = false;
                p.shape = StylizedParticlePreset.EmitterShape.Box; p.boxSize = new Vector3(22, 5, 22);
                p.speed = new Vector2(0, 0.05f); p.drag = 0.5f; p.turbulence = 0.15f; p.turbulenceFrequency = 0.3f;
                p.size = new Vector2(0.04f, 0.08f); p.sizeOverLife = AnimationCurve.Linear(0, 1, 1, 1); p.spin = Vector2.zero;
                p.colorOverLife = Life((0, 0), (0.25f, 0.8f), (0.75f, 0.8f), (1, 0));
                p.followSunlight = 1;
            });
            library["Fireflies"] = Preset("Fireflies", p =>
            {
                p.displayName = "Luciernagas"; p.notes = "Puntos calidos que titilan; aparecen con las luces practicas (noche).";
                p.material = Particle("VFX Fireflies", "Sparkle", m =>
                {
                    m.SetColor("_Color", new Color(2.2f, 2, 0.7f)); m.SetFloat("_AlphaMode", 1); m.SetFloat("_DstBlend", 1);
                    m.SetFloat("_Softness", 0.25f); m.SetFloat("_NoiseStrength", 0); m.SetFloat("_SoftDistance", 0); m.SetFloat("_FogAmount", 0.5f);
                });
                p.rate = 9; p.maxParticles = 120; p.lifetime = new Vector2(4, 7); p.emitUpward = false;
                p.shape = StylizedParticlePreset.EmitterShape.Box; p.boxSize = new Vector3(36, 2.5f, 30);
                p.speed = new Vector2(0, 0.1f); p.drag = 0.4f; p.turbulence = 0.6f; p.turbulenceFrequency = 0.25f;
                p.size = new Vector2(0.14f, 0.24f); p.sizeOverLife = AnimationCurve.Linear(0, 1, 1, 1); p.spin = Vector2.zero; p.randomRotation = false;
                p.colorOverLife = Life((0, 0), (0.15f, 1), (0.3f, 0.2f), (0.45f, 1), (0.65f, 0.3f), (0.8f, 1), (1, 0));
                p.followPracticalLights = 1;
            });
            AssetDatabase.SaveAssets();
            return library;
        }

        public static Material ShaftMaterial() => Material("VFX Light shafts", ShaftShader, null);
        public static Material FogMaterial() => Material("VFX Fog cards", FogShader, null);

        public static IEnumerable<StylizedParticlePreset> AllPresets()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:StylizedParticlePreset"))
            {
                var preset = AssetDatabase.LoadAssetAtPath<StylizedParticlePreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset) yield return preset;
            }
        }
    }
}
