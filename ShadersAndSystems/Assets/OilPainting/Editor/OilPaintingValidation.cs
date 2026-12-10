using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.OilPainting.Editor
{
    public static class OilPaintingValidation
    {
        [MenuItem("Tools/Oil Painting/Capture current scene", priority = 25)]
        public static void CaptureCurrent()
        {
            if (EditorApplication.isPlaying || !Camera.main) throw new InvalidOperationException("Open the scene and stop Play first.");
            string folder = Path.GetFullPath("Logs/OilPaintingValidation"); Directory.CreateDirectory(folder);
            Capture(Camera.main, folder + "/current.png");
            Debug.Log("Oil Painting: current scene captured in " + folder + "/current.png");
        }

        [MenuItem("Tools/Oil Painting/Build scene and validate", priority = 20)]
        public static void BuildAndValidate()
        {
            OilPaintingDemoBuilder.Build();
            if (EditorSceneManager.GetActiveScene().path == OilPaintingDemoBuilder.ScenePath) Validate();
        }

        [MenuItem("Tools/Oil Painting/Validate and capture", priority = 30)]
        public static void Validate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before validating.");
            if (EditorSceneManager.GetActiveScene().path != OilPaintingDemoBuilder.ScenePath)
                throw new InvalidOperationException("Open OilPainting.unity first.");
            string folder = Path.GetFullPath("Logs/OilPaintingValidation"); Directory.CreateDirectory(folder);
            string resultPath = folder + "/result.txt";
            File.WriteAllText(resultPath, "Validation running\n");
            var shader = Shader.Find("ShadersAndSystems/Oil Paint");
            var report = new StringBuilder();
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Oil Paint is not supported.");
            var probe = new Material(shader);
            try { for (int p = 0; p < probe.passCount; p++) ShaderUtil.CompilePass(probe, p, true); }
            finally { UnityEngine.Object.DestroyImmediate(probe); }

            var camera = Camera.main;
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            int quality = QualitySettings.GetQualityLevel();
            var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/OilPainting/Demo/Materials" });
            var materials = new Material[guids.Length]; var original = new Vector4[guids.Length];
            var pastel = new float[guids.Length]; var baked = new float[guids.Length];
            for (int i = 0; i < guids.Length; i++)
            {
                materials[i] = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[i]));
                var m = materials[i];
                original[i] = new Vector4(m.GetFloat("_Impasto"), m.GetFloat("_PaintVariation"), m.GetFloat("_TemperatureVariation"), m.GetFloat("_BrushScale"));
                pastel[i] = m.GetFloat("_Pastel"); baked[i] = m.GetFloat("_BakedBrush");
                if (baked[i] > 0.5f)
                {
                    foreach (string property in new[] { "_BrushMap", "_BrushRelief" })
                    {
                        var texture = m.GetTexture(property);
                        if (!texture) throw new InvalidOperationException(m.name + ": missing " + property);
                        var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
                        if (!importer || importer.sRGBTexture || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Repeat)
                            throw new InvalidOperationException(m.name + ": invalid linear/mip/repeat brush import.");
                    }
                }
            }
            try
            {
                for (int tier = 0; tier < QualitySettings.names.Length; tier++)
                {
                    QualitySettings.SetQualityLevel(tier, true);
                    string name = QualitySettings.names[tier];
                    var painted = Capture(camera, folder + "/" + name + "-painting.png");
                    long sum = 0; int magenta = 0;
                    foreach (var c in painted) { sum += c.r + c.g + c.b; if (c.r > 240 && c.b > 240 && c.g < 20) magenta++; }
                    if (sum / (painted.Length * 3f) < 15 || magenta > painted.Length / 100)
                        throw new InvalidOperationException(name + ": black or error shader render.");
                    foreach (var m in materials) m.SetFloat("_Impasto", 0);
                    var flat = Capture(camera, folder + "/" + name + "-no-relief.png");
                    float relief = Difference(painted, flat);
                    Restore(materials, original);
                    foreach (var m in materials) { m.SetFloat("_PaintVariation", 0); m.SetFloat("_TemperatureVariation", 0); }
                    var noPigment = Capture(camera, folder + "/" + name + "-no-pigment.png");
                    float pigment = Difference(painted, noPigment);
                    Restore(materials, original);
                    foreach (var m in materials) m.SetFloat("_BrushScale", m.GetFloat("_BrushScale") * 0.5f);
                    var large = Capture(camera, folder + "/" + name + "-large-brush.png");
                    float size = Difference(painted, large);
                    Restore(materials, original);
                    if (relief < 0.15f || pigment < 0.5f || size < 0.5f)
                        throw new InvalidOperationException($"Paint controls have no visible effect: {relief:F2}/{pigment:F2}/{size:F2}");
                    var repeated = Capture(camera, null);
                    float temporal = Difference(painted, repeated);
                    if (temporal > 0.05f) throw new InvalidOperationException("Stationary paint changed between frames: " + temporal);
                    report.AppendLine($"PASS [{name}]: visible relief ({relief:F2}), pigment ({pigment:F2}), brush size ({size:F2}), stable frames ({temporal:F3}).");
                    foreach (var m in materials) m.SetFloat("_Pastel", 0);
                    float pastelDifference = Difference(painted, Capture(camera, folder + "/" + name + "-no-pastel.png"));
                    for (int i = 0; i < materials.Length; i++) materials[i].SetFloat("_Pastel", pastel[i]);
                    if (pastelDifference < 0.2f) throw new InvalidOperationException(name + ": pastel pigment mixing had no effect.");
                    foreach (var m in materials) m.SetFloat("_BakedBrush", 0);
                    var fallback = Capture(camera, folder + "/" + name + "-procedural-fallback.png");
                    for (int i = 0; i < materials.Length; i++) materials[i].SetFloat("_BakedBrush", baked[i]);
                    float layered = Difference(painted, fallback);
                    if (layered < 1) throw new InvalidOperationException(name + ": layered brushes had no visible effect.");
                    report.AppendLine($"PASS [{name}]: linear mipmapped brush textures; pastel mixing ({pastelDifference:F2}); layered / procedural rendering ({layered:F2}).");
                }
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.position = new Vector3(0.4f, 2.8f, -4.8f);
                camera.transform.LookAt(new Vector3(-0.55f, 2.25f, 0.4f));
                Capture(camera, folder + "/detail.png");
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new InvalidOperationException(message.message + " at line " + message.line);
                report.AppendLine("PASS: Oil Paint compiled; dedicated scene and detail captured.");
                File.WriteAllText(resultPath, report.ToString());
                Debug.Log("Oil Painting validation passed:\n" + report);
            }
            catch (Exception e) { File.WriteAllText(resultPath, report + "FAIL: " + e); throw; }
            finally
            {
                Restore(materials, original);
                for (int i = 0; i < materials.Length; i++)
                { materials[i].SetFloat("_Pastel", pastel[i]); materials[i].SetFloat("_BakedBrush", baked[i]); }
                QualitySettings.SetQualityLevel(quality, true);
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }

        static void Restore(Material[] materials, Vector4[] values)
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i].SetFloat("_Impasto", values[i].x); materials[i].SetFloat("_PaintVariation", values[i].y);
                materials[i].SetFloat("_TemperatureVariation", values[i].z); materials[i].SetFloat("_BrushScale", values[i].w);
            }
        }
        static float Difference(Color32[] a, Color32[] b)
        {
            long sum = 0;
            for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            return sum / (a.Length * 3f);
        }
        static Color32[] Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1400, 1000, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var image = new Texture2D(1400, 1000, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1400, 1000), 0, 0); image.Apply();
                if (path != null) File.WriteAllBytes(path, image.EncodeToPNG());
                return image.GetPixels32();
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.DestroyImmediate(image); }
        }
        public static void BuildAndValidateBatch()
        {
            try { BuildAndValidate(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
