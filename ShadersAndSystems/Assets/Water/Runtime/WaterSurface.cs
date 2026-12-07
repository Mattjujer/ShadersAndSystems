using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadersAndSystems.Water
{
    /// <summary>A horizontal, finite water volume. Waves run on the GPU; the CPU only builds the grid.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WaterSurface : MonoBehaviour
    {
        static readonly List<WaterSurface> Active = new();
        static readonly int WaveHeight = Shader.PropertyToID("_WaveHeight");
        static readonly int WaveLength = Shader.PropertyToID("_WaveLength");
        static readonly int WaveSpeed = Shader.PropertyToID("_WaveSpeed");
        static readonly int WaterTime = Shader.PropertyToID("_WaterTime");

        [Header("Surface (world metres; keep the transform unrotated and at scale 1)")]
        public Material material;
        [Min(2)] public float size = 140;
        [Range(16, 224)] public int resolution = 160;
        [Min(1)] public float depth = 28;
        [Header("Waves")]
        [Range(0, 1.5f)] public float waveHeight = 0.16f;
        [Min(0.5f)] public float waveLength = 10;
        [Range(0, 3)] public float waveSpeed = 0.65f;
        [Header("Object ripples (fixed pool of 24)")]
        [Range(0.5f, 4)] public float rippleSpeed = 1.6f;
        [Range(1, 5)] public float rippleLifetime = 4;
        [Range(0.1f, 1)] public float wakeSpread = 0.42f;
        public const int MaxRipples = 24;
        [Header("Shared toon splash pool")]
        public WaterSplashSystem splashes;

        Mesh generatedMesh;
        MaterialPropertyBlock properties;
        readonly Vector4[] foamContacts = new Vector4[16];
        readonly Vector4[] foamContactLocalX = new Vector4[16], foamContactLocalY = new Vector4[16],
            foamContactLocalZ = new Vector4[16], foamContactVertical = new Vector4[16];
        readonly float[] foamContactDistances = new float[16];
        readonly Vector4[] ripplePool = new Vector4[MaxRipples];
        readonly Vector4[] visibleRipples = new Vector4[MaxRipples];
        readonly Vector4[] rippleShapes = new Vector4[MaxRipples];
        readonly Vector4[] visibleShapes = new Vector4[MaxRipples];
        int nextRipple;
        float rippleHeightBound;
        public int ActiveRippleCount { get; private set; }
        float builtSize;
        int builtResolution;
        #if UNITY_EDITOR
        // Optional deterministic preview used by the capture tools; never serialized into scenes/builds.
        public float? EditorPreviewTime { get; set; }
        #endif
        public float SimulationTime
        {
            get
            {
                #if UNITY_EDITOR
                if (!Application.isPlaying && EditorPreviewTime.HasValue) return EditorPreviewTime.Value;
                #endif
                return Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
            }
        }
        public float MaximumWaveHeight => waveHeight * 1.6f + rippleHeightBound;

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            Rebuild();
        }

        void OnDisable()
        {
            Active.Remove(this);
            ClearRipples();
            ReleaseMesh();
        }

        void OnValidate()
        {
            size = Mathf.Max(2, size);
            resolution = Mathf.Clamp(resolution, 16, 224);
            depth = Mathf.Max(1, depth);
            waveLength = Mathf.Max(0.5f, waveLength);
            // Mesh and renderer changes are deferred out of Unity's loading/validation callback.
        }

        void LateUpdate() => RefreshSurface();

        public void RefreshSurface()
        {
            if (!generatedMesh || builtSize != size || builtResolution != resolution) Rebuild();
            var renderer = GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat(WaveHeight, waveHeight);
            properties.SetFloat(WaveLength, waveLength);
            properties.SetFloat(WaveSpeed, waveSpeed);
            properties.SetFloat(WaterTime, SimulationTime);
            var camera = Camera.main;
            int count = WaterFoamContact.FillNearest(this, camera ? camera.transform.position : transform.position,
                foamContacts, foamContactDistances,foamContactLocalX,foamContactLocalY,foamContactLocalZ,foamContactVertical);
            properties.SetInt("_FoamContactCount", count);
            properties.SetVectorArray("_FoamContacts", foamContacts);
            properties.SetVectorArray("_FoamContactLocalX",foamContactLocalX);
            properties.SetVectorArray("_FoamContactLocalY",foamContactLocalY);
            properties.SetVectorArray("_FoamContactLocalZ",foamContactLocalZ);
            properties.SetVectorArray("_FoamContactVertical",foamContactVertical);
            Vector4 contactBounds = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            for (int i = 0; i < count; i++)
            {
                var contact = foamContacts[i];
                contactBounds.x = Mathf.Min(contactBounds.x, contact.x - contact.z);
                contactBounds.y = Mathf.Min(contactBounds.y, contact.y - contact.z);
                contactBounds.z = Mathf.Max(contactBounds.z, contact.x + contact.z);
                contactBounds.w = Mathf.Max(contactBounds.w, contact.y + contact.z);
            }
            properties.SetVector("_FoamContactBounds", contactBounds);
            CopyRippleProperties(properties);
            renderer.SetPropertyBlock(properties);
            if (splashes) splashes.RefreshSurface();
            // Include displaced vertices in culling, even after changing wave height in the Inspector.
            generatedMesh.bounds = new Bounds(Vector3.zero, new Vector3(size, MaximumWaveHeight * 2 + 0.2f, size));
        }

        public void Rebuild()
        {
            ReleaseMesh();
            int row = resolution + 1;
            var vertices = new Vector3[row * row];
            var triangles = new int[resolution * resolution * 6];
            for (int z = 0; z < row; z++)
            for (int x = 0; x < row; x++)
                vertices[z * row + x] = new Vector3(((float)x / resolution - 0.5f) * size, 0,
                    ((float)z / resolution - 0.5f) * size);
            int index = 0;
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                int a = z * row + x;
                triangles[index++] = a;
                triangles[index++] = a + row;
                triangles[index++] = a + 1;
                triangles[index++] = a + 1;
                triangles[index++] = a + row;
                triangles[index++] = a + row + 1;
            }
            generatedMesh = new Mesh { name = "Water grid (GPU waves)", hideFlags = HideFlags.HideAndDontSave };
            generatedMesh.vertices = vertices;
            generatedMesh.triangles = triangles;
            generatedMesh.bounds = new Bounds(Vector3.zero, new Vector3(size, MaximumWaveHeight * 2 + 0.2f, size));
            GetComponent<MeshFilter>().sharedMesh = generatedMesh;
            var renderer = GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            builtSize = size;
            builtResolution = resolution;
        }

        void ReleaseMesh()
        {
            if (!generatedMesh) return;
            if (Application.isPlaying) Destroy(generatedMesh);
            else DestroyImmediate(generatedMesh);
            generatedMesh = null;
        }

        public float HeightAt(Vector3 worldPosition)
        {
            SampleSurface(worldPosition, out float height, out _, out _);
            return height;
        }

        /// <summary>Analytic wave height, normal and orbital velocity; no raycasts or allocations.</summary>
        public void SampleSurface(Vector3 worldPosition, out float height, out Vector3 normal, out Vector3 velocity)
        {
            float k = 2 * Mathf.PI / waveLength;
            float t = SimulationTime * waveSpeed;
            height = transform.position.y;
            Vector2 slope = Vector2.zero;
            velocity = Vector3.zero;
            Vector2 p = new Vector2(worldPosition.x, worldPosition.z);
            SampleWave(p, new Vector2(0.8f, 0.6f), k, waveHeight, t * 1.2f, waveSpeed * 1.2f, ref height, ref slope, ref velocity);
            SampleWave(p, new Vector2(-0.6f, 0.8f), k * 1.87f, waveHeight * 0.4f, t * 1.65f, waveSpeed * 1.65f, ref height, ref slope, ref velocity);
            SampleWave(p, new Vector2(0.28f, -0.96f), k * 3.1f, waveHeight * 0.2f, t * 2.1f, waveSpeed * 2.1f, ref height, ref slope, ref velocity);
            float time = SimulationTime;
            for (int i = 0; i < MaxRipples; i++)
            {
                Vector4 ripple = ripplePool[i];
                if (ripple.w <= 0) continue;
                Vector4 shape = rippleShapes[i];
                float age = time - ripple.z;
                Vector2 delta = p - new Vector2(ripple.x, ripple.y);
                if (shape.z > 0)
                {
                    float speed = new Vector2(shape.x, shape.y).magnitude;
                    Vector2 direction = new Vector2(shape.x, shape.y) / speed;
                    Vector2 across = new Vector2(-direction.y, direction.x);
                    float along = Vector2.Dot(delta, direction);
                    float localAge = Mathf.Max(0, age - Mathf.Clamp(along, -shape.z, shape.z) / speed);
                    if (localAge >= rippleLifetime) continue;
                    float side = Vector2.Dot(delta, across);
                    float widthWake = 0.16f + localAge * 0.07f;
                    float end = Mathf.Max(0, Mathf.Abs(along) - shape.z);
                    float qWake = (Mathf.Abs(side) - shape.w - localAge * wakeSpread) / widthWake;
                    if (end > widthWake * 2.5f || Mathf.Abs(qWake) > 2.5f) continue;
                    float fadeWake = 1 - localAge / rippleLifetime;
                    float cap = Mathf.Exp(-2 * end * end / (widthWake * widthWake));
                    float energy = ripple.w * fadeWake * fadeWake * Mathf.Clamp01(localAge * 6);
                    float gaussian = Mathf.Exp(-1.5f * qWake * qWake);
                    float pulse = energy * (1 - qWake * qWake) * gaussian;
                    height += pulse * cap;
                    float derivative = energy * gaussian * qWake * (3 * qWake * qWake - 5) / widthWake;
                    slope += derivative * cap * (across * (side >= 0 ? 1 : -1) + direction * ((wakeSpread + qWake * 0.07f) / speed));
                    if (end > 0) slope += direction * (pulse * cap * -4 * end / (widthWake * widthWake) * Mathf.Sign(along));
                    continue;
                }
                if (age < 0 || age >= rippleLifetime) continue;
                float distance = delta.magnitude;
                float width = 0.4f + age * 0.12f;
                float q = (distance - (0.15f + age * rippleSpeed)) / width;
                if (Mathf.Abs(q) > 2.5f) continue;
                float fade = 1 - age / rippleLifetime;
                float energyRing = ripple.w * fade * fade * Mathf.Clamp01(age * 8);
                float ring = Mathf.Exp(-1.5f * q * q);
                height += energyRing * (1 - q * q) * ring;
                slope += energyRing * ring * q * (3 * q * q - 5) / width * delta / Mathf.Max(distance, 0.001f);
            }
            normal = new Vector3(-slope.x, 1, -slope.y).normalized;
        }

        static void SampleWave(Vector2 p, Vector2 direction, float frequency, float amplitude, float phase, float omega,
            ref float height, ref Vector2 slope, ref Vector3 velocity)
        {
            float angle = Vector2.Dot(p, direction) * frequency + phase;
            float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
            height += amplitude * sine;
            slope += direction * (amplitude * frequency * cosine);
            velocity += new Vector3(-direction.x * amplitude * omega * sine, amplitude * omega * cosine,
                -direction.y * amplitude * omega * sine);
        }

        public bool ContainsXZ(Vector3 p) => Mathf.Abs(p.x - transform.position.x) <= size * 0.5f &&
            Mathf.Abs(p.z - transform.position.z) <= size * 0.5f;

        public static WaterSurface FindSurface(Vector3 position)
        {
            WaterSurface closest = null;
            float distance = float.MaxValue;
            foreach (var water in Active)
            {
                if (!water || !water.ContainsXZ(position)) continue;
                float candidate = Mathf.Abs(position.y - water.transform.position.y);
                if (candidate < distance) { closest = water; distance = candidate; }
            }
            return closest;
        }

        public void EmitRipple(Vector3 position, float amplitude)
        {
            if (!ContainsXZ(position) || amplitude <= 0) return;
            ripplePool[nextRipple] = new Vector4(position.x, position.z, SimulationTime, Mathf.Clamp(amplitude, 0, 0.12f));
            rippleShapes[nextRipple] = Vector4.zero;
            nextRipple = (nextRipple + 1) % MaxRipples;
        }

        public void EmitWake(Vector3 from, Vector3 to, Vector3 velocity, float amplitude, float halfWidth)
        {
            Vector2 segment = new Vector2(to.x - from.x, to.z - from.z);
            float length = segment.magnitude;
            if (!ContainsXZ(to) || length < 0.03f || length > 3 || amplitude <= 0) return;
            float speed = Mathf.Max(new Vector2(velocity.x, velocity.z).magnitude, 0.3f);
            Vector2 direction = segment / length;
            Vector3 center = (from + to) * 0.5f;
            ripplePool[nextRipple] = new Vector4(center.x, center.z, SimulationTime - length * 0.5f / speed,
                Mathf.Clamp(amplitude, 0, 0.12f));
            rippleShapes[nextRipple] = new Vector4(direction.x * speed, direction.y * speed, length * 0.5f,
                Mathf.Max(0.1f, halfWidth));
            nextRipple = (nextRipple + 1) % MaxRipples;
        }

        public void ClearRipples()
        {
            System.Array.Clear(ripplePool, 0, ripplePool.Length);
            System.Array.Clear(rippleShapes, 0, rippleShapes.Length);
            ActiveRippleCount = 0;
            rippleHeightBound = 0;
            nextRipple = 0;
        }

        public void CopyRippleProperties(MaterialPropertyBlock block)
        {
            int count = 0;
            float time = SimulationTime;
            rippleHeightBound = 0;
            Vector4 bounds = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            for (int i = 0; i < MaxRipples; i++)
            {
                var ripple = ripplePool[i];
                var shape = rippleShapes[i];
                float age = time - ripple.z;
                float extension = shape.z > 0 ? shape.z / Mathf.Max(new Vector2(shape.x, shape.y).magnitude, 0.3f) : 0;
                if (ripple.w <= 0 || age < 0 || age - extension >= rippleLifetime) continue;
                visibleRipples[count++] = ripple;
                visibleShapes[count - 1] = shape;
                float fade = Mathf.Clamp01(1 - Mathf.Max(0, age - extension) / rippleLifetime);
                rippleHeightBound += ripple.w * fade * fade * Mathf.Clamp01(age * 8);
                float radius = shape.z > 0 ? shape.z + shape.w + (age + extension) * wakeSpread +
                    (0.16f + (age + extension) * 0.07f) * 2.5f :
                    0.15f + age * rippleSpeed + (0.4f + age * 0.12f) * 2.5f;
                bounds.x = Mathf.Min(bounds.x, ripple.x - radius);
                bounds.y = Mathf.Min(bounds.y, ripple.y - radius);
                bounds.z = Mathf.Max(bounds.z, ripple.x + radius);
                bounds.w = Mathf.Max(bounds.w, ripple.y + radius);
            }
            ActiveRippleCount = count;
            block.SetInt("_InteractionRippleCount", count);
            block.SetVectorArray("_InteractionRipples", visibleRipples);
            block.SetVectorArray("_InteractionShapes", visibleShapes);
            block.SetVector("_RippleBounds", bounds);
            block.SetVector("_RippleSettings", new Vector4(rippleSpeed, rippleLifetime, time, wakeSpread));
        }

        public static WaterSurface FindVolume(Camera camera)
        {
            Vector3 p = camera.transform.position;
            foreach (var water in Active)
            {
                if (!water || !water.material || (camera.cullingMask & (1 << water.gameObject.layer)) == 0) continue;
                Vector3 center = water.transform.position;
                float margin = camera.nearClipPlane + water.MaximumWaveHeight;
                if (Mathf.Abs(p.x - center.x) <= water.size * 0.5f + margin &&
                    Mathf.Abs(p.z - center.z) <= water.size * 0.5f + margin &&
                    p.y < center.y + margin && p.y > center.y - water.depth - margin)
                    return water;
            }
            return null;
        }
    }
}
