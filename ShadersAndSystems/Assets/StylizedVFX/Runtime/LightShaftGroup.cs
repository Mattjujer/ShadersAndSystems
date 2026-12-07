using System.Collections.Generic;
using UnityEngine;

namespace ShadersAndSystems.VFX
{
    /// <summary>
    /// A bundle of toon god rays that land on this object's position, arriving from the sun.
    /// Each ray is two crossed planes; the whole group is one mesh and one draw call.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LightShaftGroup : MonoBehaviour
    {
        [Header("Rayos")]
        [Range(1, 40)] public int count = 9;
        [Tooltip("Area (metros) donde caen los rayos, perpendicular a la luz.")]
        public Vector2 area = new Vector2(16, 12);
        [Min(1)] public float length = 28;
        [Tooltip("Ancho de cada rayo (min, max).")]
        public Vector2 width = new Vector2(0.8f, 2.2f);
        [Tooltip("Cuanto se abre el rayo hacia el suelo (1 = paralelo).")]
        [Range(0.5f, 3)] public float spread = 1.4f;
        [Tooltip("Intensidad de cada rayo (min, max).")]
        public Vector2 intensity = new Vector2(0.4f, 1);
        public int seed = 5;

        [Header("Direccion")]
        [Tooltip("Orienta el grupo para que los rayos vengan del sol (RenderSettings.sun o la luz indicada).")]
        public bool alignToSun = true;
        public Light sunOverride;

        Mesh mesh;
        bool dirty = true;
        Quaternion lastSun;

        Light Sun => sunOverride ? sunOverride : RenderSettings.sun;

        void OnEnable()
        {
            dirty = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += EditorTick;
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
            if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
        }

        void OnValidate() => dirty = true;

#if UNITY_EDITOR
        void EditorTick() { if (!Application.isPlaying && this) Tick(); }
#endif
        void LateUpdate() { if (Application.isPlaying) Tick(); }

        void Tick()
        {
            if (dirty) Rebuild();
            if (alignToSun && Sun && Sun.transform.rotation != lastSun) AlignToSun();
        }

        /// <summary>Rays travel along the sun's forward axis and end at this transform.</summary>
        public void AlignToSun()
        {
            var sun = Sun;
            if (!sun) return;
            lastSun = sun.transform.rotation;
            transform.rotation = Quaternion.LookRotation(sun.transform.forward, Vector3.up);
        }

        public void Rebuild()
        {
            dirty = false;
            if (!mesh) mesh = new Mesh { name = "Light shafts (generated)", hideFlags = HideFlags.DontSave };
            var vertices = new List<Vector3>(); var normals = new List<Vector3>();
            var uvs = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            var random = new System.Random(seed);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector3(R(-0.5f, 0.5f) * area.x, R(-0.5f, 0.5f) * area.y, 0);
                float w = R(width.x, Mathf.Max(width.x, width.y)) * 0.5f;
                float phase = (float)random.NextDouble();
                float strength = R(intensity.x, Mathf.Max(intensity.x, intensity.y));
                float twist = R(0, 90);
                for (int plane = 0; plane < 2; plane++)
                {
                    var axis = Quaternion.Euler(0, 0, twist + plane * 90) * Vector3.right;
                    var normal = Vector3.Cross(axis, Vector3.forward).normalized;
                    var source = offset - Vector3.forward * length;
                    int start = vertices.Count;
                    // uv.y = 0 at the source (towards the sun), 1 where the ray lands.
                    vertices.Add(source - axis * w); vertices.Add(source + axis * w);
                    vertices.Add(offset - axis * w * spread); vertices.Add(offset + axis * w * spread);
                    uvs.Add(new Vector3(0, 0, phase)); uvs.Add(new Vector3(1, 0, phase));
                    uvs.Add(new Vector3(0, 1, phase)); uvs.Add(new Vector3(1, 1, phase));
                    for (int k = 0; k < 4; k++) { normals.Add(normal); colors.Add(new Color(1, 1, 1, strength)); }
                    triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (alignToSun) AlignToSun();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0.9f, 0.5f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(area.x, area.y, 0.05f));
            Gizmos.DrawLine(Vector3.zero, -Vector3.forward * length);
        }
    }
}
