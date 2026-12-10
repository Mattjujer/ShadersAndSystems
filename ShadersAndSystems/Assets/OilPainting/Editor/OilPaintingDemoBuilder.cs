using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.OilPainting.Editor
{
    public static class OilPaintingDemoBuilder
    {
        public const string ScenePath = "Assets/Scenes/OilPainting.unity";
        const string Root = "Assets/OilPainting/Demo/";
        static Transform composition;

        [MenuItem("Tools/Oil Painting/Create dedicated scene", priority = 10)]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Detener Play antes de crear la escena.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            System.IO.Directory.CreateDirectory(Root + "Materials");
            System.IO.Directory.CreateDirectory(Root + "Meshes");
            AssetDatabase.Refresh();
            var shader = Shader.Find("ShadersAndSystems/Oil Paint");
            if (!shader) throw new InvalidOperationException("Oil Paint shader was not imported.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            composition = new GameObject("Óleo · Estudio junto al mar").transform;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("B4C8DC");
            RenderSettings.ambientEquatorColor = Hex("9E9786");
            RenderSettings.ambientGroundColor = Hex("58443D");
            RenderSettings.ambientIntensity = 0.7f;
            RenderSettings.fog = false;
            var sun = new GameObject("Sol de la tarde").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Hex("FFF0D5"); sun.intensity = 1.35f;
            sun.transform.rotation = Quaternion.Euler(42, -38, 0);
            sun.shadows = LightShadows.Soft; sun.shadowBias = 0.035f; sun.shadowNormalBias = 0.25f;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = sun;

            var terracotta = Paint("Terracota", "B7653E", 6, 70);
            var ochre = Paint("Amarillo ocre", "E8B93F", 7, 15);
            var heart = Paint("Tierra tostada", "583526", 13, 0);
            var leaf = Paint("Verde oliva", "65704B", 7, 80);
            var linen = Paint("Lino crudo", "DDD0B6", 6, 75);
            var wood = Paint("Mesa de nogal", "785345", 7, 0);
            var lemon = Paint("Limón cadmio", "EBC94C", 8, 10);
            var blueBowl = Paint("Cerámica azul", "427B8D", 8, 0);
            var sky = Paint("Cielo azul gris", "94B4CA", 1.25f, 5);
            var cloud = Paint("Blanco de nubes", "D1CFBE", 4, 5);
            var sea = Paint("Mar verdoso", "587F83", 2.8f, 0);
            var foam = Paint("Espuma", "CCCDB9", 4, 0);
            var farHill = Paint("Costa distante", "6C8388", 1.7f, 10);
            var land = Paint("Acantilado", "9B997A", 2.5f, 45);
            var stone = Paint("Terraza de piedra", "A7957D", 2.5f, 15);
            sky.SetFloat("_Impasto", 0.3f); sky.SetFloat("_Specular", 0);
            sky.SetFloat("_Unlit", 1); sky.SetFloat("_VertexColor", 1); sky.SetColor("_BaseColor", Color.white);
            sky.SetFloat("_PaintVariation", 0.08f); sky.SetFloat("_TemperatureVariation", 0.07f);
            sky.SetFloat("_BrushLength", 1.6f); sky.SetFloat("_BrushAngle", 5);
            cloud.SetFloat("_Unlit", 1); cloud.SetFloat("_PaintVariation", 0.09f);
            cloud.SetFloat("_TemperatureVariation", 0.06f);
            sea.SetFloat("_BrushLength", 1.6f); sea.SetFloat("_AngleVariation", 0.15f);
            linen.SetFloat("_Canvas", 0.45f); linen.SetFloat("_Specular", 0.08f);

            var table = Shape("Mesa", PrimitiveType.Cube, wood, new Vector3(0, 0.66f, 0), new Vector3(8, 0.22f, 4));
            BakeScale(table, "Mesa");
            var terrace = Shape("Terraza", PrimitiveType.Cube, stone, new Vector3(0, -0.25f, -5.5f), new Vector3(30, 0.2f, 17));
            BakeScale(terrace, "Terraza");
            for (int i = 0; i < 4; i++)
                Shape("Pata de mesa", PrimitiveType.Cube, wood, new Vector3((i % 2 == 0 ? -1 : 1) * 3.2f, 0.2f, (i < 2 ? -1 : 1) * 1.3f), new Vector3(0.18f, 0.8f, 0.18f));
            MeshObject("Paño con pliegues", Cloth(), linen, Vector3.zero);

            var vasePosition = new Vector3(-1.05f, 0.8f, 0.48f);
            var vase = Lathe("Jarrón", new[] {
                new Vector2(0.36f, 0), new Vector2(0.44f, 0.08f), new Vector2(0.62f, 0.45f),
                new Vector2(0.59f, 0.9f), new Vector2(0.35f, 1.25f), new Vector2(0.25f, 1.56f),
                new Vector2(0.30f, 1.60f), new Vector2(0.30f, 1.68f), new Vector2(0.22f, 1.68f),
                new Vector2(0.21f, 1.5f), new Vector2(0.21f, 1.38f) });
            MeshObject("Jarrón de terracota", vase, terracotta, vasePosition);
            var handle = new Vector3[25];
            for (int i = 0; i < handle.Length; i++)
            {
                float a = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / 24f);
                handle[i] = vasePosition + new Vector3(0.38f + Mathf.Cos(a) * 0.44f, 0.84f + Mathf.Sin(a) * 0.53f, 0);
            }
            MeshObject("Asa", Tube("Asa", handle, 0.075f), terracotta, Vector3.zero);

            Flower(new Vector3(-1.54f, 3.68f, 0.48f), 0.54f, -15, ochre, heart, leaf, vasePosition);
            Flower(new Vector3(-0.55f, 3.36f, 0.70f), 0.48f, 20, ochre, heart, leaf, vasePosition);
            Flower(new Vector3(-1.03f, 4.18f, 0.82f), 0.40f, -6, ochre, heart, leaf, vasePosition);

            var bowl = Lathe("Cuenco", new[] { new Vector2(0.37f, 0), new Vector2(0.42f, 0.06f),
                new Vector2(0.60f, 0.22f), new Vector2(0.79f, 0.49f), new Vector2(0.82f, 0.53f),
                new Vector2(0.76f, 0.54f), new Vector2(0.55f, 0.24f), new Vector2(0.25f, 0.12f), new Vector2(0, 0.12f) });
            MeshObject("Cuenco azul", bowl, blueBowl, new Vector3(1.30f, 0.94f, 0.3f));
            var citrus = new[] { new Vector3(0.98f, 1.36f, 0.10f), new Vector3(1.60f, 1.36f, 0.28f),
                new Vector3(1.27f, 1.61f, 0.50f), new Vector3(0.65f, 1.12f, -0.85f), new Vector3(2.18f, 1.14f, -0.28f) };
            for (int i = 0; i < citrus.Length; i++)
            {
                var fruit = Shape("Limón " + (i + 1), PrimitiveType.Sphere, lemon, citrus[i], new Vector3(0.63f, 0.42f, 0.43f));
                fruit.transform.rotation = Quaternion.Euler(8, i * 51, i * 13 - 10);
            }
            var fallenLeaf = Shape("Hoja sobre el lino", PrimitiveType.Sphere, leaf, new Vector3(1.7f, 0.97f, -1.0f), new Vector3(0.68f, 0.035f, 0.22f));
            fallenLeaf.transform.rotation = Quaternion.Euler(0, 32, 0);

            // Large background forms use the same paint shader: the whole composition belongs to the painting.
            MeshObject("Cielo pintado", Sky(), sky, Vector3.zero);
            var ocean = Shape("Mar", PrimitiveType.Cube, sea, new Vector3(0, -0.08f, 12), new Vector3(55, 0.2f, 23));
            BakeScale(ocean, "Mar");
            for (int i = 0; i < 7; i++)
            {
                float x = -20 + i * 6.3f;
                var c = MeshObject("Nube pintada " + i, Cloud(i), cloud,
                    new Vector3(x, 6.3f + Mathf.Sin(i * 1.8f) * 2.2f, 20.8f - (i % 2) * 0.1f));
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < 7; i++)
            {
                var hill = Shape("Costa lejana " + i, PrimitiveType.Sphere, i < 3 ? land : farHill,
                    new Vector3(-18 + i * 2, -0.25f, 12 + i * 0.8f), new Vector3(9 - i * 0.5f, 4.5f - i * 0.36f, 4));
                BakeScale(hill, "Costa " + i);
            }
            var waves = MeshObject("Pinceladas de espuma", WaveStrokes(), foam, Vector3.zero);
            waves.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            foam.SetFloat("_Specular", 0); foam.SetFloat("_Unlit", 0.6f); foam.SetFloat("_PaintVariation", 0.16f);

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(3.4f, 3.1f, -8.5f);
            camera.transform.LookAt(new Vector3(0, 2.1f, 0.4f));
            camera.fieldOfView = 34; camera.nearClipPlane = 0.1f; camera.farClipPlane = 100;
            camera.backgroundColor = Hex("94B4CA"); camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = true;
            var cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            camera.gameObject.AddComponent<AudioListener>();
            camera.gameObject.AddComponent<OilPaintingStudy>().focus = new Vector3(0, 2.1f, 0.4f);
            OilPaintingStyle.ApplyMaterials();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = camera.gameObject;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(new Vector3(0, 2, 0), camera.transform.rotation, 7);
            Debug.Log("Oil Painting: escena independiente creada en " + ScenePath);
        }

        static Material Paint(string name, string color, float scale, float angle)
        {
            string path = Root + "Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("ShadersAndSystems/Oil Paint")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Hex(color)); mat.SetFloat("_BrushScale", scale); mat.SetFloat("_BrushAngle", angle);
            mat.SetFloat("_Bristles", 0.4f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        static GameObject Shape(string name, PrimitiveType type, Material material, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(composition);
            go.transform.position = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        static void BakeScale(GameObject go, string name)
        {
            var mesh = UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = Vector3.Scale(vertices[i], go.transform.localScale);
            mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mesh, name);
            go.transform.localScale = Vector3.one;
        }
        static GameObject MeshObject(string name, Mesh mesh, Material material, Vector3 position)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(composition); go.transform.position = position;
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
        static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = Root + "Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                // CopySerialized alone leaves the previous vertex buffer alive in this editor session.
                existing.Clear(); existing.indexFormat = mesh.indexFormat;
                existing.vertices = mesh.vertices; existing.normals = mesh.normals;
                existing.uv = mesh.uv; existing.colors = mesh.colors;
                existing.triangles = mesh.triangles; existing.bounds = mesh.bounds;
                existing.UploadMeshData(false); EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh); return existing;
            }
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        static Mesh Lathe(string name, Vector2[] profile)
        {
            const int sides = 64;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            for (int j = 0; j < profile.Length; j++)
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                v.Add(new Vector3(Mathf.Cos(a) * profile[j].x, profile[j].y, Mathf.Sin(a) * profile[j].x));
                uv.Add(new Vector2(i / (float)sides, j / (float)(profile.Length - 1)));
                if (j == 0 || i == sides) continue;
                int b = j * (sides + 1) + i, a0 = b - sides - 1;
                triangles.AddRange(new[] { a0, b, a0 + 1, a0 + 1, b, b + 1 });
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, name);
        }
        static Mesh Tube(string name, Vector3[] points, float radius)
        {
            const int sides = 8;
            var v = new List<Vector3>(); var triangles = new List<int>();
            for (int j = 0; j < points.Length; j++)
            {
                var tangent = (points[Mathf.Min(j + 1, points.Length - 1)] - points[Mathf.Max(j - 1, 0)]).normalized;
                var right = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
                var up = Vector3.Cross(tangent, right);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    v.Add(points[j] + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
                    if (j == 0 || i == sides) continue;
                    int b = j * (sides + 1) + i, a0 = b - sides - 1;
                    triangles.AddRange(new[] { a0, a0 + 1, b, a0 + 1, b + 1, b });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, name);
        }
        static Mesh Cloth()
        {
            const int cols = 64, rows = 72;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= cols; x++)
            {
                float u = x / (float)cols, t = z / (float)rows;
                float zz = Mathf.Lerp(-2.25f, 1.6f, t);
                float drop = Mathf.SmoothStep(0.75f, 0, Mathf.InverseLerp(-2.25f, -1.7f, zz));
                float xx = Mathf.Lerp(-0.4f, 2.9f, u) + Mathf.Sin(t * 5) * 0.12f;
                float folds = Mathf.Sin(u * 34 + t * 4) * 0.035f + Mathf.Sin(u * 17 - t * 5) * 0.028f;
                v.Add(new Vector3(xx, 0.88f - drop + folds, zz)); uv.Add(new Vector2(u, t));
                if (z == 0 || x == cols) continue;
                int b = z * (cols + 1) + x, a = b - cols - 1;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, "Lino con pliegues");
        }

        static Mesh Sky()
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-40, -5, 22), new Vector3(-40, 20, 22), new Vector3(40, 20, 22), new Vector3(40, -5, 22) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.colors = new[] { Hex("C3C9C0").linear, Hex("729BAC").linear, Hex("729BAC").linear, Hex("C3C9C0").linear };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, "Cielo");
        }
        static Mesh Cloud(int seed)
        {
            // A broken, layered silhouette instead of ellipsoids casting shadows onto the sky.
            var v = new List<Vector3>(); var indices = new List<int>();
            for (int lobe = 0; lobe < 6; lobe++)
            {
                int start = v.Count; float x = lobe * 0.85f;
                float y = Mathf.Sin(lobe * 1.9f + seed) * 0.32f;
                v.Add(new Vector3(x, y, -lobe * 0.012f));
                for (int j = 0; j <= 24; j++)
                {
                    float a = -j * Mathf.PI * 2 / 24;
                    float r = 1 + Mathf.Sin(j * 2.2f + lobe * 3 + seed) * 0.12f;
                    v.Add(new Vector3(x + Mathf.Cos(a) * r * 1.6f, y + Mathf.Sin(a) * r * (0.38f + lobe % 3 * 0.12f), -lobe * 0.012f));
                    if (j < 24) indices.AddRange(new[] { start, start + j + 1, start + j + 2 });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, "Nube pintada " + seed);
        }
        static Mesh WaveStrokes()
        {
            var random = new System.Random(217);
            var v = new List<Vector3>(); var indices = new List<int>();
            for (int i = 0; i < 260; i++)
            {
                float x = (float)random.NextDouble() * 48 - 24;
                float z = 3.1f + (float)random.NextDouble() * 19;
                float length = 0.4f + (float)random.NextDouble() * 2.9f;
                float width = 0.02f + (float)random.NextDouble() * 0.08f;
                int start = v.Count;
                for (int j = 0; j <= 5; j++)
                {
                    float t = j / 5f;
                    float bend = Mathf.Sin(t * 3 + i) * 0.11f;
                    float w = Mathf.Sin(t * Mathf.PI) * width + 0.001f;
                    v.Add(new Vector3(x + t * length, 0.055f, z + bend - w));
                    v.Add(new Vector3(x + t * length, 0.055f, z + bend + w));
                    if (j == 5) continue;
                    int a = start + j * 2;
                    indices.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return SaveMesh(mesh, "Pinceladas de espuma");
        }
        static void Flower(Vector3 center, float radius, float angle, Material petals, Material heart, Material leaf, Vector3 vase)
        {
            int id = Mathf.RoundToInt(center.y * 100);
            var stem = new[] { vase + Vector3.up * 1.45f, Vector3.Lerp(vase, center, 0.65f), center };
            MeshObject("Tallo " + id, Tube("Tallo " + id, stem, 0.028f), leaf, Vector3.zero);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14 + angle * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                var petal = Shape("Pétalo", PrimitiveType.Sphere, petals, center + direction * radius * 0.66f,
                    new Vector3(radius * 0.26f, radius * 0.95f, 0.09f));
                petal.transform.rotation = Quaternion.Euler(10, angle, -a * Mathf.Rad2Deg);
            }
            Shape("Corazón de girasol", PrimitiveType.Sphere, heart, center - Vector3.forward * 0.07f, new Vector3(radius * 0.74f, radius * 0.74f, 0.19f));
            var sideLeaf = Shape("Hoja", PrimitiveType.Sphere, leaf, Vector3.Lerp(vase + Vector3.up, center, 0.6f) + Vector3.right * 0.20f,
                new Vector3(0.7f, 0.16f, 0.24f));
            sideLeaf.transform.rotation = Quaternion.Euler(0, 15, 35);
        }
    }
}
