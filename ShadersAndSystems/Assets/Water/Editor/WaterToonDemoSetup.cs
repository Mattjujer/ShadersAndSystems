using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShadersAndSystems.Water.Editor
{
    public static class WaterToonDemoSetup
    {
        [MenuItem("Tools/Water/Apply toon and floating demo")]
        public static void Apply()
        {
            if (Application.isPlaying) { Debug.LogWarning("Stop Play before configuring the demo."); return; }
            var water = Object.FindAnyObjectByType<WaterSurface>();
            if (!water || !water.material) { Debug.LogError("Open WaterToon first."); return; }
            InstallSplashes(water);
            var material = water.material;
            if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Water/Demo/Water_Realistic.mat"))
                AssetDatabase.CreateAsset(new Material(material) { name = "Water_Realistic" }, "Assets/Water/Demo/Water_Realistic.mat");
            material.shader = Shader.Find("ShadersAndSystems/Water Toon");
            material.SetColor("_ShallowColor", new Color(0.18f, 0.83f, 0.85f));
            material.SetColor("_MiddleColor", new Color(0.035f, 0.55f, 0.76f));
            material.SetColor("_DeepColor", new Color(0.025f, 0.25f, 0.52f));
            material.SetColor("_CrestColor", new Color(0.54f, 0.94f, 0.96f));
            material.SetColor("_UnderwaterColor", new Color(0.12f, 0.43f, 0.57f));
            material.SetFloat("_CrestStrength", 0.35f);
            material.SetFloat("_SurfaceGlintStrength", 0.85f);
            material.SetFloat("_ContactRimStrength", 0.85f);
            material.SetFloat("_DepthBlend", 0.8f);
            material.SetFloat("_ReflectionStrength", 0.14f);
            material.SetFloat("_Transparency", 0.12f);
            material.SetFloat("_FoamWidth", 0.42f);
            material.SetFloat("_FoamStrength", 0.9f);
            material.SetFloat("_FoamScale", 0.65f);
            material.SetFloat("_ShoreFoamWidth", 1.3f);
            material.SetFloat("_ShoreFoamStrength", 0.9f);
            material.SetFloat("_WakeFoamStrength", 1.2f);
            material.SetFloat("_CausticsStrength", 0.9f);
            material.SetFloat("_CausticsScale", 0.12f);
            material.SetFloat("_CausticsDepthFade", 0.1f);
            EditorUtility.SetDirty(material);
            WaterPatternGenerator.Install();
            water.waveHeight = 0.16f;
            water.waveLength = 10;
            water.waveSpeed = 0.65f;
            water.rippleLifetime = 4;
            water.wakeSpread = 0.42f;
            EditorUtility.SetDirty(water);

            if (!GameObject.Find("Floating objects")) CreateFloaters();
            foreach (var buoyancy in Object.FindObjectsByType<WaterBuoyantBody>(FindObjectsInactive.Exclude))
            {
                buoyancy.verticalDamping = 7;
                buoyancy.uprightStability = 5;
                buoyancy.waveAlignment = 0.85f;
                buoyancy.flowInfluence = 0.9f;
                EditorUtility.SetDirty(buoyancy);
                var emitter = buoyancy.GetComponent<WaterRippleEmitter>();
                if (emitter)
                {
                    emitter.minimumInterval = 0.18f;
                    emitter.minimumDistance = 0.28f;
                    EditorUtility.SetDirty(emitter);
                }
                PrefabUtility.SaveAsPrefabAsset(buoyancy.gameObject, "Assets/Water/Demo/" +
                    (buoyancy.GetComponent<WaterDemoFloater>() ? "FloatingRaft" :
                        buoyancy.gameObject.name.Contains("buoy") ? "FloatingBuoy" : "FloatingCrate") + ".prefab");
            }
            // Static colliders allow the floating demo objects to bump into the shore and pier.
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (renderer.GetComponentInParent<Rigidbody>() || renderer.GetComponent<Collider>()) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || renderer.GetComponent<WaterSurface>()) continue;
                if (renderer.transform.parent && renderer.transform.parent.name == "Timber pier")
                {
                    if (filter.sharedMesh.name == "Cylinder") renderer.gameObject.AddComponent<CapsuleCollider>();
                    else renderer.gameObject.AddComponent<BoxCollider>();
                }
                else if (renderer.gameObject.name.StartsWith("Seabed"))
                    renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                else if (renderer.transform.parent && renderer.transform.parent.name == "Shore rocks")
                    renderer.gameObject.AddComponent<SphereCollider>();
            }
            var camera = Camera.main;
            if (camera)
            {
                camera.transform.position = new Vector3(0, 5.2f, -14);
                camera.transform.LookAt(new Vector3(0, 0, 5));
            }
            water.RefreshSurface();
            PrefabUtility.SaveAsPrefabAsset(water.gameObject, "Assets/Water/Demo/Water.prefab");
            EditorSceneManager.MarkSceneDirty(water.gameObject.scene);
            EditorSceneManager.SaveScene(water.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Toon water ready. Play: arrow keys steer raft; P toggles autopilot; Space adds an impulse.");
        }

        [MenuItem("Tools/Water/Install toon splashes")]
        public static void InstallSplashDemo()
        {
            if (Application.isPlaying) { Debug.LogWarning("Stop Play before installing splashes."); return; }
            var water = Object.FindAnyObjectByType<WaterSurface>();
            if (!water) { Debug.LogError("Open WaterToon first."); return; }
            InstallSplashes(water);
            PrefabUtility.SaveAsPrefabAsset(water.gameObject, "Assets/Water/Demo/Water.prefab");
            EditorSceneManager.MarkSceneDirty(water.gameObject.scene);
            EditorSceneManager.SaveScene(water.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Shared toon splash pool installed. Drop an object or drive the raft quickly.");
        }

        static void InstallSplashes(WaterSurface water)
        {
            const string path = "Assets/Water/Demo/ToonSplash.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find("ShadersAndSystems/Toon Splash");
                if (!shader) throw new System.InvalidOperationException("Toon splash shader was not imported.");
                material = new Material(shader) { name = "ToonSplash" };
                AssetDatabase.CreateAsset(material, path);
            }
            var system = water.GetComponentInChildren<WaterSplashSystem>(true);
            if (!system)
            {
                var child = new GameObject("Toon splashes", typeof(ParticleSystem), typeof(WaterSplashSystem));
                child.transform.SetParent(water.transform, false);
                system = child.GetComponent<WaterSplashSystem>();
            }
            system.water = water;
            system.material = material;
            system.Configure();
            water.splashes = system;
            EditorUtility.SetDirty(system);
            EditorUtility.SetDirty(water);
        }

        static void CreateFloaters()
        {
            var parent = new GameObject("Floating objects").transform;
            Material coral = ColorMaterial("Floater coral", new Color(0.96f, 0.28f, 0.12f));
            Material gold = ColorMaterial("Floater gold", new Color(1, 0.72f, 0.15f));
            Material cream = ColorMaterial("Floater cream", new Color(0.96f, 0.91f, 0.71f));
            Material dark = ColorMaterial("Floater trim", new Color(0.13f, 0.23f, 0.3f));

            var crate = Root("Floating crate", new Vector3(-2.8f, 0.7f, -1), parent, 20,
                new Vector2(0.43f, 0.43f), -0.25f, 0.25f);
            Part(crate.transform, "Crate", PrimitiveType.Cube, Vector3.zero, Vector3.one * 1.1f, coral, true, false);
            Part(crate.transform, "Crate band", PrimitiveType.Cube, Vector3.zero, new Vector3(1.12f, 0.15f, 1.12f), cream);
            crate.gameObject.AddComponent<BoxCollider>().size = Vector3.one * 1.1f;
            PrefabUtility.SaveAsPrefabAsset(crate.gameObject, "Assets/Water/Demo/FloatingCrate.prefab");

            var buoy = Root("Floating buoy", new Vector3(4, 0.7f, 1), parent, 12,
                new Vector2(0.28f, 0.28f), -0.35f, 0.35f);
            Part(buoy.transform, "Buoy", PrimitiveType.Sphere, Vector3.zero, Vector3.one, gold, true, true);
            Part(buoy.transform, "Buoy cap", PrimitiveType.Sphere, new Vector3(0, 0.46f, 0), Vector3.one * 0.28f, coral);
            buoy.gameObject.AddComponent<SphereCollider>().radius = 0.5f;
            PrefabUtility.SaveAsPrefabAsset(buoy.gameObject, "Assets/Water/Demo/FloatingBuoy.prefab");

            var raft = Root("Raft / arrow keys", new Vector3(-0.5f, 0.6f, 4), parent, 45,
                new Vector2(0.7f, 0.92f), -0.18f, 0.25f);
            Part(raft.transform, "Hull", PrimitiveType.Cube, Vector3.zero, new Vector3(1.8f, 0.35f, 2.4f), gold, true, false);
            Part(raft.transform, "Deck", PrimitiveType.Cube, new Vector3(0, 0.2f, 0), new Vector3(1.5f, 0.08f, 2.1f), coral);
            Part(raft.transform, "Mast", PrimitiveType.Cylinder, new Vector3(0, 0.95f, 0.15f), new Vector3(0.08f, 0.75f, 0.08f), dark);
            Part(raft.transform, "Flag", PrimitiveType.Cube, new Vector3(0.28f, 1.5f, 0.15f), new Vector3(0.6f, 0.35f, 0.06f), cream);
            raft.gameObject.AddComponent<BoxCollider>().size = new Vector3(1.8f, 0.4f, 2.4f);
            raft.gameObject.AddComponent<WaterDemoFloater>();
            raft.GetComponent<WaterRippleEmitter>().contactRadius = 0.95f;
            PrefabUtility.SaveAsPrefabAsset(raft.gameObject, "Assets/Water/Demo/FloatingRaft.prefab");
        }

        static Rigidbody Root(string name, Vector3 position, Transform parent, float mass, Vector2 footprint, float support, float draft)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = position;
            var body = root.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.2f;
            var buoyancy = root.AddComponent<WaterBuoyantBody>();
            buoyancy.footprint = footprint;
            buoyancy.supportHeight = support;
            buoyancy.draft = draft;
            root.AddComponent<WaterRippleEmitter>();
            return body;
        }

        static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale,
            Material material, bool foam = false, bool spherical = false)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            if (foam) part.AddComponent<WaterFoamContact>().spherical = spherical;
        }

        static Material ColorMaterial(string name, Color color)
        {
            string path = "Assets/Water/Demo/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0);
            material.enableInstancing = true;
            return material;
        }
    }
}
