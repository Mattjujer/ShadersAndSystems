using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShadersAndSystems.Water.Editor
{
    public static class WaterEditorTools
    {
        const string DemoFolder = "Assets/Water/Demo";
        const string ScenePath = "Assets/Scenes/WaterToon.unity";

        [MenuItem("Tools/Water/Create demo scene")]
        public static void CreateDemo()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildDemo();
        }

        // Also usable as a Unity -executeMethod entry point.
        public static void BuildDemo()
        {
            Directory.CreateDirectory(DemoFolder);
            AssetDatabase.Refresh();
            InstallFeature("Assets/Settings/PC_Renderer.asset");
            InstallFeature("Assets/Settings/Mobile_Renderer.asset");
            EnableWaterTextures("Assets/Settings/PC_RPAsset.asset");
            EnableWaterTextures("Assets/Settings/Mobile_RPAsset.asset");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sky = MaterialAsset("WaterSky", Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 1);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
            sky.SetColor("_GroundColor", new Color(0.32f, 0.34f, 0.36f));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.45f, 0.5f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.reflectionIntensity = 1;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.52f, 0.66f, 0.72f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.003f;

            var sun = new GameObject("Sun / water glints").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(22, 195, 0);
            sun.color = new Color(1, 0.91f, 0.76f);
            sun.intensity = 2.5f;
            sun.shadows = LightShadows.Soft;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 3.2f, -18);
            camera.transform.LookAt(new Vector3(0, 0.4f, 18));
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 300;
            camera.fieldOfView = 65;
            camera.allowHDR = true;
            camera.gameObject.AddComponent<AudioListener>();
            camera.gameObject.AddComponent<WaterDemoCamera>();
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.requiresDepthTexture = true;
            cameraData.requiresColorTexture = true;
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var waterMaterial = MaterialAsset("Water", Shader.Find("ShadersAndSystems/Water"));
            WaterPatternGenerator.Install();
            var water = new GameObject("Water / select to tune waves").AddComponent<WaterSurface>();
            water.material = waterMaterial;
            water.Rebuild();
            PrefabUtility.SaveAsPrefabAsset(water.gameObject, "Assets/Water/Demo/Water.prefab");

            var sand = LitMaterial("Sand", new Color(0.52f, 0.44f, 0.29f), 0.15f);
            var rock = LitMaterial("Rock", new Color(0.22f, 0.25f, 0.25f), 0.22f);
            var wood = LitMaterial("Wood", new Color(0.22f, 0.105f, 0.045f), 0.27f);
            var bottom = new GameObject("Seabed / shallow bank and deeper water");
            bottom.AddComponent<MeshFilter>().sharedMesh = CreateSeabed();
            bottom.AddComponent<MeshRenderer>().sharedMaterial = sand;

            var scenery = new GameObject("Shore rocks").transform;
            var random = new System.Random(37);
            for (int i = 0; i < 32; i++)
            {
                float x = 16 + (float)random.NextDouble() * 22;
                float z = 2 + (float)random.NextDouble() * 34;
                float scale = 1 + (float)random.NextDouble() * 3.2f;
                var stone = Primitive("Shore rock", PrimitiveType.Sphere, new Vector3(x, BottomHeight(x, z) + scale * 0.2f, z),
                    new Vector3(scale * 1.5f, scale, scale * 1.2f), rock, scenery);
                stone.transform.rotation = Quaternion.Euler(i * 17, i * 37, i * 13);
            }
            var pier = new GameObject("Timber pier").transform;
            for (int i = 0; i < 22; i++)
                Primitive("Deck plank", PrimitiveType.Cube, new Vector3(-7.5f, 1.05f, -8 + i * 0.6f),
                    new Vector3(3, 0.16f, 0.56f), wood, pier);
            for (int i = 0; i < 5; i++)
            for (int side = -1; side <= 1; side += 2)
                Primitive("Submerged piling", PrimitiveType.Cylinder, new Vector3(-7.5f + side * 1.2f, -1.6f, -7 + i * 2.7f),
                    new Vector3(0.26f, 3.4f, 0.26f), wood, pier);
            for (int i = 0; i < 8; i++)
                Primitive("Underwater rock", PrimitiveType.Sphere, new Vector3(-1 + i * 1.9f, -4.5f, -5 + i * 2.8f),
                    new Vector3(1.6f, 1.4f, 2), rock, scenery);

            // A baked probe reflects the shore and pier without a second scene render every frame.
            var probe = new GameObject("Baked water reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 1.4f, 4);
            probe.size = new Vector3(145, 65, 145);
            probe.resolution = 256;
            probe.mode = ReflectionProbeMode.Baked;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = ~(1 << 4);
            water.gameObject.layer = 4; // Unity's built-in Water layer; exclude it from the probe capture.
            PrefabUtility.SaveAsPrefabAsset(water.gameObject, "Assets/Water/Demo/Water.prefab");

            var volume = new GameObject("Water lighting").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DemoFolder + "/WaterLighting.asset");
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, DemoFolder + "/WaterLighting.asset");
                var bloom = profile.Add<Bloom>();
                bloom.intensity.Override(0.15f);
                bloom.threshold.Override(1.3f);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                var tone = profile.Add<Tonemapping>();
                tone.mode.Override(TonemappingMode.ACES);
                AssetDatabase.AddObjectToAsset(tone, profile);
            }
            volume.sharedProfile = profile;
            EditorSceneManager.SaveScene(scene, ScenePath);
            BakeEnvironment(probe);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // Keep the original sample scene available and make this demo the playable entry point.
            var buildScenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var entry in EditorBuildSettings.scenes)
                if (entry.path != ScenePath) buildScenes.Add(entry);
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = water.gameObject;
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 0, 5), Quaternion.Euler(18, 0, 0), 30);
            Debug.Log("Water demo ready: Assets/Scenes/WaterToon.unity. Play, then Tab to dive.");
            WaterToonDemoSetup.Apply();
        }

        [MenuItem("Tools/Water/Rebake environment reflections")]
        public static void RebakeEnvironment()
        {
            var probe = UnityEngine.Object.FindAnyObjectByType<ReflectionProbe>();
            if (!probe) throw new InvalidOperationException("Open the demo scene with its reflection probe first.");
            BakeEnvironment(probe);
            EditorSceneManager.MarkSceneDirty(probe.gameObject.scene);
            EditorSceneManager.SaveScene(probe.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static void BakeEnvironment(ReflectionProbe probe)
        {
            var sky = RenderSettings.skybox;
            var keywords = sky.shaderKeywords;
            float disk = sky.GetFloat("_SunDisk");
            try
            {
                // The sun is evaluated analytically by the water shader. Baking its disk as well
                // produced a second, low-resolution square highlight in the environment reflection.
                sky.SetFloat("_SunDisk", 0);
                sky.DisableKeyword("_SUNDISK_HIGH_QUALITY");
                sky.DisableKeyword("_SUNDISK_SIMPLE");
                sky.EnableKeyword("_SUNDISK_NONE");
                if (!Lightmapping.BakeReflectionProbe(probe, DemoFolder + "/WaterEnvironment.exr"))
                    throw new InvalidOperationException("Could not bake the water reflection probe.");
            }
            finally
            {
                sky.SetFloat("_SunDisk", disk);
                sky.shaderKeywords = keywords;
            }
        }

        static float BottomHeight(float x, float z)
        {
            float bank = 8.5f * Mathf.Exp(-((x - 27) * (x - 27) / 270 + (z - 20) * (z - 20) / 700));
            return -5.7f + bank + Mathf.Sin(x * 0.18f) * Mathf.Cos(z * 0.14f) * 0.25f;
        }

        static Mesh CreateSeabed()
        {
            const int cells = 80;
            var vertices = new Vector3[(cells + 1) * (cells + 1)];
            var indices = new int[cells * cells * 6];
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                float px = (x / (float)cells - 0.5f) * 160;
                float pz = (z / (float)cells - 0.5f) * 160;
                vertices[z * (cells + 1) + x] = new Vector3(px, BottomHeight(px, pz), pz);
            }
            int index = 0;
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z * (cells + 1) + x;
                indices[index++] = a; indices[index++] = a + cells + 1; indices[index++] = a + 1;
                indices[index++] = a + 1; indices[index++] = a + cells + 1; indices[index++] = a + cells + 2;
            }
            var mesh = new Mesh { name = "Seabed" };
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            string path = DemoFolder + "/Seabed.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static GameObject Primitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (type == PrimitiveType.Sphere || type == PrimitiveType.Cylinder)
                go.AddComponent<WaterFoamContact>().spherical = type == PrimitiveType.Sphere;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Material MaterialAsset(string name, Shader shader)
        {
            if (!shader) throw new InvalidOperationException("Missing shader for " + name);
            string path = DemoFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            return material;
        }

        static Material LitMaterial(string name, Color color, float smoothness)
        {
            var mat = MaterialAsset(name, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        static void InstallFeature(string path)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            foreach (var item in renderer.rendererFeatures)
                if (item is UnderwaterRendererFeature) return;
            var feature = ScriptableObject.CreateInstance<UnderwaterRendererFeature>();
            feature.name = "Underwater absorption";
            var serialized = new SerializedObject(feature);
            serialized.FindProperty("underwaterShader").objectReferenceValue = Shader.Find("Hidden/ShadersAndSystems/Underwater");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.AddObjectToAsset(feature, renderer);
            renderer.rendererFeatures.Add(feature);
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        static void EnableWaterTextures(string path)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            EditorUtility.SetDirty(pipeline);
        }

        [MenuItem("Tools/Water/Capture reflection views")]
        public static void CaptureReflections()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Capture reflections outside Play mode.");
            var camera = Camera.main;
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!camera || !water) throw new InvalidOperationException("Open the water demo first.");
            string directory = Path.GetFullPath("Logs/WaterValidation/Reflections");
            Directory.CreateDirectory(directory);
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float? previewTime = water.EditorPreviewTime;
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    foreach (float time in new[] { 3.25f, 5.25f })
                    {
                        water.EditorPreviewTime = time;
                        water.RefreshSurface();
                        string prefix = directory + "/" + QualitySettings.names[q] + "-" + time.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                        camera.transform.SetPositionAndRotation(new Vector3(0, 3.2f, -18), Quaternion.Euler(14, 0, 0));
                        Capture(camera, prefix + "-near.png");
                        camera.transform.SetPositionAndRotation(new Vector3(0, 9, -48), Quaternion.Euler(12, 0, 0));
                        Capture(camera, prefix + "-far.png");
                        camera.transform.SetPositionAndRotation(new Vector3(0, 0.55f, -18), Quaternion.Euler(2, 0, 0));
                        Capture(camera, prefix + "-grazing.png");
                    }
                }
                Debug.Log("Reflection views captured (near, far, grazing; two times; PC and Mobile): " + directory);
            }
            finally
            {
                water.EditorPreviewTime = previewTime;
                water.RefreshSurface();
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        [MenuItem("Tools/Water/Capture reflection motion")]
        public static void CaptureReflectionMotion()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Capture reflections outside Play mode.");
            var camera = Camera.main;
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!camera || !water) throw new InvalidOperationException("Open the water demo first.");
            string directory = Path.GetFullPath("Logs/WaterValidation/ReflectionMotion");
            Directory.CreateDirectory(directory);
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float? previewTime = water.EditorPreviewTime;
            try
            {
                camera.transform.SetPositionAndRotation(new Vector3(0, 3.2f, -18), Quaternion.Euler(14, 0, 0));
                for (int frame = 0; frame < 48; frame++)
                {
                    water.EditorPreviewTime = 3.25f + frame / 24f;
                    water.RefreshSurface();
                    Capture(camera, directory + "/frame-" + frame.ToString("D3") + ".png");
                }
                Debug.Log("Reflection motion captured: 48 frames at 24 fps. " + directory);
            }
            finally
            {
                water.EditorPreviewTime = previewTime;
                water.RefreshSurface();
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        [MenuItem("Tools/Water/Capture caustic motion")]
        public static void CaptureCausticMotion()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Capture caustics outside Play mode.");
            var camera = Camera.main;
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!camera || !water) throw new InvalidOperationException("Open the water demo first.");
            string directory = Path.GetFullPath("Logs/WaterValidation/CausticMotion");
            Directory.CreateDirectory(directory);
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float? previewTime = water.EditorPreviewTime;
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
                camera.transform.SetPositionAndRotation(new Vector3(0, -2.5f, -10), Quaternion.Euler(42, 15, 0));
                for (int frame = 0; frame < 48; frame++)
                {
                    water.EditorPreviewTime = 3.25f + frame / 24f;
                    water.RefreshSurface();
                    Capture(camera, directory + "/frame-" + frame.ToString("D3") + ".png");
                }
                Debug.Log("Caustic motion captured: 48 frames at 24 fps. " + directory);
            }
            finally
            {
                water.EditorPreviewTime = previewTime;
                water.RefreshSurface();
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        [MenuItem("Tools/Water/Capture shoreline wash")]
        public static void CaptureShoreline()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Capture shoreline outside Play mode.");
            var camera = Camera.main;
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!camera || !water || !water.material) throw new InvalidOperationException("Open the water demo first.");
            string directory = Path.GetFullPath("Logs/WaterValidation/Shoreline");
            Directory.CreateDirectory(directory);
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float? previewTime = water.EditorPreviewTime;
            float strength = water.material.GetFloat("_ShoreFoamStrength");
            int quality = QualitySettings.GetQualityLevel();
            string result = directory + "/result.txt";
            if (File.Exists(result)) File.Delete(result);
            try
            {
                camera.transform.position = new Vector3(11, 3.4f, 14);
                camera.transform.LookAt(new Vector3(17.2f, 0, 20));
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    foreach (float time in new[] { 3.25f, 5.25f, 7.25f, 9.25f })
                    {
                        water.EditorPreviewTime = time;
                        water.RefreshSurface();
                        string prefix = directory + "/" + QualitySettings.names[q] + "-" + time.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                        var wash = Capture(camera, prefix + "-wash.png");
                        water.material.SetFloat("_ShoreFoamStrength", 0);
                        var noWash = Capture(camera, prefix + "-disabled.png");
                        water.material.SetFloat("_ShoreFoamStrength", strength);
                        float difference = PixelDifference(wash, noWash);
                        File.AppendAllText(result, QualitySettings.names[q] + " t=" + time + " foam difference=" + difference + "\n");
                    }
                }
                // One complete primary wave cycle, with a fixed camera for motion review.
                for (int frame = 0; frame < 48; frame++)
                {
                    water.EditorPreviewTime = 3.25f + frame / 6f;
                    water.RefreshSurface();
                    Capture(camera, directory + "/frame-" + frame.ToString("D3") + ".png");
                }
                File.AppendAllText(result, "Captured 48 motion frames at 6 fps over one wave cycle.\n");
                Debug.Log("Shoreline wash captured in both profiles: " + directory);
            }
            finally
            {
                water.material.SetFloat("_ShoreFoamStrength", strength);
                water.EditorPreviewTime = previewTime;
                water.RefreshSurface();
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        [MenuItem("Tools/Water/Validate and capture demo")]
        public static void ValidateAndCapture()
        {
            string directory = Path.GetFullPath("Logs/WaterValidation");
            Directory.CreateDirectory(directory);
            string resultPath = directory + "/result.txt";
            if (File.Exists(resultPath)) File.Delete(resultPath);
            foreach (string name in new[] { "ShadersAndSystems/Water Toon", "Hidden/ShadersAndSystems/Underwater", "ShadersAndSystems/Toon Splash" })
            {
                var shader = Shader.Find(name);
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported shader: " + name);
                var testMaterial = new Material(shader);
                ShaderUtil.CompilePass(testMaterial, 0, true);
                UnityEngine.Object.DestroyImmediate(testMaterial);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new InvalidOperationException(name + ": " + message.message);
            }
            var camera = Camera.main;
            if (!camera) throw new InvalidOperationException("Open the water demo first.");
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!water || !water.material || !water.material.GetTexture("_WaterPattern"))
                throw new InvalidOperationException("Generate the shared caustics/foam pattern first.");
            float? previewTime = water.EditorPreviewTime;
            float causticsStrength = water.material.GetFloat("_CausticsStrength");
            float foamStrength = water.material.GetFloat("_FoamStrength");
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                water.EditorPreviewTime = 3.25f;
                water.RefreshSurface();
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    camera.transform.SetPositionAndRotation(new Vector3(0, 3.2f, -18), rotation);
                    Capture(camera, directory + "/" + QualitySettings.names[q] + "-above.png");
                    camera.transform.SetPositionAndRotation(new Vector3(0, -2.5f, -10), Quaternion.Euler(-8, 15, 0));
                    if (!WaterSurface.FindVolume(camera)) throw new InvalidOperationException("Underwater volume not detected.");
                    var submerged = Capture(camera, directory + "/" + QualitySettings.names[q] + "-below.png");
                    var rendererPath = q == 0 ? "Assets/Settings/Mobile_Renderer.asset" : "Assets/Settings/PC_Renderer.asset";
                    var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                    UnderwaterRendererFeature effect = null;
                    foreach (var feature in renderer.rendererFeatures)
                        if (feature is UnderwaterRendererFeature candidate) effect = candidate;
                    if (!effect) throw new InvalidOperationException("Missing underwater renderer feature.");
                    Color32[] withoutFog;
                    effect.SetActive(false);
                    try { withoutFog = Capture(camera, directory + "/" + QualitySettings.names[q] + "-below-no-effect.png"); }
                    finally { effect.SetActive(true); }
                    long difference = 0;
                    for (int pixel = 0; pixel < submerged.Length; pixel++)
                        difference += Math.Abs(submerged[pixel].r - withoutFog[pixel].r) +
                            Math.Abs(submerged[pixel].g - withoutFog[pixel].g) + Math.Abs(submerged[pixel].b - withoutFog[pixel].b);
                    if (difference < submerged.Length * 3L) throw new InvalidOperationException("Underwater absorption did not affect the image.");
                    camera.transform.SetPositionAndRotation(new Vector3(0, -2.5f, -10), Quaternion.Euler(-65, 15, 0));
                    Capture(camera, directory + "/" + QualitySettings.names[q] + "-looking-up.png");
                    camera.transform.SetPositionAndRotation(new Vector3(0, 0.02f, -10), Quaternion.Euler(0, 0, 0));
                    Capture(camera, directory + "/" + QualitySettings.names[q] + "-waterline.png");

                    camera.transform.SetPositionAndRotation(new Vector3(0, -2.5f, -10), Quaternion.Euler(42, 15, 0));
                    var caustics = Capture(camera, directory + "/" + QualitySettings.names[q] + "-caustics.png");
                    water.material.SetFloat("_CausticsStrength", 0);
                    var noCaustics = Capture(camera, directory + "/" + QualitySettings.names[q] + "-caustics-disabled.png");
                    water.material.SetFloat("_CausticsStrength", causticsStrength);
                    if (PixelDifference(caustics, noCaustics) < 0.15f)
                        throw new InvalidOperationException("Caustics did not illuminate submerged receivers in " + QualitySettings.names[q]);
                    water.EditorPreviewTime = 4.25f;
                    water.RefreshSurface();
                    var moved = Capture(camera, directory + "/" + QualitySettings.names[q] + "-caustics-later.png");
                    if (PixelDifference(caustics, moved) < 0.15f)
                        throw new InvalidOperationException("Caustics did not animate with wave time.");
                    water.EditorPreviewTime = 3.25f;
                    water.RefreshSurface();
                    camera.transform.position = new Vector3(-4, 2.8f, 1.3f);
                    camera.transform.LookAt(new Vector3(-6.3f, 0, 1.3f));
                    var foam = Capture(camera, directory + "/" + QualitySettings.names[q] + "-contact-foam.png");
                    water.material.SetFloat("_FoamStrength", 0);
                    var noFoam = Capture(camera, directory + "/" + QualitySettings.names[q] + "-contact-foam-disabled.png");
                    water.material.SetFloat("_FoamStrength", foamStrength);
                    if (PixelDifference(foam, noFoam) < 0.15f)
                        throw new InvalidOperationException("Contact foam was not visible around the pier objects.");

                    water.ClearRipples();
                    water.EditorPreviewTime = 3.85f;
                    float baseHeight = water.HeightAt(new Vector3(1.11f, 0, 0));
                    water.EditorPreviewTime = 3.25f;
                    water.EmitRipple(Vector3.zero, 0.12f);
                    water.EditorPreviewTime = 3.85f;
                    water.RefreshSurface();
                    if (water.ActiveRippleCount != 1 || Mathf.Abs(water.HeightAt(new Vector3(1.11f, 0, 0)) - baseHeight) < 0.005f)
                        throw new InvalidOperationException("Interaction ripple did not displace the sampled water height.");
                    camera.transform.position = new Vector3(0, 6, -8);
                    camera.transform.LookAt(new Vector3(0, 0, 2));
                    var ripple = Capture(camera, directory + "/" + QualitySettings.names[q] + "-interaction-ripple.png");
                    water.ClearRipples();
                    water.RefreshSurface();
                    var noRipple = Capture(camera, directory + "/" + QualitySettings.names[q] + "-interaction-disabled.png");
                    if (PixelDifference(ripple, noRipple) < 0.03f)
                        throw new InvalidOperationException("Interaction ripples/foam were not visible in " + QualitySettings.names[q]);
                    for (int i = 0; i < WaterSurface.MaxRipples + 8; i++) water.EmitRipple(Vector3.zero, 0.08f);
                    water.RefreshSurface();
                    if (water.ActiveRippleCount != WaterSurface.MaxRipples)
                        throw new InvalidOperationException("Ripple pool exceeded or failed its fixed capacity.");
                    water.EditorPreviewTime = 3.85f + water.rippleLifetime + 0.1f;
                    water.RefreshSurface();
                    if (water.ActiveRippleCount != 0) throw new InvalidOperationException("Old interaction ripples did not expire.");
                    water.ClearRipples();
                    water.EditorPreviewTime = 3.85f;
                    float armOffset = 0.6f + 0.85f * water.wakeSpread;
                    Vector3 leftArm = new Vector3(-armOffset, 0, 0), rightArm = new Vector3(armOffset, 0, 0);
                    float leftBase = water.HeightAt(leftArm), rightBase = water.HeightAt(rightArm);
                    float frontBase = water.HeightAt(new Vector3(0, 0, 2));
                    water.EditorPreviewTime = 3.25f;
                    water.EmitWake(new Vector3(0, 0, -0.4f), new Vector3(0, 0, 0.4f), Vector3.forward * 1.6f, 0.12f, 0.6f);
                    water.EditorPreviewTime = 3.85f;
                    float leftHeight = water.HeightAt(leftArm) - leftBase, rightHeight = water.HeightAt(rightArm) - rightBase;
                    if (leftHeight < 0.005f || Mathf.Abs(leftHeight - rightHeight) > 0.001f ||
                        Mathf.Abs(water.HeightAt(new Vector3(0, 0, 2)) - frontBase) > 0.001f)
                        throw new InvalidOperationException("Directional wake did not form two symmetric arms along its travelled segment.");
                    water.ClearRipples();
                    for (int i = 0; i < 8; i++)
                    {
                        water.EditorPreviewTime = 3.25f + i * 0.25f;
                        water.EmitWake(new Vector3(0, 0, -1 + i * 0.4f), new Vector3(0, 0, -0.6f + i * 0.4f),
                            Vector3.forward * 1.6f, 0.1f, 0.5f);
                    }
                    water.EditorPreviewTime = 5.35f;
                    water.RefreshSurface();
                    var vWake = Capture(camera, directory + "/" + QualitySettings.names[q] + "-V-wake.png");
                    water.ClearRipples();
                    water.RefreshSurface();
                    var noVWake = Capture(camera, directory + "/" + QualitySettings.names[q] + "-V-wake-disabled.png");
                    if (PixelDifference(vWake, noVWake) < 0.03f) throw new InvalidOperationException("Directional wake foam was not visible.");
                    water.EditorPreviewTime = 3.25f;
                    water.RefreshSurface();
                }
                foreach (string shaderName in new[] { "ShadersAndSystems/Water Toon", "Hidden/ShadersAndSystems/Underwater", "ShadersAndSystems/Toon Splash" })
                    foreach (var message in ShaderUtil.GetShaderMessages(Shader.Find(shaderName)))
                        if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            throw new InvalidOperationException(shaderName + ": " + message.message);
                File.WriteAllText(resultPath, "PASS: shaders compiled; above, below, looking up and waterline rendered in PC and Mobile.\n" +
                    "Caustics: visible on submerged receivers, verified against disabled baseline and animated wave time.\n" +
                    "Foam: visible around pier objects, verified against disabled baseline.\n" +
                    "Underwater absorption: verified against disabled baseline.\n");
                File.AppendAllText(resultPath, "Toon interactions: CPU displacement and visible GPU ripple/foam verified; pool capped at 24, old events expire.\n");
                File.AppendAllText(resultPath, "V wakes: two directional height arms verified, no displacement ahead of the segment; visible GPU foam verified in both profiles.\n");
                Debug.Log("Water validation passed. Captures: " + directory);
            }
            finally
            {
                water.material.SetFloat("_CausticsStrength", causticsStrength);
                water.material.SetFloat("_FoamStrength", foamStrength);
                water.ClearRipples();
                water.EditorPreviewTime = previewTime;
                water.RefreshSurface();
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        static float PixelDifference(Color32[] a, Color32[] b)
        {
            long total = 0;
            for (int i = 0; i < a.Length; i++)
                total += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            return total / (a.Length * 3f);
        }

        internal static Color32[] Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                var pixels = image.GetPixels32();
                UnityEngine.Object.DestroyImmediate(image);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
