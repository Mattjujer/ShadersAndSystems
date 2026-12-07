using System;
using System.Collections.Generic;
using ShadersAndSystems.Look.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.VFX.Editor
{
    /// <summary>Builds StylizedVFX.unity: the Stylized Look island plus every effect and atmosphere tool.</summary>
    public static class StylizedVFXDemoBuilder
    {
        public const string ScenePath = "Assets/Scenes/StylizedVFX.unity";
        const string LookMaterials = "Assets/StylizedLook/Demo/Materials/";
        const string LookMeshes = "Assets/StylizedLook/Demo/Meshes/";
        public static readonly Vector3 Campfire = new Vector3(-12.6f, 0, -8.4f);

        [MenuItem("Tools/Stylized VFX/Create demo scene", priority = 20)]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building the VFX demo.");
            EditorSceneManager.SaveOpenScenes();
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(StylizedLookDemoBuilder.ScenePath)) StylizedLookDemoBuilder.BuildDemo();
            // Start from the look diorama and save it as a new scene; the original stays untouched.
            var scene = EditorSceneManager.OpenScene(StylizedLookDemoBuilder.ScenePath, OpenSceneMode.Single);
            StylizedVFXAssets.BakeTextures();
            var library = StylizedVFXAssets.EnsureLibrary();

            var root = new GameObject("VFX").transform;

            // Chimney smoke from the top of the house chimney.
            var chimney = GameObject.Find("Diorama/House/Chimney");
            if (chimney)
                Effect(library["Smoke"], "Chimney smoke", root, chimney.transform.position + chimney.transform.up * chimney.transform.lossyScale.y * 0.5f);

            BuildCampfire(root, library);

            Effect(library["Leaves"], "Falling leaves", root, new Vector3(1, 12, 6));
            Effect(library["Dust"], "Sunlit dust", root, new Vector3(-4, StylizedLookDemoBuilder.Height(-4, -11) + 2.5f, -11));
            Effect(library["Fireflies"], "Fireflies", root, new Vector3(-1, 3.6f, 0));

            var shafts = StylizedVFXWindow.CreateShafts(new Vector3(1, 2.2f, 4));
            shafts.transform.SetParent(root, true);
            shafts.count = 8; shafts.area = new Vector2(18, 10); shafts.length = 20; shafts.Rebuild();

            var shore = StylizedVFXWindow.CreateFog(new Vector3(1, 0.7f, 1));
            shore.name = "Shore mist"; shore.transform.SetParent(root, true);
            shore.count = 70; shore.size = new Vector3(82, 1.2f, 74); shore.cardWidth = new Vector2(8, 15); shore.hollowCenter = 0.55f; shore.Rebuild();
            var valley = StylizedVFXWindow.CreateFog(new Vector3(-2, 2.6f, 6));
            valley.name = "Valley mist"; valley.transform.SetParent(root, true);
            valley.count = 26; valley.size = new Vector3(40, 1.4f, 28); valley.cardWidth = new Vector2(5, 9); valley.seed = 29; valley.Rebuild();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var builds = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!builds.Exists(s => s.path == ScenePath)) builds.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = builds.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeTransform = root;
            if (!Application.isBatchMode) StylizedVFXWindow.Open();
            Debug.Log("StylizedVFX demo created. Play and press 1-4 to see effects react to each mood.");
        }

        static StylizedEffect Effect(StylizedParticlePreset preset, string name, Transform parent, Vector3 position)
        {
            var go = new GameObject(name, typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var effect = go.AddComponent<StylizedEffect>();
            effect.preset = preset;
            effect.Apply();
            return effect;
        }

        static void BuildCampfire(Transform root, Dictionary<string, StylizedParticlePreset> library)
        {
            var fire = new GameObject("Campfire").transform;
            fire.SetParent(root, false);
            fire.position = new Vector3(Campfire.x, StylizedLookDemoBuilder.Height(Campfire.x, Campfire.z) - 0.05f, Campfire.z);

            var wood = AssetDatabase.LoadAssetAtPath<Material>(LookMaterials + "Wood.mat");
            var rock = AssetDatabase.LoadAssetAtPath<Material>(LookMaterials + "Rock.mat");
            var cylinder = AssetDatabase.LoadAssetAtPath<Mesh>(LookMeshes + "Cylinder (outline).asset");
            var stone = AssetDatabase.LoadAssetAtPath<Mesh>(LookMeshes + "Rock A.asset");
            for (int i = 0; i < 3; i++)
                Prop("Log", cylinder, wood, fire, new Vector3(0, 0.18f, 0), Quaternion.Euler(0, i * 60, 72), new Vector3(0.16f, 0.5f, 0.16f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2 / 8;
                Prop("Stone", stone, rock, fire, new Vector3(Mathf.Cos(a) * 0.75f, 0.08f, Mathf.Sin(a) * 0.75f),
                    Quaternion.Euler(0, i * 41, 0), new Vector3(0.26f, 0.2f, 0.24f));
            }

            Effect(library["Flames"], "Flames", fire, fire.position + Vector3.up * 0.15f);
            Effect(library["Sparks"], "Sparks", fire, fire.position + Vector3.up * 0.4f);
            Effect(library["Embers smoke"], "Smoke", fire, fire.position + Vector3.up * 1.1f);

            var light = new GameObject("Fire light").AddComponent<Light>();
            light.transform.SetParent(fire, false); light.transform.localPosition = new Vector3(0, 0.8f, 0);
            light.type = LightType.Point; light.range = 6; light.color = new Color(1, 0.6f, 0.28f); light.shadows = LightShadows.None;
            light.gameObject.AddComponent<UniversalAdditionalLightData>();
            light.gameObject.AddComponent<ToonFlickerLight>().baseIntensity = 2.2f;
        }

        static void Prop(string name, Mesh mesh, Material material, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (!mesh || !material) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localRotation = rotation; go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
