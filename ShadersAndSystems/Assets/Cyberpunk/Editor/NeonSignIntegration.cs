using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    /// <summary>Upgrades the original saved scene in place, preserving its architecture, camera and VFX.</summary>
    public static class NeonSignIntegration
    {
        const string Materials = "Assets/Cyberpunk/Demo/Materials/";
        static readonly (Vector3 center, Vector2 size)[] OldFrames =
        {
            (new Vector3(-1.2f, 5.1f, 24.75f), new Vector2(10.2f, 1.4f)),
            (new Vector3(5.15f, 7.2f, 8.79f), new Vector2(1.02f, 5.15f)),
            (new Vector3(-5.7f, 5.5f, 3.31f), new Vector2(1.75f, 1.85f)),
            (new Vector3(-5.95f, 8.1f, 15.32f), new Vector2(1, 3.3f)),
            (new Vector3(4.45f, 2.05f, 24.94f), new Vector2(2.4f, 4.1f))
        };
        [MenuItem("Tools/Cyberpunk/Install editable neon signs", priority = 83)]
        public static void InstallAndSave()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before installing signs.");
            if (SceneManager.GetActiveScene().path != CyberpunkDemoBuilder.ScenePath)
                throw new InvalidOperationException("Open the Cyberpunk scene first.");
            InstallInScene(); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            var hero = UnityEngine.Object.FindObjectsByType<NeonSign>().FirstOrDefault(s => s.text == "AFTER HOURS");
            if (hero) Selection.activeGameObject = hero.gameObject;
            Debug.Log("Editable neon signs installed in Cyberpunk. Select a Sign under 03 / Neon and signage.");
        }
        public static void InstallInScene()
        {
            var root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "03 / Neon and signage");
            if (!root) throw new InvalidOperationException("Cyberpunk signage group is missing.");
            RemoveLegacyFrames(root);
            Configure("AFTER HOURS", "AFTER HOURS", new Vector2(9.5f, 0.78f), "Electric cyan", NeonMode.Constant, 1, 0.08f, 11, OldFrames[0], "After Hours / cyan facade wash");
            Configure("N O V A", "N\nO\nV\nA", new Vector2(0.7f, 4.45f), "Hot coral pink", NeonMode.Flicker, 0.75f, 0.12f, 27, OldFrames[1], "NOVA / pink wash", "Right wall / pink spill");
            Configure("24 HRS", "24\nHRS", new Vector2(1.5f, 1.35f), "Amber neon", NeonMode.Blink, 0.35f, 0.08f, 5, OldFrames[2], "24 HRS / amber wash");
            Configure("B I O", "B\nI\nO", new Vector2(0.7f, 2.8f), "Electric cyan", NeonMode.Pulse, 0.28f, 0.55f, 19, OldFrames[3], "BIO / cyan wash", "Left wall / cyan spill");
            Configure("07", "07", new Vector2(1, 0.45f), "Electric cyan", NeonMode.Constant, 1, 0.05f, 3, OldFrames[4], "Service entrance / blue");
            Configure("NOODLES / OPEN ALL NIGHT", "NOODLES / OPEN ALL NIGHT", new Vector2(6.4f, 0.23f), "Amber neon", NeonMode.Constant, 1, 0.05f, 9, null, "After Hours / warm interior spill");
            Configure("DRINK", "DRINK", new Vector2(1, 0.15f), "Pearl blue", NeonMode.Constant, 1, 0.1f, 8, null, "Vending / soft light");
            Configure("DANGER", "DANGER", new Vector2(0.6f, 0.09f), "Amber neon", NeonMode.Constant, 1, 0.05f, 14, null);
            var owned = new HashSet<Light>(root.GetComponentsInChildren<NeonSign>().SelectMany(s => s.linkedLights).Where(b => b.light).Select(b => b.light));
            foreach (var ambience in UnityEngine.Object.FindObjectsByType<CyberpunkAmbience>())
            {
                Undo.RecordObject(ambience, "Link neon lights");
                ambience.flickeringLights = ambience.flickeringLights.Where(l => l && !owned.Contains(l)).ToArray();
                EditorUtility.SetDirty(ambience);
            }
            void Configure(string oldName, string words, Vector2 textSize, string materialName, NeonMode mode, float speed, float low, int seed,
                (Vector3 center, Vector2 size)? frame, params string[] lightNames)
            {
                var child = root.transform.Cast<Transform>().FirstOrDefault(t => t.name == "Sign / " + oldName);
                if (!child) throw new InvalidOperationException("Missing sign: " + oldName);
                var sign = child.GetComponent<NeonSign>();
                if (sign) { sign.Refresh(); return; } // Preserve manual edits when the installer is run again.
                var material = AssetDatabase.LoadAssetAtPath<Material>(Materials + materialName + ".mat");
                var emission = material.GetColor("_Color");
                float intensity = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
                var lamps = UnityEngine.Object.FindObjectsByType<Light>().Where(l => lightNames.Contains(l.name)).ToArray();
                var bindings = lamps.Select(l => new NeonLightBinding { light = l, gain = l.intensity / Mathf.Max(0.01f, intensity) }).ToArray();
                sign = Undo.AddComponent<NeonSign>(child.gameObject);
                sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); sign.neonMaterial = material;
                sign.text = words; sign.textSize = textSize; sign.color = (emission / Mathf.Max(0.01f, intensity)).gamma;
                sign.color = new Color(sign.color.r, sign.color.g, sign.color.b, 1);
                sign.intensity = intensity; sign.mode = mode; sign.speed = speed; sign.minimumBrightness = low;
                sign.seed = seed; sign.dutyCycle = 0.85f; sign.linkedLights = bindings; sign.showFrame = frame.HasValue;
                if (frame.HasValue)
                {
                    Vector3 offset = child.InverseTransformPoint(frame.Value.center);
                    sign.frameOffset = new Vector2(offset.x, offset.y); sign.frameDepth = Mathf.Max(0.001f, offset.z);
                    sign.frameSize = frame.Value.size; sign.frameThickness = oldName == "07" || oldName == "N O V A" ? 0.045f : 0.035f;
                }
                sign.Refresh(); EditorUtility.SetDirty(sign);
            }
        }
        static void RemoveLegacyFrames(GameObject root)
        {
            Directory.CreateDirectory("Assets/Cyberpunk/Demo/Meshes");
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.GetComponent<NeonSign>() || filter.name.StartsWith("Sign / ") || !filter.sharedMesh) continue;
                var source = filter.sharedMesh;
                if (source.subMeshCount != 1) continue;
                var vertices = source.vertices; var triangles = source.triangles;
                var remaining = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    bool remove = false;
                    foreach (var old in OldFrames)
                    {
                        var bounds = new Bounds(old.center, new Vector3(old.size.x + 0.1f, old.size.y + 0.1f, 0.065f));
                        if (bounds.Contains(filter.transform.TransformPoint(vertices[triangles[i]]))
                            && bounds.Contains(filter.transform.TransformPoint(vertices[triangles[i + 1]]))
                            && bounds.Contains(filter.transform.TransformPoint(vertices[triangles[i + 2]]))) { remove = true; break; }
                    }
                    if (!remove) remaining.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
                }
                if (remaining.Count == triangles.Length) continue;
                var mesh = UnityEngine.Object.Instantiate(source); mesh.name = "Static signage / " + filter.name;
                mesh.SetTriangles(remaining, 0); mesh.RecalculateBounds();
                string path = "Assets/Cyberpunk/Demo/Meshes/Static signage - " + filter.name + ".asset";
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved)
                {
                    saved.Clear(); saved.indexFormat = mesh.indexFormat;
                    saved.CombineMeshes(new[] { new CombineInstance { mesh = mesh, transform = Matrix4x4.identity } }, true, true);
                    saved.bounds = mesh.bounds; UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved);
                }
                else { AssetDatabase.CreateAsset(mesh, path); saved = mesh; }
                Undo.RecordObject(filter, "Replace static neon frames");
                filter.sharedMesh = saved; EditorUtility.SetDirty(filter);
            }
        }
    }
}
