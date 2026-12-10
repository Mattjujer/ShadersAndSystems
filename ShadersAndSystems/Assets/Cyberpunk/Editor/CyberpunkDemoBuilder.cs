using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    /// <summary>A self-contained, editable night-street diorama built from simple geometry.</summary>
    public static class CyberpunkDemoBuilder
    {
        public const string ScenePath = "Assets/Scenes/Cyberpunk.unity";
        const string Folder = "Assets/Cyberpunk/Demo";
        static Transform architecture, details, neon, city, effects;
        static Material concrete, dark, metal, trim, shutter, glass, asphalt, paint, cyan, pink, warm, white, windowBlue, windowWarm;
        static Material textCyan, textPink, textWarm, textWhite;
        static Font font;
        static int meshId;
        static readonly List<Renderer> merge = new List<Renderer>();
        static readonly List<Light> practicals = new List<Light>();
        static System.Random random;
        static float R(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        static Color C(float r, float g, float b) => new Color(r, g, b);

        [MenuItem("Tools/Cyberpunk/Create or rebuild demo scene", priority = 80)]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before creating the Cyberpunk scene.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the current scene before creating Cyberpunk. Existing scene edits have been preserved.");
            foreach (string sub in new[] { "", "/Materials", "/Meshes", "/Textures" }) Directory.CreateDirectory(Folder + sub);
            AssetDatabase.Refresh();
            meshId = 0; merge.Clear(); practicals.Clear(); random = new System.Random(2087);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            architecture = Group("01 / Architecture"); details = Group("02 / Street details"); neon = Group("03 / Neon and signage");
            city = Group("04 / Distant city"); effects = Group("05 / Atmosphere");
            CreateMaterials();
            ConfigureWorld();
            BuildStreet();
            BuildShop();
            BuildSides();
            BuildCity();
            BuildCables();
            BuildProps();
            var camera = BuildCamera();
            BuildLighting();
            BuildEffects();
            CombineGeometry();
            var reflection = new GameObject("Wet street / planar reflection").AddComponent<CyberpunkReflection>();
            reflection.source = camera;
            reflection.road = GameObject.Find("Wet asphalt").GetComponent<Renderer>();
            reflection.transform.position = Vector3.zero;
            var ambience = new GameObject("Cyberpunk / animated practical lights").AddComponent<CyberpunkAmbience>();
            ambience.flickeringLights = practicals.ToArray();
            NeonSignIntegration.InstallInScene();
            var profile = CreatePost();
            var volume = new GameObject("Night grade / bloom and tonemapping").AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 20; volume.sharedProfile = profile;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            SceneView.lastActiveSceneView?.AlignViewToObject(camera.transform);
            Selection.activeGameObject = camera.gameObject;
            Debug.Log("Cyberpunk created: " + ScenePath + ". Play: RMB + WASD/QE to explore, R resets the opening composition.");
        }

        static Transform Group(string name) => new GameObject(name).transform;
        static T Save<T>(T value, string path) where T : UnityEngine.Object
        {
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old)
            {
                // Update native GPU resources as well as serialized fields when rebuilding in the same editor session.
                if (old is Mesh oldMesh && value is Mesh newMesh)
                {
                    oldMesh.Clear(); oldMesh.indexFormat = newMesh.indexFormat;
                    oldMesh.CombineMeshes(new[] { new CombineInstance { mesh = newMesh, transform = Matrix4x4.identity } }, true, true);
                    oldMesh.bounds = newMesh.bounds; oldMesh.name = newMesh.name;
                }
                else if (old is Material oldMaterial && value is Material newMaterial)
                {
                    oldMaterial.shader = newMaterial.shader; oldMaterial.CopyPropertiesFromMaterial(newMaterial);
                }
                else EditorUtility.CopySerialized(value, old);
                UnityEngine.Object.DestroyImmediate(value); EditorUtility.SetDirty(old); return old;
            }
            AssetDatabase.CreateAsset(value, path); return value;
        }
        static Material Mat(string name, string shader, Color color)
        {
            var m = new Material(Shader.Find(shader)) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return Save(m, Folder + "/Materials/" + name + ".mat");
        }
        static Material Lit(string name, Color color, float metallic, float smoothness, Texture2D texture = null)
        {
            var m = Mat(name, "Universal Render Pipeline/Lit", color);
            m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothness);
            if (texture) { m.SetTexture("_BaseMap", texture); m.SetTextureScale("_BaseMap", new Vector2(2, 2)); }
            EditorUtility.SetDirty(m); return m;
        }
        static Material Glow(string name, Color color, float scan = 0)
        {
            var m = Mat(name, "ShadersAndSystems/Cyberpunk/Neon", color);
            m.SetFloat("_Scanlines", scan); m.SetFloat("_Flicker", 0.15f); EditorUtility.SetDirty(m); return m;
        }
        static Texture2D Texture(string name, int size, Func<int, int, Color> pixel, bool repeat = true)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) pixels[y * size + x] = pixel(x, y);
            t.SetPixels(pixels); t.Apply();
            string path = Folder + "/Textures/" + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void CreateMaterials()
        {
            var wallTexture = Texture("Concrete grain", 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.25f + Mathf.PerlinNoise(x * 0.6f, y * 0.6f) * 0.12f;
                float seam = (x % 128 < 2 || y % 64 < 2) ? 0.12f : 0;
                return Color.white * (0.65f + n - seam);
            });
            var shutterTex = Texture("Shutter ribs", 128, (x, y) => Color.white * (y % 8 < 2 ? 0.35f : 0.75f));
            concrete = Lit("Blue concrete", C(0.25f, 0.29f, 0.35f), 0.05f, 0.28f, wallTexture);
            dark = Lit("Charcoal panels", C(0.095f, 0.12f, 0.16f), 0.35f, 0.42f, wallTexture);
            metal = Lit("Weathered steel", C(0.23f, 0.29f, 0.33f), 0.75f, 0.6f);
            trim = Lit("Warm ceramic", C(0.30f, 0.24f, 0.23f), 0.12f, 0.42f, wallTexture);
            shutter = Lit("Roller shutter", C(0.15f, 0.19f, 0.23f), 0.65f, 0.55f, shutterTex);
            glass = Lit("Obsidian glass", C(0.018f, 0.04f, 0.055f), 0.6f, 0.9f);
            paint = Lit("Faded road markings", C(0.52f, 0.39f, 0.16f), 0, 0.55f);
            asphalt = Mat("Rain soaked asphalt", "ShadersAndSystems/Cyberpunk/Wet Road", C(0.055f, 0.065f, 0.085f));
            cyan = Glow("Electric cyan", C(0.10f, 7.5f, 10f));
            pink = Glow("Hot coral pink", C(9f, 0.08f, 1.5f));
            warm = Glow("Amber neon", C(8f, 2.3f, 0.16f));
            white = Glow("Pearl blue", C(1.7f, 2.5f, 3.0f));
            windowBlue = Glow("Distant cool windows", C(0.08f, 0.28f, 0.48f));
            windowWarm = Glow("Distant warm windows", C(0.55f, 0.25f, 0.09f));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            const string glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 /-:.+";
            font.RequestCharactersInTexture(glyphs, 96, FontStyle.Normal);
            var source = font.material.mainTexture;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(source, rt);
            var previous = RenderTexture.active; RenderTexture.active = rt;
            var atlas = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
            atlas.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); atlas.Apply();
            string atlasPath = Folder + "/Textures/Sign lettering.png";
            File.WriteAllBytes(atlasPath, atlas.EncodeToPNG()); RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);
            var atlasTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
            Material TextMat(string name, Material glow)
            {
                var m = new Material(glow) { name = name }; m.SetFloat("_Text", 1); m.SetTexture("_MainTex", atlasTexture);
                return Save(m, Folder + "/Materials/" + name + ".mat");
            }
            textCyan = TextMat("Lettering cyan", cyan); textPink = TextMat("Lettering pink", pink);
            textWarm = TextMat("Lettering amber", warm); textWhite = TextMat("Lettering pearl", white);
        }
        static GameObject Shape(string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, Transform parent, bool combine = true)
        {
            var go = GameObject.CreatePrimitive(primitive); go.name = name;
            go.transform.SetParent(parent); go.transform.position = position; go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (combine) merge.Add(go.GetComponent<Renderer>());
            return go;
        }
        static GameObject Box(string name, Vector3 p, Vector3 s, Material m, Transform parent = null, bool combine = true) =>
            Shape(name, PrimitiveType.Cube, p, s, m, parent ? parent : details, combine);
        static void Beam(string name, Vector3 a, Vector3 b, float radius, Material m, Transform parent = null)
        {
            var go = Shape(name, PrimitiveType.Cylinder, (a + b) * 0.5f, new Vector3(radius * 2, Vector3.Distance(a, b) * 0.5f, radius * 2), m, parent ? parent : details);
            go.transform.up = (b - a).normalized;
        }
        static void Frame(Vector3 center, float width, float height, Material m, float thickness = 0.035f)
        {
            Box("Neon frame top", center + Vector3.up * height * 0.5f, new Vector3(width, thickness, thickness), m, neon);
            Box("Neon frame bottom", center - Vector3.up * height * 0.5f, new Vector3(width, thickness, thickness), m, neon);
            foreach (int side in new[] { -1, 1 }) Box("Neon frame side", center + Vector3.right * side * width * 0.5f, new Vector3(thickness, height, thickness), m, neon);
        }
        static void Label(string words, Vector3 position, float height, Material material, float maxWidth = 100)
        {
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            float x = 0, y = 0;
            foreach (char ch in words)
            {
                if (ch == '\n') { x = 0; y -= 115; continue; }
                if (!font.GetCharacterInfo(ch, out var glyph, 96, FontStyle.Normal)) continue;
                int v = vertices.Count;
                vertices.Add(new Vector3(x + glyph.minX, y + glyph.minY, 0)); vertices.Add(new Vector3(x + glyph.maxX, y + glyph.minY, 0));
                vertices.Add(new Vector3(x + glyph.minX, y + glyph.maxY, 0)); vertices.Add(new Vector3(x + glyph.maxX, y + glyph.maxY, 0));
                uv.Add(glyph.uvBottomLeft); uv.Add(glyph.uvBottomRight); uv.Add(glyph.uvTopLeft); uv.Add(glyph.uvTopRight);
                triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 }); x += glyph.advance + 7;
            }
            var mesh = new Mesh { name = "Sign " + words.Replace('\n', ' ') };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            Vector3 center = mesh.bounds.center;
            float scale = Mathf.Min(height / Mathf.Max(1, mesh.bounds.size.y), maxWidth / Mathf.Max(1, mesh.bounds.size.x));
            for (int i = 0; i < vertices.Count; i++) vertices[i] = (vertices[i] - center) * scale;
            mesh.SetVertices(vertices); mesh.RecalculateBounds(); mesh.RecalculateNormals();
            mesh = Save(mesh, Folder + "/Meshes/Lettering " + meshId++ + ".asset");
            var go = new GameObject("Sign / " + words.Replace('\n', ' '), typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(neon); go.transform.position = position;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        static void ConfigureWorld()
        {
            var sky = Mat("Midnight city sky", "ShadersAndSystems/Cyberpunk/Night Sky", Color.white);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = C(0.19f, 0.24f, 0.38f);
            RenderSettings.ambientEquatorColor = C(0.13f, 0.17f, 0.25f);
            RenderSettings.ambientGroundColor = C(0.025f, 0.028f, 0.055f);
            RenderSettings.ambientIntensity = 0.75f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = C(0.07f, 0.065f, 0.14f); RenderSettings.fogDensity = 0.012f;
            RenderSettings.reflectionIntensity = 0.5f;
        }
        static void BuildStreet()
        {
            var road = Box("Wet asphalt", new Vector3(0, -0.12f, 24), new Vector3(42, 0.24f, 106), asphalt, architecture, false);
            road.layer = 4;
            foreach (int side in new[] { -1, 1 })
            {
                Box("Raised pavement", new Vector3(side * 7.7f, 0.12f, 10), new Vector3(3.2f, 0.24f, 53), concrete, architecture);
                Box("Curb", new Vector3(side * 6.15f, 0.13f, 10), new Vector3(0.18f, 0.27f, 53), metal);
                for (int z = -14; z < 36; z += 2)
                    Box("Pavement joints", new Vector3(side * 7.5f, 0.247f, z), new Vector3(2.6f, 0.008f, 0.025f), dark);
                for (int z = -10; z < 26; z += 6)
                    Box("Faded edge marking", new Vector3(side * 5.6f, 0.007f, z), new Vector3(0.09f, 0.012f, 3.4f), paint);
            }
            for (int z = 1; z < 21; z += 3)
                Box("Broken lane dash", new Vector3(0, 0.009f, z), new Vector3(0.1f, 0.012f, 1.15f), paint);
            // A few irregular painted fragments, rather than a perfectly clean road.
            for (int i = 0; i < 16; i++) Box("Road repair seam", new Vector3(R(-5, 5), 0.008f, R(-8, 29)), new Vector3(R(0.2f, 1.2f), 0.006f, 0.018f), dark);
        }
        static void BuildShop()
        {
            Box("After Hours / building", new Vector3(-1, 7, 28.5f), new Vector3(15, 14, 6), concrete, architecture);
            Box("Ground floor facade", new Vector3(-1, 2.8f, 25.37f), new Vector3(14.7f, 5.6f, 0.25f), dark, architecture);
            Box("Shop glazing", new Vector3(-1.6f, 2.2f, 25.18f), new Vector3(6.9f, 3.8f, 0.15f), glass);
            Box("Warm interior", new Vector3(-1.5f, 2.0f, 25.1f), new Vector3(5.8f, 2.85f, 0.04f), windowWarm);
            for (int i = 0; i < 5; i++) Box("Window mullion", new Vector3(-4.7f + i * 1.55f, 2.15f, 24.99f), new Vector3(0.12f, 3.9f, 0.13f), metal);
            Box("Window sill", new Vector3(-1.5f, 0.65f, 24.9f), new Vector3(7.6f, 0.3f, 0.35f), metal);
            // Interior silhouettes break up the luminous rectangle.
            for (int i = 0; i < 5; i++) Box("Bottles and stock", new Vector3(-4.2f + i * 1.1f, 1.45f, 24.96f), new Vector3(0.17f, R(0.2f, 0.55f), 0.08f), dark);
            Box("Counter silhouette", new Vector3(-1.4f, 1.05f, 24.85f), new Vector3(6.5f, 0.45f, 0.2f), dark);
            Box("Recessed service door", new Vector3(4.45f, 1.9f, 25.1f), new Vector3(2.2f, 3.8f, 0.18f), shutter);
            Frame(new Vector3(4.45f, 2.05f, 24.94f), 2.4f, 4.1f, cyan, 0.045f);
            Label("07", new Vector3(4.45f, 3.25f, 24.8f), 0.45f, textCyan);
            Box("Sign backing", new Vector3(-1.2f, 5.1f, 24.95f), new Vector3(10.5f, 1.65f, 0.32f), dark, neon);
            Frame(new Vector3(-1.2f, 5.1f, 24.75f), 10.2f, 1.4f, cyan);
            Label("AFTER HOURS", new Vector3(-1.2f, 5.12f, 24.68f), 0.78f, textCyan, 9.5f);
            Label("NOODLES / OPEN ALL NIGHT", new Vector3(-1.7f, 3.75f, 24.80f), 0.23f, textWarm, 6.4f);
            Box("Shop awning", new Vector3(-1.5f, 4.05f, 24.35f), new Vector3(8.5f, 0.18f, 1.9f), metal);
            Box("Awning neon lip", new Vector3(-1.5f, 3.94f, 23.4f), new Vector3(8.5f, 0.045f, 0.045f), pink, neon);
            for (int row = 0; row < 3; row++) for (int col = 0; col < 6; col++)
            {
                var p = new Vector3(-7 + col * 2.4f, 7.1f + row * 2.6f, 25.42f);
                Box("Upper window recess", p, new Vector3(1.4f, 1.75f, 0.15f), dark, architecture);
                if (R(0, 1) > 0.4f) Box("Upper apartment light", p + Vector3.back * 0.09f, new Vector3(1.15f, 1.4f, 0.03f), col % 3 == 0 ? windowWarm : windowBlue, architecture);
                Box("Upper window split", p + Vector3.back * 0.12f, new Vector3(0.065f, 1.7f, 0.07f), metal, architecture);
            }
            Box("Roof ledge", new Vector3(-1, 14.1f, 28), new Vector3(15.5f, 0.3f, 6.8f), metal, architecture);
            Box("Rooftop water tank", new Vector3(-5, 15.2f, 28), new Vector3(2.1f, 2, 2.1f), dark, architecture);
            Beam("Roof aerial", new Vector3(2.5f, 14, 29), new Vector3(2.5f, 18, 29), 0.035f, metal);
        }
        static void BuildSides()
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int block = 0; block < 4; block++)
                {
                    float z = -5 + block * 10.3f;
                    float h = side < 0 ? new[] { 14f, 19f, 15f, 23f }[block] : new[] { 17f, 13f, 24f, 20f }[block];
                    Box("Alley building", new Vector3(side * 10.8f, h * 0.5f, z), new Vector3(8, h, 10), block % 2 == 0 ? concrete : trim, architecture);
                    Box("Base cladding", new Vector3(side * 6.72f, 2.7f, z), new Vector3(0.25f, 5.4f, 9.8f), dark, architecture);
                    for (int row = 0; row < 4; row++)
                    {
                        float y = 6 + row * 2.8f;
                        if (y > h - 1) continue;
                        for (int col = 0; col < 4; col++)
                        {
                            float wz = z - 3.7f + col * 2.3f;
                            Box("Side window frame", new Vector3(side * 6.69f, y, wz), new Vector3(0.20f, 1.7f, 1.3f), metal, architecture);
                            Box("Side window", new Vector3(side * 6.56f, y, wz), new Vector3(0.035f, 1.45f, 1.08f), R(0, 1) > 0.43f ? (R(0, 1) > 0.65f ? windowWarm : windowBlue) : glass, architecture);
                            Box("Window central mullion", new Vector3(side * 6.52f, y, wz), new Vector3(0.045f, 1.5f, 0.065f), metal, architecture);
                            Box("Window crossbar", new Vector3(side * 6.52f, y - 0.25f, wz), new Vector3(0.045f, 0.055f, 1.1f), metal, architecture);
                        }
                        Box("Facade horizontal seam", new Vector3(side * 6.65f, y + 1.3f, z), new Vector3(0.22f, 0.09f, 9.7f), metal, architecture);
                    }
                    Box("Roof cornice", new Vector3(side * 10.8f, h, z), new Vector3(8.4f, 0.3f, 10.1f), dark, architecture);
                    Box("Service shutter", new Vector3(side * 6.53f, 1.9f, z), new Vector3(0.18f, 3.3f, 3.2f), shutter);
                    Beam("Drain pipe", new Vector3(side * 6.42f, 0.3f, z + 4.3f), new Vector3(side * 6.42f, h - 0.2f, z + 4.3f), 0.10f, metal);
                    for (int a = 0; a < 2; a++)
                    {
                        var p = new Vector3(side * 6.2f, 4.1f + a * 4, z + 2.6f);
                        Box("Air conditioning unit", p, new Vector3(0.8f, 0.8f, 1.3f), metal);
                        for (int vent = 0; vent < 5; vent++) Box("AC grille", p + new Vector3(-side * 0.42f, -0.25f + vent * 0.12f, 0), new Vector3(0.02f, 0.035f, 1.05f), dark);
                    }
                }
            }
            // Floating blade signs remain face-on enough to read from the main camera.
            Box("Pink blade sign", new Vector3(5.15f, 7.2f, 9), new Vector3(1.15f, 5.4f, 0.35f), dark, neon);
            Frame(new Vector3(5.15f, 7.2f, 8.79f), 1.02f, 5.15f, pink, 0.045f);
            Label("N\nO\nV\nA", new Vector3(5.15f, 7.2f, 8.72f), 4.45f, textPink, 0.7f);
            Beam("Blade sign bracket", new Vector3(5.15f, 9.6f, 9.15f), new Vector3(7.2f, 9.6f, 9.15f), 0.06f, metal);
            Box("Left blade sign", new Vector3(-5.7f, 5.5f, 3.5f), new Vector3(1.9f, 2.0f, 0.32f), dark, neon);
            Frame(new Vector3(-5.7f, 5.5f, 3.31f), 1.75f, 1.85f, warm, 0.035f);
            Label("24\nHRS", new Vector3(-5.7f, 5.5f, 3.27f), 1.35f, textWarm, 1.5f);
            Box("Clinic display", new Vector3(-5.95f, 8.1f, 15.5f), new Vector3(1.1f, 3.5f, 0.3f), dark, neon);
            Label("B\nI\nO", new Vector3(-5.95f, 8.1f, 15.3f), 2.8f, textCyan, 0.7f);
            Frame(new Vector3(-5.95f, 8.1f, 15.32f), 1, 3.3f, cyan);
            // Tiny side-store sign and lit vending machine.
            Box("Vending machine body", new Vector3(5.85f, 1.6f, 17.3f), new Vector3(1.15f, 2.75f, 0.9f), dark);
            Box("Vending illuminated face", new Vector3(5.85f, 1.78f, 16.82f), new Vector3(0.90f, 1.85f, 0.025f), windowBlue);
            for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++)
                Box("Vending product", new Vector3(5.58f + col * 0.26f, 1.2f + row * 0.46f, 16.78f), new Vector3(0.13f, 0.28f, 0.02f), col % 2 == 0 ? pink : warm, neon);
            Label("DRINK", new Vector3(5.85f, 2.97f, 16.74f), 0.15f, textWhite, 1);
        }
        static void BuildCity()
        {
            for (int i = 0; i < 32; i++)
            {
                float x = R(-65, 65), z = R(65, 125), w = R(4, 10), h = R(20, 46), depth = R(5, 12);
                Box("Distant tower", new Vector3(x, h * 0.5f, z), new Vector3(w, h, depth), i % 3 == 0 ? concrete : dark, city);
                Box("Tower crown", new Vector3(x, h, z), new Vector3(w * 0.65f, R(1, 4), depth * 0.75f), dark, city);
                for (float y = 3; y < h - 2; y += 2.3f)
                    for (float wx = -w * 0.4f; wx < w * 0.4f; wx += 1.25f)
                        if (R(0, 1) > 0.48f)
                            Box("City window", new Vector3(x + wx, y, z - depth * 0.5f - 0.025f), new Vector3(0.45f, R(0.5f, 0.95f), 0.035f), i % 4 == 0 ? windowWarm : windowBlue, city);
                if (i % 5 == 0)
                {
                    Box("Tower beacon", new Vector3(x, h + 2.5f, z), new Vector3(0.15f, 0.2f, 0.15f), pink, city);
                    Box("Architectural light strip", new Vector3(x - w * 0.45f, h * 0.65f, z - depth * 0.5f - 0.05f), new Vector3(0.06f, h * 0.6f, 0.06f), i % 2 == 0 ? cyan : pink, city);
                }
            }
            // One recognizable landmark, visible above the shop.
            Box("Helix tower", new Vector3(-5, 23, 90), new Vector3(7, 46, 8), dark, city);
            for (int j = 0; j < 8; j++) Box("Helix tower luminous floor", new Vector3(-5, 12 + j * 4.3f, 85.95f), new Vector3(6.8f, 0.08f, 0.08f), windowBlue, city);
            Beam("Helix mast", new Vector3(-5, 46, 90), new Vector3(-5, 53, 90), 0.08f, metal, city);
            Box("Helix beacon", new Vector3(-5, 53, 90), Vector3.one * 0.22f, pink, city);
            Box("Distant pedestrian bridge", new Vector3(0, 22, 44), new Vector3(29, 1.7f, 3.5f), dark, city);
            Box("Bridge light rail", new Vector3(0, 22.8f, 42.2f), new Vector3(28, 0.055f, 0.055f), windowBlue, city);
        }
        static void BuildCables()
        {
            for (int cable = 0; cable < 7; cable++)
            {
                float z = -1 + cable * 5.4f, height = 9 + cable % 3 * 1.6f;
                Vector3 previous = new Vector3(-7, height, z);
                for (int j = 1; j <= 16; j++)
                {
                    float t = j / 16f;
                    Vector3 next = new Vector3(Mathf.Lerp(-7, 7, t), height - Mathf.Sin(t * Mathf.PI) * 1.7f, z + Mathf.Sin(t * Mathf.PI) * 0.4f);
                    Beam("Sagging utility cable", previous, next, cable % 2 == 0 ? 0.022f : 0.035f, dark); previous = next;
                }
            }
            // Hanging warm bulbs at the end of the alley.
            for (int j = 0; j < 9; j++)
            {
                float t = (j + 0.5f) / 9;
                Vector3 p = new Vector3(Mathf.Lerp(-6, 6, t), 6.8f - Mathf.Sin(t * Mathf.PI), 22.8f);
                Beam("Bulb drop", p, p + Vector3.down * 0.3f, 0.012f, dark);
                Shape("Small warm bulb", PrimitiveType.Sphere, p + Vector3.down * 0.35f, Vector3.one * 0.11f, warm, neon);
            }
        }
        static void BuildProps()
        {
            foreach (int side in new[] { -1, 1 }) for (int j = 0; j < 5; j++)
            {
                float z = -5 + j * 6.2f;
                Beam("Bollard", new Vector3(side * 5.85f, 0.1f, z), new Vector3(side * 5.85f, 0.9f, z), 0.07f, metal);
                Beam("Bollard luminous collar", new Vector3(side * 5.85f, 0.75f, z), new Vector3(side * 5.85f, 0.82f, z), 0.073f, side < 0 ? cyan : warm, neon);
            }
            for (int j = 0; j < 4; j++)
            {
                var p = new Vector3(-5.3f + j % 2 * 0.7f, 0.25f + j / 2 * 0.54f, 20.4f);
                Box("Delivery crate", p, new Vector3(0.65f, 0.52f, 0.65f), trim);
                for (int k = 0; k < 3; k++) Box("Crate slat", p + new Vector3(0, -0.16f + k * 0.16f, -0.335f), new Vector3(0.59f, 0.035f, 0.02f), metal);
            }
            Box("Electrical cabinet", new Vector3(-6.1f, 1.0f, 10), new Vector3(0.75f, 1.5f, 1.2f), metal);
            Label("DANGER", new Vector3(-6.1f, 1.25f, 9.37f), 0.09f, textWarm, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(-4.6f + i * 0.7f, 0.42f, 23);
                Shape("Stool seat", PrimitiveType.Cylinder, p, new Vector3(0.45f, 0.07f, 0.45f), metal, details);
                Beam("Stool stem", p, p - Vector3.up * 0.4f, 0.035f, metal);
            }
            // Street drain under the steam outlet.
            Box("Storm drain", new Vector3(-4.9f, 0.015f, 7.5f), new Vector3(1.25f, 0.025f, 0.8f), metal);
            for (int j = 0; j < 10; j++) Box("Drain slot", new Vector3(-5.42f + j * 0.115f, 0.032f, 7.5f), new Vector3(0.04f, 0.012f, 0.67f), dark);
            // Small curbside discarded sheets.
            for (int i = 0; i < 11; i++)
            {
                var go = Box("Discarded paper", new Vector3(R(-5.7f, -4.6f), 0.02f, R(-1, 22)), new Vector3(0.17f, 0.008f, 0.24f), trim);
                go.transform.rotation = Quaternion.Euler(0, R(0, 360), 0);
            }
        }
        static Camera BuildCamera()
        {
            var camera = new GameObject("Main Camera / opening composition").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(1.7f, 2.35f, -13.0f);
            camera.transform.LookAt(new Vector3(-0.8f, 7.1f, 25));
            camera.fieldOfView = 58; camera.nearClipPlane = 0.15f; camera.farClipPlane = 210;
            camera.allowHDR = true; camera.clearFlags = CameraClearFlags.Skybox;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true; data.requiresDepthTexture = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.gameObject.AddComponent<AudioListener>(); camera.gameObject.AddComponent<CyberpunkCamera>();
            return camera;
        }
        static Light Lamp(string name, Vector3 p, Color color, float intensity, float range, Vector3? target = null, bool shadow = false)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(effects); lamp.transform.position = p;
            lamp.color = color; lamp.intensity = intensity * 7; lamp.range = range;
            lamp.type = target.HasValue ? LightType.Spot : LightType.Point;
            if (target.HasValue) { lamp.transform.LookAt(target.Value); lamp.spotAngle = 105; lamp.innerSpotAngle = 65; }
            lamp.shadows = shadow ? LightShadows.Soft : LightShadows.None;
            lamp.shadowBias = 0.03f; lamp.shadowNormalBias = 0.25f;
            lamp.GetUniversalAdditionalLightData().usePipelineSettings = true;
            practicals.Add(lamp); return lamp;
        }
        static void BuildLighting()
        {
            var moon = new GameObject("Moon / cool rim").AddComponent<Light>();
            moon.type = LightType.Directional; moon.color = C(0.42f, 0.59f, 1); moon.intensity = 0.55f;
            moon.transform.rotation = Quaternion.Euler(48, -28, 0); moon.shadows = LightShadows.Soft;
            RenderSettings.sun = moon;
            Lamp("After Hours / cyan facade wash", new Vector3(-1.1f, 5, 23.7f), C(0.04f, 0.85f, 1), 15, 16, new Vector3(-1, 1, 17), true);
            Lamp("After Hours / warm interior spill", new Vector3(-1.7f, 2.6f, 24.4f), C(1, 0.48f, 0.16f), 12, 13, new Vector3(-2, 0, 18), true);
            Lamp("NOVA / pink wash", new Vector3(5.5f, 6.4f, 8.3f), C(1, 0.035f, 0.22f), 13, 16, new Vector3(1, 0, 6), true);
            Lamp("24 HRS / amber wash", new Vector3(-5.4f, 4.9f, 2.8f), C(1, 0.42f, 0.08f), 9, 12, new Vector3(-3, 0, -1));
            Lamp("BIO / cyan wash", new Vector3(-5.6f, 6.5f, 15), C(0.03f, 0.8f, 1), 9, 14, new Vector3(-1, 0, 12));
            Lamp("Service entrance / blue", new Vector3(4.4f, 3, 24.1f), C(0.05f, 0.5f, 1), 5, 8);
            Lamp("Vending / soft light", new Vector3(5.7f, 1.8f, 16.5f), C(0.15f, 0.6f, 1), 2.5f, 5);
            Lamp("Left wall / cyan spill", new Vector3(-5.7f, 3.5f, 9), C(0.03f, 0.65f, 1), 6, 12);
            Lamp("Right wall / pink spill", new Vector3(5.7f, 4.3f, 7.5f), C(1, 0.02f, 0.19f), 6, 12);
            Lamp("Sky / soft alley fill", new Vector3(0, 7, 6), C(0.20f, 0.32f, 0.60f), 12, 32);
            Lamp("Foreground / cyan bounce", new Vector3(-4, 3.5f, -6), C(0.07f, 0.45f, 0.7f), 4, 12);
        }
        static void BuildEffects()
        {
            var noise = Texture("Vapor noise", 128, (x, y) => Color.white * (0.3f + Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.7f));
            Material Atmosphere(string name, Color color, float opacity)
            {
                color.a = opacity;
                var m = Mat(name, "ShadersAndSystems/Cyberpunk/Atmosphere", color);
                m.SetTexture("_MainTex", noise); EditorUtility.SetDirty(m); return m;
            }
            var steam = Atmosphere("Cyan steam", C(0.24f, 0.55f, 0.65f), 0.26f);
            var mist = Atmosphere("Lavender street mist", C(0.23f, 0.18f, 0.36f), 0.10f);
            var rain = Atmosphere("Fine rain", C(0.40f, 0.58f, 0.75f), 0.30f); rain.SetFloat("_Noise", 0);
            Particles("Steam / street drain", new Vector3(-4.9f, 0.13f, 7.5f), steam, 6, new Vector2(3, 5), new Vector2(1.2f, 2.1f), new Vector3(0.5f, 0.1f, 0.4f), new Vector3(0.22f, 0.65f, 0), false);
            Particles("Steam / kitchen outlet", new Vector3(5.7f, 0.5f, 22), steam, 3, new Vector2(3, 5), new Vector2(1.1f, 2), new Vector3(0.5f, 0.2f, 0.5f), new Vector3(-0.2f, 0.5f, 0), false);
            Particles("Low drifting mist", new Vector3(0, 0.45f, 17), mist, 2, new Vector2(7, 10), new Vector2(4, 6), new Vector3(9, 0.2f, 20), new Vector3(0.18f, 0.02f, 0), false);
            Particles("Rain / fine streaks", new Vector3(0, 10, 9), rain, 110, new Vector2(1.2f, 1.5f), new Vector2(0.015f, 0.028f), new Vector3(13, 12, 46), new Vector3(-0.45f, -11, 0.1f), true);
        }
        static void Particles(string name, Vector3 p, Material material, float rate, Vector2 lifetime, Vector2 size, Vector3 box, Vector3 velocity, bool streaks)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            system.transform.SetParent(effects); system.transform.position = p; system.gameObject.layer = 2;
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false; system.randomSeed = streaks ? 122u : 91u;
            var main = system.main;
            main.duration = 10; main.loop = true; main.prewarm = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); main.startSpeed = 0; main.maxParticles = streaks ? 450 : 100;
            main.startRotation = streaks ? 0 : new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = Color.white;
            var emission = system.emission; emission.rateOverTime = rate;
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = box;
            var vel = system.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = velocity.x; vel.y = velocity.y; vel.z = velocity.z;
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0.5f, 0.65f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            if (!streaks)
            {
                var growth = system.sizeOverLifetime; growth.enabled = true; growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.4f, 1, 1.8f));
                var noise = system.noise; noise.enabled = true; noise.strength = 0.16f; noise.frequency = 0.35f; noise.scrollSpeed = 0.15f;
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = streaks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.lengthScale = streaks ? 3.0f : 1; renderer.velocityScale = streaks ? 0.035f : 0;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            system.Simulate(8, true, true); system.Play();
        }
        static VolumeProfile CreatePost()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.name = "Cyberpunk Night";
            string path = Folder + "/Cyberpunk Night.asset";
            // Keep the profile and its component subassets stable across rebuilds.
            var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (old) { UnityEngine.Object.DestroyImmediate(profile); profile = old; }
            else AssetDatabase.CreateAsset(profile, path);
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var component)) { component = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(component, profile); }
                return component;
            }
            var bloom = Get<Bloom>(); bloom.intensity.Override(0.85f); bloom.threshold.Override(0.9f); bloom.scatter.Override(0.68f);
            var tone = Get<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var grade = Get<ColorAdjustments>(); grade.postExposure.Override(0.45f); grade.contrast.Override(6); grade.saturation.Override(5);
            var vignette = Get<Vignette>(); vignette.intensity.Override(0.24f); vignette.smoothness.Override(0.65f);
            var chromatic = Get<ChromaticAberration>(); chromatic.intensity.Override(0.025f);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile); return profile;
        }
        static void CombineGeometry()
        {
            var groups = merge.Where(r => r).GroupBy(r => (r.transform.parent, r.sharedMaterial)).ToArray();
            foreach (var group in groups)
            {
                var source = group.ToArray();
                if (source.Length < 2) continue;
                var instances = source.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = r.localToWorldMatrix }).ToArray();
                var mesh = new Mesh { name = group.Key.Item1.name + " / " + group.Key.Item2.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(instances, true, true); mesh.RecalculateBounds();
                mesh = Save(mesh, Folder + "/Meshes/Geometry " + meshId++ + ".asset");
                var go = new GameObject(group.Key.Item2.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(group.Key.Item1); go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = group.Key.Item2;
                foreach (var r in source) UnityEngine.Object.DestroyImmediate(r.gameObject);
            }
        }
    }
}
