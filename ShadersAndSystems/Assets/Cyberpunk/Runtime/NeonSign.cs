using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadersAndSystems.Cyberpunk
{
    public enum NeonMode { Constant, Pulse, Blink, Flicker, Broken, Off }

    [Serializable]
    public struct NeonLightBinding
    {
        public Light light;
        [Min(0), Tooltip("Intensidad de esta luz por unidad de intensidad del cartel.")]
        public float gain;
    }

    /// <summary>Editable neon lettering and frame. Uses renderer property blocks; never edits shared materials.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("Cyberpunk/Neon Sign")]
    public sealed class NeonSign : MonoBehaviour
    {
        [TextArea(1, 6)] public string text = "NEON";
        public Font font;
        public Material neonMaterial;
        [Tooltip("Caja máxima del texto en metros locales; las letras conservan su proporción.")]
        public Vector2 textSize = new Vector2(4, 0.8f);
        [Range(0, 0.5f)] public float letterSpacing = 0.07f;
        [Range(1, 2)] public float lineSpacing = 1.2f;
        public bool showFrame = true;
        public Vector2 frameSize = new Vector2(4.5f, 1.3f);
        public Vector2 frameOffset;
        [Min(0.005f)] public float frameThickness = 0.035f;
        [Min(0.001f)] public float frameDepth = 0.06f;
        [ColorUsage(false)] public Color color = new Color(0.1f, 0.85f, 1);
        [Min(0)] public float intensity = 8;
        [Range(0, 1)] public float frameIntensity = 1;
        public NeonMode mode = NeonMode.Constant;
        [Min(0.01f)] public float speed = 1;
        [Range(0, 1)] public float minimumBrightness = 0.04f;
        [Range(0.05f, 0.95f)] public float dutyCycle = 0.6f;
        public int seed = 17;
        [Range(0, 1)] public float scanlines;
        public NeonLightBinding[] linkedLights = Array.Empty<NeonLightBinding>();
        [Tooltip("Anima el cartel en el editor; en Play siempre se anima.")]
        public bool previewInEditor;

        public float CurrentBrightness { get; private set; } = 1;
        public Color CurrentEmission { get; private set; }
        public Mesh GeneratedMesh => generatedMesh;

        const int FontSize = 96;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int TextureId = Shader.PropertyToID("_MainTex");
        static readonly int TextId = Shader.PropertyToID("_Text");
        static readonly int FlickerId = Shader.PropertyToID("_Flicker");
        static readonly int ScanlinesId = Shader.PropertyToID("_Scanlines");
        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        Mesh generatedMesh, originalMesh;
        Material fallbackMaterial;
        Material[] originalMaterials;
        MaterialPropertyBlock textBlock, frameBlock, originalTextBlock, originalFrameBlock;
        bool dirty = true, initialized, materialAssigned;
        Material appliedMaterial;
        int layoutHash;
        readonly Dictionary<Light, (Color color, float intensity)> originalLights = new Dictionary<Light, (Color, float)>();
        readonly HashSet<Light> activeLights = new HashSet<Light>();
        readonly List<Light> removedLights = new List<Light>();

        void OnEnable()
        {
            meshFilter = GetComponent<MeshFilter>(); meshRenderer = GetComponent<MeshRenderer>();
            originalMesh = meshFilter.sharedMesh; originalMaterials = meshRenderer.sharedMaterials;
            originalTextBlock = new MaterialPropertyBlock(); originalFrameBlock = new MaterialPropertyBlock();
            if (originalMaterials.Length > 0) meshRenderer.GetPropertyBlock(originalTextBlock, 0);
            if (originalMaterials.Length > 1) meshRenderer.GetPropertyBlock(originalFrameBlock, 1);
            textBlock = new MaterialPropertyBlock(); frameBlock = new MaterialPropertyBlock();
            Font.textureRebuilt += FontRebuilt;
            initialized = true; materialAssigned = false; dirty = true; Refresh();
        }
        void OnValidate()
        {
            textSize = new Vector2(Mathf.Max(0.01f, textSize.x), Mathf.Max(0.01f, textSize.y));
            frameSize = new Vector2(Mathf.Max(0.01f, frameSize.x), Mathf.Max(0.01f, frameSize.y));
            frameThickness = Mathf.Max(0.005f, frameThickness); frameDepth = Mathf.Max(0.001f, frameDepth);
            intensity = Mathf.Max(0, intensity); speed = Mathf.Max(0.01f, speed);
            minimumBrightness = Mathf.Clamp01(minimumBrightness); dutyCycle = Mathf.Clamp(dutyCycle, 0.05f, 0.95f);
            dirty = true;
        }
        void FontRebuilt(Font rebuilt) { if (rebuilt == font) dirty = true; }
        void Update() => Refresh();
        void OnWillRenderObject()
        {
            // A different sign can expand the shared dynamic font atlas between editor updates.
            if (dirty && initialized && isActiveAndEnabled) { EnsureGeometry(); Apply(CurrentBrightness); }
        }

        public void SetText(string value) { text = value ?? ""; dirty = true; Refresh(); }
        public void SetColor(Color value) { color = value; Refresh(); }
        public void SetIntensity(float value) { intensity = Mathf.Max(0, value); Refresh(); }
        public void SetMode(NeonMode value) { mode = value; Refresh(); }

        public void Refresh()
        {
            if (!initialized || !isActiveAndEnabled) return;
            EnsureGeometry();
            float brightness = Application.isPlaying || previewInEditor
                ? SampleBrightness((float)Time.realtimeSinceStartupAsDouble)
                : mode == NeonMode.Off ? 0 : 1;
            Apply(brightness);
        }
        /// <summary>Deterministic preview used by editor tools and captures; does not change serialized settings.</summary>
        public void PreviewAtTime(float time)
        {
            if (!initialized || !isActiveAndEnabled) return;
            EnsureGeometry(); Apply(SampleBrightness(time));
        }
        public float SampleBrightness(float time)
        {
            float t = Mathf.Max(0, time) * Mathf.Max(0.01f, speed);
            float phase = Mathf.Repeat(seed * 0.618034f, 1);
            float low = Mathf.Clamp01(minimumBrightness);
            switch (mode)
            {
                case NeonMode.Off: return 0;
                case NeonMode.Pulse: return Mathf.Lerp(low, 1, 0.5f + 0.5f * Mathf.Sin((t + phase) * Mathf.PI * 2));
                case NeonMode.Blink: return Mathf.Repeat(t + phase, 1) < Mathf.Clamp(dutyCycle, 0.05f, 0.95f) ? 1 : low;
                case NeonMode.Flicker:
                    float cell = Mathf.Floor(t * 14);
                    float random = Hash(cell, seed);
                    float irregular = random < 0.12f ? random / 0.12f * 0.25f : Mathf.Lerp(0.78f, 1, Hash(cell + 41, seed));
                    return Mathf.Lerp(low, 1, irregular);
                case NeonMode.Broken:
                    float burst = Hash(Mathf.Floor(t * 0.8f), seed);
                    return burst > 0.55f && Hash(Mathf.Floor(t * 19), seed + 101) > 0.4f ? 1 : low;
                default: return 1;
            }
        }
        static float Hash(float cell, int seedValue)
        {
            // Stateless: unrelated signs never share UnityEngine.Random's global state.
            uint x = unchecked((uint)(int)cell * 747796405u + (uint)seedValue * 2891336453u + 277803737u);
            x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
            return ((x >> 22) ^ x) / (float)uint.MaxValue;
        }
        int LayoutHash()
        {
            unchecked
            {
                int hash = text == null ? 0 : text.GetHashCode();
                hash = hash * 31 + (font ? font.GetHashCode() : 0);
                hash = hash * 31 + textSize.GetHashCode(); hash = hash * 31 + letterSpacing.GetHashCode();
                hash = hash * 31 + lineSpacing.GetHashCode(); hash = hash * 31 + showFrame.GetHashCode();
                hash = hash * 31 + frameSize.GetHashCode(); hash = hash * 31 + frameOffset.GetHashCode();
                hash = hash * 31 + frameThickness.GetHashCode(); return hash * 31 + frameDepth.GetHashCode();
            }
        }
        void EnsureGeometry()
        {
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!neonMaterial && !fallbackMaterial)
            {
                var shader = Shader.Find("ShadersAndSystems/Cyberpunk/Neon");
                if (shader) fallbackMaterial = new Material(shader) { name = "Neon Sign (temporary)", hideFlags = HideFlags.HideAndDontSave };
            }
            var material = neonMaterial ? neonMaterial : fallbackMaterial;
            if (!materialAssigned || appliedMaterial != material)
            {
                meshRenderer.sharedMaterials = new[] { material, material };
                appliedMaterial = material; materialAssigned = true;
            }
            int hash = LayoutHash();
            if (dirty || !generatedMesh || hash != layoutHash)
            {
                RebuildMesh(); dirty = false; layoutHash = LayoutHash();
            }
            if (meshFilter.sharedMesh != generatedMesh) meshFilter.sharedMesh = generatedMesh;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off; meshRenderer.receiveShadows = false;
        }
        void RebuildMesh()
        {
            if (!generatedMesh) generatedMesh = new Mesh { name = "Neon Sign / generated lettering and frame", hideFlags = HideFlags.HideAndDontSave };
            var vertices = new List<Vector3>(); var uv = new List<Vector2>();
            var letters = new List<int>(); var frame = new List<int>();
            string content = (text ?? "").Replace("\r", "").Replace("\t", "    ");
            font.RequestCharactersInTexture(content + "?", FontSize, FontStyle.Normal);
            var lines = content.Split('\n');
            for (int line = 0; line < lines.Length; line++)
            {
                float x = 0; int first = vertices.Count;
                foreach (char ch in lines[line])
                {
                    if (!font.GetCharacterInfo(ch, out var glyph, FontSize, FontStyle.Normal)
                        && !font.GetCharacterInfo('?', out glyph, FontSize, FontStyle.Normal)) continue;
                    if (ch != ' ')
                    {
                        int v = vertices.Count; float y = -line * FontSize * lineSpacing;
                        vertices.Add(new Vector3(x + glyph.minX, y + glyph.minY, 0)); vertices.Add(new Vector3(x + glyph.maxX, y + glyph.minY, 0));
                        vertices.Add(new Vector3(x + glyph.minX, y + glyph.maxY, 0)); vertices.Add(new Vector3(x + glyph.maxX, y + glyph.maxY, 0));
                        uv.Add(glyph.uvBottomLeft); uv.Add(glyph.uvBottomRight); uv.Add(glyph.uvTopLeft); uv.Add(glyph.uvTopRight);
                        letters.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                    }
                    x += glyph.advance + FontSize * letterSpacing;
                }
                for (int i = first; i < vertices.Count; i++) vertices[i] -= Vector3.right * x * 0.5f;
            }
            if (vertices.Count > 0)
            {
                var bounds = new Bounds(vertices[0], Vector3.zero);
                foreach (var vertex in vertices) bounds.Encapsulate(vertex);
                float scale = Mathf.Min(Mathf.Max(0.01f, textSize.x) / Mathf.Max(1, bounds.size.x), Mathf.Max(0.01f, textSize.y) / Mathf.Max(1, bounds.size.y));
                for (int i = 0; i < vertices.Count; i++) vertices[i] = (vertices[i] - bounds.center) * scale;
            }
            if (showFrame)
            {
                float w = Mathf.Max(0.01f, frameSize.x), h = Mathf.Max(0.01f, frameSize.y);
                float thickness = Mathf.Min(Mathf.Max(0.005f, frameThickness), Mathf.Min(w, h));
                Quad(new Vector2(0, h * 0.5f), new Vector2(w + thickness, thickness));
                Quad(new Vector2(0, -h * 0.5f), new Vector2(w + thickness, thickness));
                Quad(new Vector2(-w * 0.5f, 0), new Vector2(thickness, h));
                Quad(new Vector2(w * 0.5f, 0), new Vector2(thickness, h));
            }
            generatedMesh.Clear(); generatedMesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            generatedMesh.SetVertices(vertices); generatedMesh.SetUVs(0, uv); generatedMesh.subMeshCount = 2;
            generatedMesh.SetTriangles(letters, 0); generatedMesh.SetTriangles(frame, 1); generatedMesh.RecalculateBounds();
            void Quad(Vector2 center, Vector2 size)
            {
                center += frameOffset; int v = vertices.Count; float z = Mathf.Max(0.001f, frameDepth);
                vertices.Add(new Vector3(center.x - size.x * 0.5f, center.y - size.y * 0.5f, z));
                vertices.Add(new Vector3(center.x + size.x * 0.5f, center.y - size.y * 0.5f, z));
                vertices.Add(new Vector3(center.x - size.x * 0.5f, center.y + size.y * 0.5f, z));
                vertices.Add(new Vector3(center.x + size.x * 0.5f, center.y + size.y * 0.5f, z));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                frame.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
        }
        void Apply(float brightness)
        {
            CurrentBrightness = Mathf.Clamp01(brightness);
            float power = Mathf.Max(0, intensity) * CurrentBrightness;
            CurrentEmission = color.linear * power; CurrentEmission = new Color(CurrentEmission.r, CurrentEmission.g, CurrentEmission.b, 1);
            // Emission is already linear HDR; SetColor on a property block would convert it a second time.
            textBlock.SetVector(ColorId, (Vector4)CurrentEmission); textBlock.SetFloat(TextId, 1);
            if (font && font.material.mainTexture) textBlock.SetTexture(TextureId, font.material.mainTexture);
            textBlock.SetFloat(FlickerId, 0); textBlock.SetFloat(ScanlinesId, scanlines);
            frameBlock.SetVector(ColorId, (Vector4)(CurrentEmission * Mathf.Clamp01(frameIntensity))); frameBlock.SetFloat(TextId, 0);
            frameBlock.SetFloat(FlickerId, 0); frameBlock.SetFloat(ScanlinesId, 0);
            meshRenderer.SetPropertyBlock(textBlock, 0); meshRenderer.SetPropertyBlock(frameBlock, 1);
            activeLights.Clear();
            foreach (var binding in linkedLights ?? Array.Empty<NeonLightBinding>())
            {
                var lamp = binding.light; if (!lamp) continue;
                activeLights.Add(lamp);
                if (!originalLights.ContainsKey(lamp)) originalLights.Add(lamp, (lamp.color, lamp.intensity));
                lamp.color = color; lamp.intensity = Mathf.Max(0, binding.gain) * power;
            }
            removedLights.Clear();
            foreach (var entry in originalLights) if (!activeLights.Contains(entry.Key)) removedLights.Add(entry.Key);
            foreach (var lamp in removedLights) { RestoreLight(lamp); originalLights.Remove(lamp); }
        }
        void RestoreLight(Light lamp)
        {
            if (lamp && originalLights.TryGetValue(lamp, out var original)) { lamp.color = original.color; lamp.intensity = original.intensity; }
        }
        void OnDisable()
        {
            Font.textureRebuilt -= FontRebuilt;
            foreach (var lamp in originalLights.Keys) RestoreLight(lamp);
            originalLights.Clear();
            if (meshFilter && meshFilter.sharedMesh == generatedMesh) meshFilter.sharedMesh = originalMesh;
            if (meshRenderer && initialized)
            {
                meshRenderer.SetPropertyBlock(null);
                if (materialAssigned) { meshRenderer.SetPropertyBlock(null, 0); meshRenderer.SetPropertyBlock(null, 1); }
                meshRenderer.sharedMaterials = originalMaterials;
                if (originalMaterials.Length > 0) meshRenderer.SetPropertyBlock(originalTextBlock, 0);
                if (originalMaterials.Length > 1) meshRenderer.SetPropertyBlock(originalFrameBlock, 1);
            }
            Release(generatedMesh); Release(fallbackMaterial); generatedMesh = null; fallbackMaterial = null; initialized = false;
        }
        static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
