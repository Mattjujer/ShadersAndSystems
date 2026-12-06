using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Water.Editor
{
    /// <summary>Builds a small periodic lookup once; no noise generation or simulation runs on the CPU in Play.</summary>
    public static class WaterPatternGenerator
    {
        const string Path = "Assets/Water/Textures/WaterPatterns.png";

        [MenuItem("Tools/Water/Generate caustics and foam pattern")]
        public static void GenerateAndInstall()
        {
            Generate();
            Install();
        }

        public static void Install()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
            if (!texture) { Generate(); texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Path); }
            var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/Water/Demo/Water.mat");
            if (water) { water.SetTexture("_WaterPattern", texture); EditorUtility.SetDirty(water); }
            foreach (string path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (!renderer) continue;
                foreach (var feature in renderer.rendererFeatures)
                {
                    if (feature is not UnderwaterRendererFeature) continue;
                    var serialized = new SerializedObject(feature);
                    serialized.FindProperty("waterPattern").objectReferenceValue = texture;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feature);
                }
                renderer.SetDirty();
            }
            // Upgrade the existing demo in place; retain its camera, lighting and user adjustments.
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                var mesh = renderer.GetComponent<MeshFilter>();
                if (!mesh || !mesh.sharedMesh || renderer.GetComponent<WaterFoamContact>()) continue;
                string meshName = mesh.sharedMesh.name;
                if (meshName != "Sphere" && meshName != "Cylinder") continue;
                if (!renderer.transform.parent || (renderer.transform.parent.name != "Shore rocks" &&
                    renderer.transform.parent.name != "Timber pier")) continue;
                var contact = Undo.AddComponent<WaterFoamContact>(renderer.gameObject);
                contact.spherical = meshName == "Sphere";
                EditorUtility.SetDirty(contact);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
            }
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.isDirty && scene.path == "Assets/Scenes/WaterToon.unity")
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Shared 256px caustics/foam lookup installed in both water renderers.");
        }

        static void Generate()
        {
            Directory.CreateDirectory("Assets/Water/Textures");
            const int size = 256;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                // Bake sparse, soft light foci; there are no contour lines in the caustic field.
                // Only R changes; the foam/bubble channels retain their existing patterns.
                float caustic = 0;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                    caustic += CausticFocus(uv + new Vector2((sx - 0.5f) * 0.5f / size,
                        (sy - 0.5f) * 0.5f / size)) * 0.25f;
                float breakup = Noise(uv * 6, 6, 31) * 0.65f + Noise(uv * 12, 12, 63) * 0.35f;
                Distances(uv * 24, 24, 107, out float bubble, out _);
                float rim = 1 - Smooth(0.025f, 0.12f, Mathf.Abs(bubble - 0.24f));
                float fine = Noise(uv * 20, 20, 193) * 0.7f + Noise(uv * 40, 40, 211) * 0.3f;
                pixels[y * size + x] = new Color(caustic, breakup, rim, fine);
            }
            var image = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            image.SetPixels32(pixels);
            image.Apply();
            File.WriteAllBytes(Path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 2;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
            importer.maxTextureSize = size;
            importer.SaveAndReimport();
        }

        static float CausticFocus(Vector2 uv)
        {
            const int period = 8;
            Vector2 warp = new Vector2(Noise(uv * 3, 3, 317), Noise(uv * 3, 3, 419)) - Vector2.one * 0.5f;
            Vector2 p = uv * period + warp * 0.65f;
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            float distortion = Mathf.Lerp(0.8f, 1.25f, Noise(uv * 16, 16, 641));
            float light = 0;
            // Offline only: random positions, sizes and orientations avoid a uniform dot grid.
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                if (Hash(x, y, period, 523) > 0.36f) continue;
                Vector2 center = new Vector2(x + Mathf.Lerp(0.15f, 0.85f, Hash(x, y, period, 751)),
                    y + Mathf.Lerp(0.15f, 0.85f, Hash(x, y, period, 863)));
                float angle = Hash(x, y, period, 947) * Mathf.PI * 2;
                float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
                Vector2 delta = p - center;
                Vector2 local = new Vector2(c * delta.x - s * delta.y, s * delta.x + c * delta.y);
                local.x /= Mathf.Lerp(0.16f, 0.26f, Hash(x, y, period, 1051));
                local.y /= Mathf.Lerp(0.23f, 0.4f, Hash(x, y, period, 1153));
                float radius = local.sqrMagnitude * distortion;
                float halo = Mathf.Exp(-radius * 1.4f);
                float core = Mathf.Exp(-radius * 6);
                float strength = Mathf.Lerp(0.6f, 1, Hash(x, y, period, 1259));
                light += (halo * 0.55f + core * 0.45f) * strength;
            }
            return Mathf.Clamp01(light);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0x00ffffff) / 16777215f;
            }
        }

        static float Noise(Vector2 p, int period, int seed)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            float u = Smooth(0, 1, p.x - x), v = Smooth(0, 1, p.y - y);
            return Mathf.Lerp(Mathf.Lerp(Hash(x, y, period, seed), Hash(x + 1, y, period, seed), u),
                Mathf.Lerp(Hash(x, y + 1, period, seed), Hash(x + 1, y + 1, period, seed), u), v);
        }

        static void Distances(Vector2 p, int period, int seed, out float first, out float second)
        {
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            float a = 100, b = 100;
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                Vector2 point = new Vector2(x + 0.15f + Hash(x, y, period, seed) * 0.7f,
                    y + 0.15f + Hash(x, y, period, seed + 19) * 0.7f);
                float distance = (p - point).sqrMagnitude;
                if (distance < a) { b = a; a = distance; }
                else if (distance < b) b = distance;
            }
            first = Mathf.Sqrt(a);
            second = Mathf.Sqrt(b);
        }
    }
}
