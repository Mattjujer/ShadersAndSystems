using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.OilPainting.Editor
{
    /// <summary>Bakes periodic layered brush marks and applies the palette without rebuilding the scene.</summary>
    public static class OilPaintingStyle
    {
        public const string PaintPath = "Assets/OilPainting/Textures/ImpastoPigment.png";
        public const string ReliefPath = "Assets/OilPainting/Textures/ImpastoRelief.png";
        const int Size = 1024;
        const float Period = 8;

        [MenuItem("Tools/Oil Painting/Apply impasto pastel style", priority = 15)]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Detener Play antes de aplicar el estilo.");
            if (!File.Exists(PaintPath) || !File.Exists(ReliefPath)) Bake();
            ApplyMaterials();
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            Debug.Log("Oil Painting: impasto pastel aplicado. Composición y transforms conservados.");
        }

        public static void ApplyMaterials()
        {
            var pigment = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintPath);
            var relief = AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefPath);
            if (!pigment || !relief) { Bake(); pigment = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintPath); relief = AssetDatabase.LoadAssetAtPath<Texture2D>(ReliefPath); }
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/OilPainting/Demo/Materials" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!m || m.shader.name != "ShadersAndSystems/Oil Paint") continue;
                Undo.RecordObject(m, "Aplicar óleo pastel");
                m.SetTexture("_BrushMap", pigment); m.SetTexture("_BrushRelief", relief);
                m.SetFloat("_BakedBrush", 1); m.SetFloat("_Pastel", 0.32f); m.SetFloat("_DryBrush", 0.26f);
                m.SetFloat("_PaintVariation", 0.30f); m.SetFloat("_TemperatureVariation", 0.32f);
                m.SetFloat("_Impasto", 0.85f); m.SetFloat("_Bristles", 0.45f); m.SetFloat("_Canvas", 0.10f);
                m.SetFloat("_BrushLength", 1.15f); m.SetFloat("_AngleVariation", 0.65f);
                m.SetFloat("_ValueSteps", 8); m.SetFloat("_StepSoftness", 1); m.SetFloat("_Wrap", 0.25f);
                m.SetFloat("_Gloss", 0.25f); m.SetFloat("_Specular", 0.19f);
                m.SetColor("_ShadowColor", Hex("8B82A4")); m.SetColor("_LightColor", Hex("FFF0D3"));
                switch (m.name)
                {
                    case "Terracota": Set(m, "B76543", 1.2f, 54); m.SetFloat("_Pastel", 0.22f); break;
                    case "Amarillo ocre": Set(m, "DCA940", 0.8f, 85); m.SetFloat("_Pastel", 0.18f); break;
                    case "Tierra tostada": Set(m, "62412F", 2.5f, 20); m.SetFloat("_Pastel", 0.1f); m.SetFloat("_PaintVariation", 0.18f); break;
                    case "Verde oliva": Set(m, "718168", 1.1f, 15); break;
                    case "Lino crudo": Set(m, "E6D5BA", 1.4f, 40); m.SetFloat("_Pastel", 0.22f); m.SetFloat("_Specular", 0.12f); m.SetFloat("_Canvas", 0.35f); break;
                    case "Mesa de nogal": Set(m, "865742", 1.4f, 4); m.SetFloat("_Pastel", 0.15f); break;
                    case "Limón cadmio": Set(m, "E5BA4E", 1.1f, 25); m.SetFloat("_Pastel", 0.20f); break;
                    case "Cerámica azul": Set(m, "537F91", 1.3f, 15); break;
                    case "Mar verdoso": Set(m, "648C95", 0.4f, 0); m.SetFloat("_BrushLength", 1.6f); m.SetFloat("_AngleVariation", 0.2f); m.SetFloat("_Pastel", 0.15f); break;
                    case "Espuma": Set(m, "D2D5C2", 0.6f, 0); m.SetFloat("_Unlit", 0.5f); m.SetFloat("_Pastel", 0.2f); break;
                    case "Cielo azul gris":
                        m.SetColor("_BaseColor", Hex("D9EBFF"));
                        m.SetFloat("_BrushScale", 0.25f); m.SetFloat("_BrushAngle", 32); m.SetFloat("_BrushLength", 1.25f);
                        m.SetFloat("_PaintVariation", 0.32f); m.SetFloat("_TemperatureVariation", 0.32f);
                        m.SetFloat("_Pastel", 0.18f); m.SetFloat("_Impasto", 0.65f); m.SetFloat("_DryBrush", 0.16f); break;
                    case "Blanco de nubes": Set(m, "DAD5C5", 0.3f, 15); m.SetFloat("_Unlit", 1); m.SetFloat("_Pastel", 0.18f); m.SetFloat("_Impasto", 0.65f); m.SetFloat("_PaintVariation", 0.23f); break;
                    case "Costa distante": Set(m, "839C9D", 0.35f, 12); m.SetFloat("_Pastel", 0.25f); break;
                    case "Acantilado": Set(m, "AAA17C", 0.4f, 35); break;
                    case "Terraza de piedra": Set(m, "AA9783", 1, 15); m.SetFloat("_Pastel", 0.22f); break;
                }
                EditorUtility.SetDirty(m);
            }
        }
        static void Set(Material m, string color, float scale, float angle)
        { m.SetColor("_BaseColor", Hex(color)); m.SetFloat("_BrushScale", scale); m.SetFloat("_BrushAngle", angle); }
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var color); return color; }

        [MenuItem("Tools/Oil Painting/Rebake impasto textures", priority = 40)]
        public static void Bake()
        {
            Directory.CreateDirectory("Assets/OilPainting/Textures");
            var height = new float[Size * Size]; var fine = new float[height.Length];
            var pigment = new float[height.Length]; var temperature = new float[height.Length]; var dry = new float[height.Length];
            for (int i = 0; i < height.Length; i++) { height[i] = 0.2f; pigment[i] = 0.5f; temperature[i] = 0.5f; }
            var random = new System.Random(91827);
            // Layer order is intentional: individual loaded strokes cover the previous paint.
            for (int stroke = 0; stroke < 1600; stroke++)
            {
                float cx = Next(random, 0, Period), cy = Next(random, 0, Period);
                float length = Next(random, 0.24f, 0.9f), width = Next(random, 0.045f, 0.16f);
                float angle = Next(random, -0.6f, 0.6f) + Mathf.Sin(cx * 1.5f + cy * 1.1f) * 0.25f;
                if (stroke % 7 == 0) { length *= 0.55f; angle += 0.7f; width *= 1.3f; }
                float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
                float value = Next(random, 0.12f, 0.88f), warmth = Next(random, 0.1f, 0.9f);
                float load = Next(random, 0.25f, 0.7f), phase = Next(random, 0, 20);
                float curve = Next(random, -0.065f, 0.065f), fibers = Next(random, 85, 145);
                int extent = Mathf.CeilToInt((length + width * 2) * Size / Period);
                int centerX = Mathf.FloorToInt(cx * Size / Period), centerY = Mathf.FloorToInt(cy * Size / Period);
                for (int y = centerY - extent; y <= centerY + extent; y++)
                for (int x = centerX - extent; x <= centerX + extent; x++)
                {
                    float dx = (x + 0.5f) * Period / Size - cx, dy = (y + 0.5f) * Period / Size - cy;
                    float along = c * dx + s * dy;
                    float across = -s * dx + c * dy - curve * Mathf.Sin(along / length * 2.1f + phase);
                    float u = along / length;
                    if (Mathf.Abs(u) >= 1) continue;
                    float taper = Mathf.Pow(1 - Mathf.Abs(u), 0.22f);
                    float ragged = 1 + Mathf.Sin(u * 17 + phase) * 0.07f + Mathf.Sin(u * 41 + phase * 2) * 0.025f;
                    float side = Mathf.Abs(across) / (width * taper * ragged);
                    if (side >= 1) continue;
                    float mask = Smooth(1, 0.78f, side) * Smooth(1, 0.92f, Mathf.Abs(u));
                    float bristle = Mathf.Sin(across * fibers + Mathf.Sin(across * 43 + phase) * 1.4f + u * 1.7f + phase);
                    bristle = bristle * 0.5f + 0.5f;
                    float broken = Mathf.Sin(u * 21 + across * 61 + phase) * Mathf.Sin(across * 217 + phase);
                    float scraped = Smooth(0.5f, 0.95f, Mathf.Abs(u)) * Mathf.Max(0, broken) * 0.7f;
                    mask *= 1 - scraped;
                    float body = load * (0.75f + Mathf.Sqrt(Mathf.Max(0, 1 - side * side)) * 0.25f);
                    // Rolled paint along the stroke edge and a ragged loaded tip.
                    float edge = Mathf.Exp(-Mathf.Pow((side - 0.80f) * 13, 2)) * 0.10f;
                    int index = ((y % Size + Size) % Size) * Size + (x % Size + Size) % Size;
                    height[index] = Mathf.Lerp(height[index], body + edge, mask);
                    fine[index] = Mathf.Lerp(fine[index], (bristle - 0.5f) * 0.10f * (1 - side * 0.3f), mask);
                    pigment[index] = Mathf.Lerp(pigment[index], Mathf.Clamp01(value + u * 0.06f + (bristle - 0.5f) * 0.15f), mask);
                    temperature[index] = Mathf.Lerp(temperature[index], warmth, mask);
                    dry[index] = Mathf.Lerp(dry[index], Mathf.Clamp01(bristle * 0.5f + edge * 3 + scraped), mask);
                }
            }
            var paintPixels = new Color32[height.Length]; var reliefPixels = new Color32[height.Length];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                int l = y * Size + (x + Size - 1) % Size, r = y * Size + (x + 1) % Size;
                int b = ((y + Size - 1) % Size) * Size + x, t = ((y + 1) % Size) * Size + x;
                float slope = Size / Period * 0.075f;
                paintPixels[i] = new Color(height[i], pigment[i], temperature[i], dry[i]);
                reliefPixels[i] = new Color(0.5f + (height[r] - height[l]) * slope * 0.25f,
                    0.5f + (height[t] - height[b]) * slope * 0.25f,
                    0.5f + (fine[r] - fine[l]) * slope * 0.25f,
                    0.5f + (fine[t] - fine[b]) * slope * 0.25f);
            }
            Write(PaintPath, paintPixels); Write(ReliefPath, reliefPixels);
        }
        static float Next(System.Random r, float a, float b) => Mathf.Lerp(a, b, (float)r.NextDouble());
        static float Smooth(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); }
        static void Write(string path, Color32[] pixels)
        {
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            image.SetPixels32(pixels); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Repeat; importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true; importer.anisoLevel = 4; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false; importer.maxTextureSize = Size; importer.SaveAndReimport();
        }
    }
}
