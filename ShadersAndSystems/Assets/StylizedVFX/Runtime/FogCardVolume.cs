using System.Collections.Generic;
using UnityEngine;

namespace ShadersAndSystems.VFX
{
    /// <summary>
    /// Scatters upright, camera-facing fog cards inside a box. All cards are one mesh;
    /// billboarding happens in the Stylized Fog Card shader.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FogCardVolume : MonoBehaviour
    {
        [Range(1, 300)] public int count = 40;
        [Tooltip("Caja (metros, local) donde se reparten las cartas.")]
        public Vector3 size = new Vector3(40, 2, 40);
        [Tooltip("Ancho de cada carta (min, max).")]
        public Vector2 cardWidth = new Vector2(6, 12);
        [Tooltip("Evita cartas en el centro del volumen (0 = ninguna zona libre).")]
        [Range(0, 0.9f)] public float hollowCenter;
        public int seed = 11;

        Mesh mesh;
        bool dirty = true;

        void OnEnable() { dirty = true; Rebuild(); }
        void OnDisable()
        {
            if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            mesh = null;
        }
        void OnValidate() => dirty = true;
        void Update() { if (dirty) Rebuild(); }

        public void Rebuild()
        {
            dirty = false;
            if (!mesh) mesh = new Mesh { name = "Fog cards (generated)", hideFlags = HideFlags.DontSave };
            var vertices = new List<Vector3>(); var uv0 = new List<Vector2>(); var cards = new List<Vector4>();
            var colors = new List<Color>(); var triangles = new List<int>();
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            float maxWidth = Mathf.Max(cardWidth.x, cardWidth.y);
            for (int i = 0, attempts = 0; i < count && attempts < count * 20; attempts++)
            {
                var p = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f);
                if (hollowCenter > 0 && new Vector2(p.x, p.z).magnitude * 2 < hollowCenter) continue;
                var center = Vector3.Scale(p, size);
                float w = Mathf.Lerp(cardWidth.x, maxWidth, R());
                float seedValue = R();
                int start = vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    // Vertices sit at the centre; the shader expands them. Bounds are set below.
                    vertices.Add(center);
                    uv0.Add(new Vector2(corner & 1, corner >> 1));
                    cards.Add(new Vector4(center.x, center.y, center.z, w));
                    colors.Add(new Color(1, 1, 1, seedValue));
                }
                triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
                i++;
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv0); mesh.SetUVs(1, cards); mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, size + Vector3.one * maxWidth);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.8f, 0.9f, 1, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
