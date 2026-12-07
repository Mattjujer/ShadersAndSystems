using System;
using System.Collections.Generic;
using System.IO;
using ShadersAndSystems.Sky;
using ShadersAndSystems.Water;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>Builds the StylizedLook diorama: island, water, toon sky and four example moods.</summary>
    public static class StylizedLookDemoBuilder
    {
        const string Folder = "Assets/StylizedLook/Demo";
        const string MeshFolder = Folder + "/Meshes";
        const string ProfileFolder = Folder + "/Profiles";
        const string MaterialFolder = Folder + "/Materials";
        public const string ScenePath = "Assets/Scenes/StylizedLook.unity";
        const string SkySource = "Assets/SkyToons/Demo/Sunny Sky.mat";
        const string WaterMaterial = "Assets/Water/Demo/Water.mat";

        static readonly string[] ProfileNames = { "01 Dia soleado", "02 Hora dorada", "03 Noche de luna", "04 Bosque con niebla" };

        [MenuItem("Tools/Stylized Look/Create demo scene", priority = 40)]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building the Stylized Look demo.");
            EditorSceneManager.SaveOpenScenes();
            foreach (var folder in new[] { Folder, MeshFolder, ProfileFolder, MaterialFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var profiles = EnsureProfiles();

            var sun = new GameObject("Sun / driven by the look profile").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetPositionAndRotation(new Vector3(-7, 8.5f, -31), Quaternion.Euler(10, 14, 0));
            camera.fieldOfView = 50; camera.nearClipPlane = 0.2f; camera.farClipPlane = 2500;
            camera.clearFlags = CameraClearFlags.Skybox; camera.allowHDR = true;
            camera.gameObject.AddComponent<AudioListener>();
            camera.gameObject.AddComponent<SkyDemoCamera>().speed = 10;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true; cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.requiresDepthTexture = true; cameraData.requiresColorTexture = true;

            var practical = BuildDiorama();

            var water = new GameObject("Water / toon water from the Water module").AddComponent<WaterSurface>();
            water.material = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterial);
            water.size = 170; water.resolution = 120; water.depth = 8;
            water.waveHeight = 0.12f; water.waveLength = 9; water.waveSpeed = 0.55f;
            if (!water.material) UnityEngine.Object.DestroyImmediate(water.gameObject);

            var controller = new GameObject("Stylized Look / select mood here").AddComponent<StylizedLookController>();
            controller.profiles = profiles; controller.sun = sun; controller.practicalLights = practical;
            controller.SetProfile(0, true);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var builds = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!builds.Exists(s => s.path == ScenePath)) builds.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = builds.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = controller.gameObject;
            SceneView.lastActiveSceneView?.AlignViewToObject(camera.transform);
            if (!Application.isBatchMode) StylizedLookWindow.Open();
            Debug.Log("StylizedLook demo created. Use Tools > Stylized Look > Look Manager, or Play and press 1-4.");
        }

        // ------------------------------------------------------------------ profiles

        /// <summary>Loads the demo profiles, creating any that are missing. Existing edits are kept.</summary>
        public static StylizedLookProfile[] EnsureProfiles()
        {
            Directory.CreateDirectory(ProfileFolder);
            Directory.CreateDirectory(Folder);
            var sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Look Sky.mat");
            if (!sky && AssetDatabase.LoadAssetAtPath<Material>(SkySource))
            {
                AssetDatabase.CopyAsset(SkySource, Folder + "/Look Sky.mat");
                sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Look Sky.mat");
            }
            var result = new StylizedLookProfile[ProfileNames.Length];
            for (int i = 0; i < ProfileNames.Length; i++)
            {
                string path = ProfileFolder + "/" + ProfileNames[i] + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<StylizedLookProfile>(path);
                if (!profile)
                {
                    profile = ScriptableObject.CreateInstance<StylizedLookProfile>();
                    Configure(profile, i);
                    profile.skyMaterial = sky;
                    AssetDatabase.CreateAsset(profile, path);
                }
                result[i] = profile;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        [MenuItem("Tools/Stylized Look/Reset demo profiles", priority = 41)]
        public static void ResetProfiles()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Restablecer perfiles demo",
                    "Los cuatro perfiles demo vuelven a sus valores originales. Los cambios hechos en ellos se pierden.", "Restablecer", "Cancelar"))
                return;
            var profiles = EnsureProfiles();
            for (int i = 0; i < profiles.Length; i++)
            {
                Undo.RecordObject(profiles[i], "Reset look profile");
                var sky = profiles[i].skyMaterial;
                Configure(profiles[i], i);
                profiles[i].skyMaterial = sky;
                EditorUtility.SetDirty(profiles[i]);
                profiles[i].NotifyChanged();
            }
            AssetDatabase.SaveAssets();
        }

        static Gradient ColorRamp(params (float time, Color color)[] keys)
        {
            var colors = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) colors[i] = new GradientColorKey(keys[i].color, keys[i].time);
            var g = new Gradient { mode = GradientMode.Blend };
            g.SetKeys(colors, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }

        static void Configure(StylizedLookProfile p, int index)
        {
            switch (index)
            {
                case 0:
                    p.displayName = "Dia soleado";
                    p.notes = "Luz clara de mediodia, tres bandas de sombra frias y contornos finos.";
                    p.sunColor = new Color(1, 0.95f, 0.84f); p.sunIntensity = 1.1f; p.sunElevation = 46; p.sunAzimuth = 38;
                    p.shadowRamp = StylizedLookProfile.Ramp((0.47f, 0), (0.5f, 0.5f), (0.63f, 0.5f), (0.66f, 1));
                    p.shadowColor = new Color(0.43f, 0.47f, 0.72f); p.castShadowStrength = 1;
                    p.ambientSky = new Color(0.42f, 0.55f, 0.75f); p.ambientEquator = new Color(0.4f, 0.46f, 0.5f);
                    p.ambientGround = new Color(0.32f, 0.27f, 0.2f); p.ambientIntensity = 0.45f;
                    p.rimColor = new Color(1, 0.97f, 0.88f); p.rimStrength = 0.35f; p.rimWidth = 0.3f; p.rimSoftness = 0.03f; p.rimOnLitSide = 0.8f;
                    p.specularColor = Color.white; p.specularStrength = 0.3f; p.specularSize = 0.14f; p.specularSoftness = 0.03f;
                    p.fogEnabled = true; p.fogNearColor = new Color(0.74f, 0.86f, 0.93f); p.fogFarFromHorizon = true;
                    p.fogStart = 35; p.fogEnd = 280; p.fogMaxOpacity = 0.8f; p.fogCurve = 1.3f; p.heightFogOpacity = 0;
                    p.heightFogColor = new Color(0.8f, 0.88f, 0.94f); p.heightFogBase = 0.5f; p.heightFogFalloff = 4; p.heightFogDistance = 30;
                    p.outlineColor = new Color(0.15f, 0.13f, 0.2f); p.outlineWidth = 1.6f; p.outlineUsesAlbedo = 0.6f;
                    p.outlineFadeStart = 30; p.outlineFadeEnd = 110;
                    Sky(p, new Color(0.14f, 0.43f, 0.83f), new Color(0.72f, 0.9f, 0.97f), new Color(0.4f, 0.6f, 0.64f),
                        new Color(1, 0.98f, 0.92f), new Color(0.48f, 0.63f, 0.81f), new Color(1, 0.91f, 0.72f), 1, 0.32f, new Vector2(2, 0.4f));
                    p.practicalLights = 0; p.practicalColor = new Color(1, 0.75f, 0.45f);
                    Post(p, 0, 8, 12, Color.white, 0.12f, 1.15f, 0.15f, new Color(0.1f, 0.1f, 0.2f));
                    break;
                case 1:
                    p.displayName = "Hora dorada";
                    p.notes = "Sol bajo a contraluz: banda calida en el terminador, sombras violetas y rim fuerte.";
                    p.sunColor = new Color(1, 0.74f, 0.48f); p.sunIntensity = 1.35f; p.sunElevation = 11; p.sunAzimuth = 158;
                    p.shadowRamp = ColorRamp((0.45f, Color.black), (0.49f, new Color(0.9f, 0.42f, 0.32f)),
                        (0.58f, new Color(0.95f, 0.55f, 0.38f)), (0.62f, Color.white));
                    p.shadowColor = new Color(0.42f, 0.3f, 0.58f); p.castShadowStrength = 1;
                    p.ambientSky = new Color(0.48f, 0.42f, 0.65f); p.ambientEquator = new Color(0.72f, 0.5f, 0.42f);
                    p.ambientGround = new Color(0.3f, 0.2f, 0.2f); p.ambientIntensity = 0.42f;
                    p.rimColor = new Color(1, 0.72f, 0.42f); p.rimStrength = 1.3f; p.rimWidth = 0.36f; p.rimSoftness = 0.03f; p.rimOnLitSide = 0;
                    p.specularColor = new Color(1, 0.85f, 0.6f); p.specularStrength = 0.4f; p.specularSize = 0.18f; p.specularSoftness = 0.03f;
                    p.fogEnabled = true; p.fogNearColor = new Color(0.98f, 0.68f, 0.5f); p.fogFarFromHorizon = true;
                    p.fogStart = 22; p.fogEnd = 220; p.fogMaxOpacity = 0.85f; p.fogCurve = 1.1f;
                    p.heightFogColor = new Color(1, 0.75f, 0.58f); p.heightFogBase = 0.4f; p.heightFogFalloff = 3; p.heightFogOpacity = 0.25f; p.heightFogDistance = 25;
                    p.outlineColor = new Color(0.22f, 0.1f, 0.14f); p.outlineWidth = 1.8f; p.outlineUsesAlbedo = 0.55f;
                    p.outlineFadeStart = 30; p.outlineFadeEnd = 110;
                    Sky(p, new Color(0.24f, 0.3f, 0.6f), new Color(1, 0.63f, 0.4f), new Color(0.56f, 0.4f, 0.42f),
                        new Color(1, 0.76f, 0.52f), new Color(0.56f, 0.4f, 0.62f), new Color(1, 0.72f, 0.42f), 1, 0.42f, new Vector2(1.4f, 0.3f));
                    p.practicalLights = 0.45f; p.practicalColor = new Color(1, 0.7f, 0.4f);
                    Post(p, 0, 10, 16, new Color(1, 0.94f, 0.86f), 0.35f, 1.05f, 0.22f, new Color(0.22f, 0.08f, 0.16f));
                    break;
                case 2:
                    p.displayName = "Noche de luna";
                    p.notes = "Luna fria lateral, faroles calidos encendidos y niebla azul profunda.";
                    p.sunColor = new Color(0.62f, 0.72f, 1); p.sunIntensity = 0.55f; p.sunElevation = 36; p.sunAzimuth = 118;
                    p.shadowRamp = StylizedLookProfile.Ramp((0.47f, 0), (0.53f, 1));
                    p.shadowColor = new Color(0.25f, 0.3f, 0.58f); p.castShadowStrength = 0.85f;
                    p.ambientSky = new Color(0.16f, 0.22f, 0.44f); p.ambientEquator = new Color(0.1f, 0.13f, 0.28f);
                    p.ambientGround = new Color(0.05f, 0.05f, 0.09f); p.ambientIntensity = 0.65f;
                    p.rimColor = new Color(0.62f, 0.75f, 1); p.rimStrength = 0.7f; p.rimWidth = 0.3f; p.rimSoftness = 0.03f; p.rimOnLitSide = 0.3f;
                    p.specularColor = new Color(0.75f, 0.85f, 1); p.specularStrength = 0.45f; p.specularSize = 0.1f; p.specularSoftness = 0.02f;
                    p.fogEnabled = true; p.fogNearColor = new Color(0.08f, 0.12f, 0.24f); p.fogFarFromHorizon = true;
                    p.fogStart = 14; p.fogEnd = 170; p.fogMaxOpacity = 0.9f; p.fogCurve = 1;
                    p.heightFogColor = new Color(0.16f, 0.22f, 0.38f); p.heightFogBase = 0.4f; p.heightFogFalloff = 3; p.heightFogOpacity = 0.35f; p.heightFogDistance = 20;
                    p.outlineColor = new Color(0.03f, 0.04f, 0.1f); p.outlineWidth = 1.4f; p.outlineUsesAlbedo = 0.4f;
                    p.outlineFadeStart = 25; p.outlineFadeEnd = 90;
                    Sky(p, new Color(0.03f, 0.05f, 0.14f), new Color(0.12f, 0.18f, 0.33f), new Color(0.06f, 0.08f, 0.15f),
                        new Color(0.42f, 0.5f, 0.68f), new Color(0.08f, 0.1f, 0.21f), new Color(0.86f, 0.91f, 1), 0.8f, 0.3f, new Vector2(0.8f, 0.2f));
                    p.practicalLights = 1.4f; p.practicalColor = new Color(1, 0.68f, 0.36f);
                    Post(p, 0.1f, 12, -8, new Color(0.86f, 0.9f, 1), 0.7f, 1, 0.32f, new Color(0.02f, 0.02f, 0.08f));
                    break;
                default:
                    p.displayName = "Bosque con niebla";
                    p.notes = "Luz difusa y suave, niebla baja sobre el agua, paleta desaturada y contornos de color.";
                    p.sunColor = new Color(0.92f, 0.95f, 0.92f); p.sunIntensity = 0.95f; p.sunElevation = 58; p.sunAzimuth = 70;
                    p.shadowRamp = StylizedLookProfile.Ramp((0.32f, 0), (0.72f, 1));
                    p.shadowColor = new Color(0.58f, 0.66f, 0.7f); p.castShadowStrength = 0.5f;
                    p.ambientSky = new Color(0.6f, 0.68f, 0.72f); p.ambientEquator = new Color(0.55f, 0.6f, 0.58f);
                    p.ambientGround = new Color(0.34f, 0.36f, 0.3f); p.ambientIntensity = 0.6f;
                    p.rimColor = new Color(0.9f, 0.96f, 0.94f); p.rimStrength = 0.25f; p.rimWidth = 0.25f; p.rimSoftness = 0.1f; p.rimOnLitSide = 0.5f;
                    p.specularColor = Color.white; p.specularStrength = 0.1f; p.specularSize = 0.2f; p.specularSoftness = 0.08f;
                    p.fogEnabled = true; p.fogNearColor = new Color(0.78f, 0.84f, 0.84f); p.fogFarFromHorizon = true;
                    p.fogStart = 9; p.fogEnd = 120; p.fogMaxOpacity = 0.92f; p.fogCurve = 0.9f;
                    p.heightFogColor = new Color(0.86f, 0.9f, 0.9f); p.heightFogBase = 0.6f; p.heightFogFalloff = 4.5f; p.heightFogOpacity = 0.55f; p.heightFogDistance = 18;
                    p.outlineColor = new Color(0.3f, 0.34f, 0.34f); p.outlineWidth = 1.1f; p.outlineUsesAlbedo = 0.85f;
                    p.outlineFadeStart = 15; p.outlineFadeEnd = 70;
                    Sky(p, new Color(0.56f, 0.66f, 0.73f), new Color(0.83f, 0.88f, 0.87f), new Color(0.72f, 0.77f, 0.76f),
                        new Color(0.93f, 0.95f, 0.96f), new Color(0.62f, 0.69f, 0.75f), new Color(1, 0.98f, 0.92f), 0.2f, 0.8f, new Vector2(1, 0.6f));
                    p.practicalLights = 0.3f; p.practicalColor = new Color(1, 0.82f, 0.55f);
                    Post(p, 0.05f, -12, -18, new Color(0.96f, 1, 0.98f), 0.1f, 1.2f, 0.1f, new Color(0.2f, 0.24f, 0.24f));
                    break;
            }
        }

        static void Sky(StylizedLookProfile p, Color zenith, Color horizon, Color ground, Color light, Color shadow, Color disc,
            float visibility, float coverage, Vector2 wind)
        {
            p.skyZenith = zenith; p.skyHorizon = horizon; p.skyGround = ground; p.cloudLight = light; p.cloudShadow = shadow;
            p.sunDiscColor = disc; p.sunDiscVisibility = visibility; p.cloudCoverage = coverage; p.cloudAmount = 1; p.wind = wind;
        }

        static void Post(StylizedLookProfile p, float exposure, float contrast, float saturation, Color filter,
            float bloom, float threshold, float vignette, Color vignetteColor)
        {
            p.postExposure = exposure; p.contrast = contrast; p.saturation = saturation; p.colorFilter = filter;
            p.bloomIntensity = bloom; p.bloomThreshold = threshold; p.vignette = vignette; p.vignetteColor = vignetteColor;
        }

        // ------------------------------------------------------------------ diorama

        static Material Mat(string name, Color color, Action<Material> setup = null)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find(StylizedLookTools.ShaderName)) { name = name, enableInstancing = true };
                material.SetColor("_BaseColor", color);
                setup?.Invoke(material);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static Light[] BuildDiorama()
        {
            var ground = Mat("Ground", Color.white, m => { m.SetFloat("_VertexColorStrength", 1); m.SetFloat("_OutlineWidth", 0); m.SetFloat("_SpecMultiplier", 0); m.SetFloat("_RimMultiplier", 0.4f); });
            var foliage = Mat("Foliage", new Color(0.36f, 0.66f, 0.34f), m => { m.SetFloat("_SpecMultiplier", 0); m.SetFloat("_RimMultiplier", 1.2f); m.SetFloat("_RampOffset", 0.04f); });
            var foliageWarm = Mat("Foliage warm", new Color(0.62f, 0.72f, 0.3f), m => { m.SetFloat("_SpecMultiplier", 0); m.SetFloat("_RimMultiplier", 1.2f); m.SetFloat("_RampOffset", 0.04f); });
            var trunk = Mat("Trunk", new Color(0.5f, 0.34f, 0.24f), m => m.SetFloat("_SpecMultiplier", 0));
            var rock = Mat("Rock", new Color(0.62f, 0.62f, 0.66f), m => { m.SetFloat("_OutlineNormals", 1); m.SetFloat("_SpecMultiplier", 0.3f); });
            var wall = Mat("House wall", new Color(0.95f, 0.9f, 0.8f), m => m.SetFloat("_OutlineNormals", 1));
            var roof = Mat("House roof", new Color(0.82f, 0.32f, 0.26f), m => m.SetFloat("_OutlineNormals", 1));
            var wood = Mat("Wood", new Color(0.56f, 0.4f, 0.28f), m => { m.SetFloat("_OutlineNormals", 1); m.SetFloat("_SpecMultiplier", 0); });
            var glow = Mat("Lantern glow", new Color(1, 0.9f, 0.7f), m =>
            {
                m.SetColor("_EmissionColor", new Color(1, 0.75f, 0.42f) * 2.2f); m.SetFloat("_EmissionPractical", 1);
                m.SetFloat("_OutlineNormals", 1);
            });
            var refWhite = Mat("Reference white", new Color(0.92f, 0.92f, 0.92f));
            var refSkin = Mat("Reference skin", new Color(0.96f, 0.76f, 0.62f), m => m.SetColor("_ShadowTint", new Color(1.15f, 0.85f, 0.85f)));
            var refRed = Mat("Reference red", new Color(0.86f, 0.24f, 0.22f), m => m.SetFloat("_SpecMultiplier", 1.5f));
            var refBlue = Mat("Reference blue", new Color(0.22f, 0.45f, 0.86f));

            var root = new GameObject("Diorama").transform;
            Place("Island", IslandMesh(), ground, root, Vector3.zero, Quaternion.identity, Vector3.one, false);

            var cube = SmoothedCopy("Cube", PrimitiveType.Cube);
            var cylinder = SmoothedCopy("Cylinder", PrimitiveType.Cylinder);
            var sphere = SmoothedCopy("Sphere", PrimitiveType.Sphere);

            // House on the hill: walls, pitched roof, door, chimney and warm windows.
            var house = new GameObject("House").transform; house.SetParent(root);
            house.SetPositionAndRotation(new Vector3(7, Height(7, 9) - 0.3f, 9), Quaternion.Euler(0, -18, 0));
            Place("Walls", cube, wall, house, new Vector3(0, 1.6f, 0), Quaternion.identity, new Vector3(5, 3.2f, 4));
            Place("Roof left", cube, roof, house, new Vector3(-1.3f, 3.85f, 0), Quaternion.Euler(0, 0, 38), new Vector3(3.6f, 0.3f, 4.8f));
            Place("Roof right", cube, roof, house, new Vector3(1.3f, 3.85f, 0), Quaternion.Euler(0, 0, -38), new Vector3(3.6f, 0.3f, 4.8f));
            Place("Gable front", cube, wall, house, new Vector3(0, 3.55f, -1.9f), Quaternion.Euler(0, 0, 45), new Vector3(2.1f, 2.1f, 0.2f));
            Place("Gable back", cube, wall, house, new Vector3(0, 3.55f, 1.9f), Quaternion.Euler(0, 0, 45), new Vector3(2.1f, 2.1f, 0.2f));
            Place("Chimney", cube, wood, house, new Vector3(1.6f, 4.6f, 1), Quaternion.identity, new Vector3(0.6f, 1.6f, 0.6f));
            Place("Door", cube, wood, house, new Vector3(0, 0.95f, -2.02f), Quaternion.identity, new Vector3(1, 1.9f, 0.1f));
            Place("Window left", cube, glow, house, new Vector3(-1.6f, 1.9f, -2.02f), Quaternion.identity, new Vector3(0.8f, 0.8f, 0.08f));
            Place("Window right", cube, glow, house, new Vector3(1.6f, 1.9f, -2.02f), Quaternion.identity, new Vector3(0.8f, 0.8f, 0.08f));

            // Dock into the water.
            var dock = new GameObject("Dock").transform; dock.SetParent(root);
            dock.SetPositionAndRotation(new Vector3(-6, 0.45f, -17), Quaternion.Euler(0, 12, 0));
            for (int i = 0; i < 7; i++)
                Place("Plank " + i, cube, wood, dock, new Vector3(0, 0, -i * 0.9f), Quaternion.Euler(0, (i % 3 - 1) * 1.5f, 0), new Vector3(2.2f, 0.16f, 0.8f));
            for (int i = 0; i < 4; i++)
                Place("Post " + i, cylinder, wood, dock, new Vector3(i % 2 == 0 ? -1.05f : 1.05f, -0.6f, -(i / 2) * 5.2f - 0.2f), Quaternion.identity, new Vector3(0.28f, 1.1f, 0.28f));

            // Lanterns along the path; their lights belong to the profile ("practical lights").
            var lights = new List<Light>();
            Vector3[] lanterns = { new Vector3(-4.2f, 0, -11), new Vector3(-0.5f, 0, -3.5f), new Vector3(3.4f, 0, 3.5f) };
            foreach (var p in lanterns)
            {
                var lantern = new GameObject("Lantern").transform; lantern.SetParent(root);
                lantern.position = new Vector3(p.x, Height(p.x, p.z), p.z);
                Place("Pole", cylinder, wood, lantern, new Vector3(0, 1.1f, 0), Quaternion.identity, new Vector3(0.14f, 1.1f, 0.14f));
                Place("Lamp", cube, glow, lantern, new Vector3(0, 2.35f, 0), Quaternion.Euler(0, 45, 0), new Vector3(0.42f, 0.5f, 0.42f));
                var light = new GameObject("Practical light").AddComponent<Light>();
                light.transform.SetParent(lantern, false); light.transform.localPosition = new Vector3(0, 2.3f, 0);
                light.type = LightType.Point; light.range = 7; light.shadows = LightShadows.None;
                light.gameObject.AddComponent<UniversalAdditionalLightData>();
                lights.Add(light);
            }

            // Trees: spherical foliage normals turn clusters of blobs into one soft, readable shape.
            Mesh treeA = TreeMesh("Tree round", 3, 11), treeB = TreeMesh("Tree tall", 4, 23);
            var trunkMesh = TrunkMesh();
            var random = new System.Random(7);
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 26; attempt++)
            {
                float x = (float)random.NextDouble() * 56 - 28, z = (float)random.NextDouble() * 50 - 18;
                float h = Height(x, z);
                if (h < 1.1f || Vector2.Distance(new Vector2(x, z), new Vector2(7, 9)) < 6.5f || PathDistance(x, z) < 2.2f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-11, -12)) < 6) continue;
                var tree = new GameObject("Tree").transform; tree.SetParent(root);
                float scale = 0.75f + (float)random.NextDouble() * 0.6f;
                tree.SetPositionAndRotation(new Vector3(x, h - 0.1f, z), Quaternion.Euler(0, (float)random.NextDouble() * 360, 0));
                tree.localScale = Vector3.one * scale;
                Place("Trunk", trunkMesh, trunk, tree, Vector3.zero, Quaternion.identity, Vector3.one);
                bool tall = random.NextDouble() > 0.5;
                Place("Foliage", tall ? treeB : treeA, random.NextDouble() > 0.35 ? foliage : foliageWarm, tree,
                    new Vector3(0, tall ? 3.6f : 3, 0), Quaternion.identity, Vector3.one);
                placed++;
            }

            // Faceted rocks keep hard shading but use smoothed UV3 normals for an unbroken outline.
            var rocks = new[] { RockMesh("Rock A", 3), RockMesh("Rock B", 17) };
            Vector4[] rockSpots =
            {
                new Vector4(-14, 0, -6, 1.8f), new Vector4(-12.5f, 0, -4, 1), new Vector4(16, 0, -4, 2.2f), new Vector4(14, 0, -9, 1.2f),
                new Vector4(-3, 0, -21, 1.4f), new Vector4(1, 0, 13, 1.1f), new Vector4(-9, 0, 9, 1.6f), new Vector4(19, 0, 8, 1.4f)
            };
            for (int i = 0; i < rockSpots.Length; i++)
            {
                var s = rockSpots[i];
                Place("Rock", rocks[i % 2], rock, root, new Vector3(s.x, Height(s.x, s.z) - 0.2f * s.w, s.z),
                    Quaternion.Euler(0, i * 47, 0), new Vector3(s.w * 1.3f, s.w, s.w * 1.1f));
            }

            // Lookdev reference spheres: the same four balls under every mood.
            var reference = new GameObject("Look reference spheres").transform; reference.SetParent(root);
            reference.position = new Vector3(-9.5f, Height(-9.5f, -12), -12);
            Material[] refs = { refWhite, refSkin, refRed, refBlue };
            for (int i = 0; i < refs.Length; i++)
            {
                Place("Pedestal", cylinder, wood, reference, new Vector3(i * 1.6f - 2.4f, 0.25f, 0), Quaternion.identity, new Vector3(0.9f, 0.25f, 0.9f));
                Place(refs[i].name, sphere, refs[i], reference, new Vector3(i * 1.6f - 2.4f, 1.05f, 0), Quaternion.identity, Vector3.one * 1.1f);
            }
            return lights.ToArray();
        }

        static GameObject Place(string name, Mesh mesh, Material material, Transform parent, Vector3 localPosition, Quaternion localRotation, Vector3 scale, bool isStatic = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition; go.transform.localRotation = localRotation; go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.isStatic = isStatic;
            return go;
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Island ground height; other demo builders use it to place props.</summary>
        public static float Height(float x, float z)
        {
            float r = new Vector2(x - 1, z * 0.85f - 1).magnitude;
            float edge = 30 + 3.5f * Mathf.Sin(Mathf.Atan2(z, x) * 3 + 0.6f) + 2 * Mathf.Sin(Mathf.Atan2(z, x) * 7);
            float island = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge + 4, edge - 9, r));
            float hills = 1.6f + 0.9f * Mathf.Sin(x * 0.17f) * Mathf.Cos(z * 0.13f)
                + 3.2f * Mathf.Exp(-((x - 7) * (x - 7) + (z - 11) * (z - 11)) / 90f)
                + 2.4f * Mathf.Exp(-((x + 12) * (x + 12) + (z - 14) * (z - 14)) / 60f);
            float h = Mathf.Lerp(-3.5f, hills, island);
            // Flatten the path so it reads as a trodden trail.
            float path = Mathf.Clamp01(1 - PathDistance(x, z) / 2.2f);
            return Mathf.Lerp(h, Mathf.Max(h - 0.25f, 0.6f), path * island);
        }

        static readonly Vector2[] Path = { new Vector2(-6, -16), new Vector2(-4.2f, -10), new Vector2(-0.5f, -3), new Vector2(3.6f, 3), new Vector2(6, 6.5f) };

        static float PathDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < Path.Length - 1; i++)
            {
                Vector2 a = Path[i], b = Path[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        static Mesh IslandMesh()
        {
            const int n = 110; const float size = 84;
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                float px = (x / (float)n - 0.5f) * size, pz = (z / (float)n - 0.5f) * size;
                float h = Height(px, pz);
                vertices.Add(new Vector3(px, h, pz));
                float noise = Mathf.PerlinNoise(px * 0.11f + 3, pz * 0.11f + 7);
                Color grass = Color.Lerp(new Color(0.24f, 0.5f, 0.24f), new Color(0.42f, 0.6f, 0.24f), noise);
                Color color = grass;
                color = Color.Lerp(color, new Color(0.74f, 0.62f, 0.44f), Mathf.Clamp01(1 - PathDistance(px, pz) / 1.6f) * (h > 0.4f ? 1 : 0));
                color = Color.Lerp(color, new Color(0.94f, 0.84f, 0.62f), Mathf.InverseLerp(0.9f, 0.45f, h));
                color = Color.Lerp(color, new Color(0.55f, 0.62f, 0.58f), Mathf.InverseLerp(-0.6f, -2.5f, h));
                colors.Add(color.linear); // vertex colors are read as linear data in the shader
            }
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * (n + 1) + x;
                triangles.AddRange(new[] { i, i + n + 1, i + 1, i + 1, i + n + 1, i + n + 2 });
            }
            var mesh = new Mesh { name = "Island", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return Save(mesh);
        }

        static Mesh TreeMesh(string name, int blobs, int seed)
        {
            var random = new System.Random(seed);
            var ico = Icosphere(2);
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            var centers = new List<(Vector3 center, float radius)>();
            for (int b = 0; b < blobs; b++)
            {
                float angle = b * Mathf.PI * 2 / blobs + (float)random.NextDouble();
                float up = b == 0 ? 0.8f : (float)random.NextDouble() * 1.6f - 0.2f;
                float spread = b == 0 ? 0 : 0.95f + (float)random.NextDouble() * 0.4f;
                float radius = b == 0 ? 1.7f : 1.1f + (float)random.NextDouble() * 0.45f;
                centers.Add((new Vector3(Mathf.Cos(angle) * spread, up, Mathf.Sin(angle) * spread), radius));
            }
            Vector3 canopy = Vector3.zero; foreach (var c in centers) canopy += c.center; canopy /= centers.Count;
            canopy.y -= 0.3f;
            foreach (var (center, radius) in centers)
            {
                int start = vertices.Count;
                foreach (var v in ico.vertices)
                {
                    float wobble = 1 + 0.12f * (Mathf.PerlinNoise(v.x * 2.1f + center.x + seed, v.z * 2.1f + v.y) - 0.5f);
                    var p = center + v * radius * wobble;
                    vertices.Add(p);
                    // Blend the blob's own normal towards the canopy direction: one shape, soft lumps.
                    normals.Add(Vector3.Lerp(v, (p - canopy).normalized, 0.75f).normalized);
                }
                foreach (var t in ico.triangles) triangles.Add(start + t);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            mesh.SetUVs(3, normals.ConvertAll(n => new Vector4(n.x, n.y, n.z, 1)));
            return Save(mesh);
        }

        static Mesh TrunkMesh()
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            const int sides = 7; float[] heights = { 0, 1.6f, 3.2f }; float[] radii = { 0.32f, 0.22f, 0.15f };
            for (int ring = 0; ring < heights.Length; ring++)
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2 / sides;
                    vertices.Add(new Vector3(Mathf.Cos(a) * radii[ring] + (ring == 2 ? 0.08f : 0), heights[ring], Mathf.Sin(a) * radii[ring]));
                }
            for (int ring = 0; ring < heights.Length - 1; ring++)
                for (int s = 0; s < sides; s++)
                {
                    int a = ring * sides + s, b = ring * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            var mesh = new Mesh { name = "Trunk" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return Save(mesh);
        }

        static Mesh RockMesh(string name, int seed)
        {
            var ico = Icosphere(1);
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            var displaced = new Vector3[ico.vertices.Count];
            for (int i = 0; i < displaced.Length; i++)
            {
                var v = ico.vertices[i];
                float n = Mathf.PerlinNoise(v.x * 1.7f + seed, v.z * 1.7f + v.y * 1.3f);
                var p = v * (0.8f + n * 0.4f);
                if (p.y < -0.2f) p.y = -0.2f + (p.y + 0.2f) * 0.3f; // flattened base sits on the ground
                displaced[i] = p;
            }
            // Split vertices per face: faceted shading. BakeSmoothNormals restores a closed hull for the outline.
            foreach (var t in ico.triangles) { triangles.Add(vertices.Count); vertices.Add(displaced[t]); }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            StylizedLookTools.BakeSmoothNormals(mesh);
            return Save(mesh);
        }

        static Mesh SmoothedCopy(string name, PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = UnityEngine.Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.DestroyImmediate(temp);
            mesh.name = name + " (outline)";
            StylizedLookTools.BakeSmoothNormals(mesh);
            return Save(mesh);
        }

        static (List<Vector3> vertices, List<int> triangles) Icosphere(int subdivisions)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var vertices = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
                new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)
            };
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;
            var triangles = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int index)) return index;
                    vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
                    return cache[key] = vertices.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                triangles = next;
            }
            return (vertices, triangles);
        }

        static Mesh Save(Mesh mesh)
        {
            Directory.CreateDirectory(MeshFolder);
            string path = MeshFolder + "/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
