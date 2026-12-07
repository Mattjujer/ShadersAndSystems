using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>Batch helpers for artists: outline normals and material conversion.</summary>
    public static class StylizedLookTools
    {
        public const string ShaderName = "ShadersAndSystems/Stylized Lit";

        /// <summary>
        /// Averages the normals of vertices that share a position and stores them in UV3.
        /// Hard-edged meshes keep their shading, but the outline hull no longer splits at seams.
        /// </summary>
        public static void BakeSmoothNormals(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals == null || normals.Length != vertices.Length) { mesh.RecalculateNormals(); normals = mesh.normals; }
            var triangles = mesh.triangles;
            var groups = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000), Mathf.RoundToInt(p.y * 10000), Mathf.RoundToInt(p.z * 10000));
            // Angle-weighted face normals avoid bias towards densely tessellated sides.
            for (int t = 0; t < triangles.Length; t += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int a = triangles[t + corner], b = triangles[t + (corner + 1) % 3], c = triangles[t + (corner + 2) % 3];
                    Vector3 ab = vertices[b] - vertices[a], ac = vertices[c] - vertices[a];
                    Vector3 face = Vector3.Cross(ab, ac);
                    if (face.sqrMagnitude < 1e-12f) continue;
                    float angle = Vector3.Angle(ab, ac) * Mathf.Deg2Rad;
                    var key = Key(vertices[a]);
                    groups.TryGetValue(key, out var sum);
                    groups[key] = sum + face.normalized * angle;
                }
            }
            var smooth = new List<Vector4>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 n = groups.TryGetValue(Key(vertices[i]), out var sum) && sum.sqrMagnitude > 1e-8f ? sum.normalized : normals[i];
                smooth.Add(new Vector4(n.x, n.y, n.z, 1));
            }
            mesh.SetUVs(3, smooth);
        }

        [MenuItem("Tools/Stylized Look/Bake outline normals (selection)", priority = 20)]
        public static void BakeSelection()
        {
            int count = 0;
            foreach (var go in Selection.gameObjects)
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.sharedMesh;
                if (!source) continue;
                Mesh target = source;
                string path = AssetDatabase.GetAssetPath(source);
                bool ownAsset = path.EndsWith(".asset");
                if (!ownAsset)
                {
                    // Imported meshes are read-only: write a baked copy next to the model.
                    string folder = string.IsNullOrEmpty(path) ? "Assets" : Path.GetDirectoryName(path);
                    string copyPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + source.name + "_Outline.asset");
                    target = Object.Instantiate(source); target.name = source.name + "_Outline";
                    AssetDatabase.CreateAsset(target, copyPath);
                    Undo.RecordObject(filter, "Assign outline mesh");
                    filter.sharedMesh = target;
                }
                BakeSmoothNormals(target);
                EditorUtility.SetDirty(target);
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer)
                    foreach (var material in renderer.sharedMaterials)
                        if (material && material.shader && material.shader.name == ShaderName)
                        {
                            Undo.RecordObject(material, "Use smoothed outline normals");
                            material.SetFloat("_OutlineNormals", 1);
                        }
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log(count == 0 ? "Selecciona objetos con MeshFilter para bakear normales de contorno."
                : $"Normales de contorno bakeadas en {count} mesh(es) (UV3). Los materiales Stylized Lit ya las usan.");
        }

        [MenuItem("Tools/Stylized Look/Convert selected materials to Stylized Lit", priority = 21)]
        public static void ConvertSelection()
        {
            var shader = Shader.Find(ShaderName);
            var materials = new HashSet<Material>();
            foreach (var o in Selection.objects)
            {
                if (o is Material m) materials.Add(m);
                else if (o is GameObject go)
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        foreach (var sm in r.sharedMaterials) if (sm) materials.Add(sm);
            }
            foreach (var material in materials)
            {
                if (material.shader == shader) continue;
                Undo.RecordObject(material, "Convert to Stylized Lit");
                Texture texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap")
                    : material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                    : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                Color emission = material.HasProperty("_EmissionColor") && material.IsKeywordEnabled("_EMISSION")
                    ? material.GetColor("_EmissionColor") : Color.black;
                material.shader = shader;
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", color);
                material.SetColor("_EmissionColor", emission);
                EditorUtility.SetDirty(material);
            }
            Debug.Log($"{materials.Count} material(es) revisados y convertidos a Stylized Lit (albedo, color y emision conservados).");
        }

        [MenuItem("Tools/Stylized Look/Bake outline normals (selection)", true)]
        [MenuItem("Tools/Stylized Look/Convert selected materials to Stylized Lit", true)]
        static bool HasSelection() => Selection.objects.Length > 0;
    }
}
