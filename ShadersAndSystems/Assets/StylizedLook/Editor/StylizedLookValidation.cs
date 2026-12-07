using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>Render checks for the look system: every profile, debug view and outline must be visible.</summary>
    public static class StylizedLookValidation
    {
        static readonly int OutlineParams = Shader.PropertyToID("_LookOutlineParams");

        [MenuItem("Tools/Stylized Look/Validate and capture", priority = 60)]
        public static void ValidateAndCapture()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<StylizedLookController>();
            var camera = Camera.main;
            if (!controller || !camera) throw new InvalidOperationException("Open the StylizedLook scene first.");
            string folder = Path.GetFullPath("Logs/LookValidation"); Directory.CreateDirectory(folder);
            var report = new StringBuilder();

            var shader = Shader.Find(StylizedLookTools.ShaderName);
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Stylized Lit is not supported on this platform.");
            var probe = new Material(shader);
            for (int pass = 0; pass < probe.passCount; pass++) ShaderUtil.CompilePass(probe, pass, true);
            UnityEngine.Object.DestroyImmediate(probe);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    throw new InvalidOperationException("Stylized Lit: " + message.message + " (line " + message.line + ")");
            report.AppendLine("PASS: Stylized Lit compiled (" + shader.passCount + " passes).");

            int active = controller.ActiveIndex, quality = QualitySettings.GetQualityLevel();
            int debug = StylizedLookController.DebugView;
            try
            {
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    string tier = QualitySettings.names[q];
                    var images = new Color32[controller.profiles.Length][];
                    for (int i = 0; i < controller.profiles.Length; i++)
                    {
                        controller.SetProfile(i, true);
                        images[i] = Capture(camera, $"{folder}/{tier}-{i + 1}-{controller.profiles[i].name}.png");
                        if (Average(images[i]) < 8) throw new InvalidOperationException("Profile rendered black: " + controller.profiles[i].name);
                    }
                    for (int a = 0; a < images.Length; a++)
                    for (int b = a + 1; b < images.Length; b++)
                    {
                        float d = Difference(images[a], images[b]);
                        if (d < 6) throw new InvalidOperationException($"Profiles {a + 1} and {b + 1} look identical ({d:0.0}).");
                    }
                    report.AppendLine($"PASS [{tier}]: {images.Length} profiles rendered and are visually distinct.");

                    controller.SetProfile(0, true);
                    var baseline = images[0];
                    string[] views = { "", "lighting", "values", "ramp", "albedo" };
                    for (int v = 1; v < views.Length; v++)
                    {
                        StylizedLookController.DebugView = v;
                        var image = Capture(camera, $"{folder}/{tier}-debug-{views[v]}.png");
                        if (Difference(baseline, image) < 2) throw new InvalidOperationException("Debug view had no effect: " + views[v]);
                    }
                    StylizedLookController.DebugView = 0;
                    report.AppendLine($"PASS [{tier}]: lighting, values, ramp and albedo review views render.");

                    var outlineParams = Shader.GetGlobalVector(OutlineParams);
                    Shader.SetGlobalVector(OutlineParams, new Vector4(0, outlineParams.y, outlineParams.z, outlineParams.w));
                    var noOutline = Capture(camera, $"{folder}/{tier}-no-outline.png");
                    Shader.SetGlobalVector(OutlineParams, outlineParams);
                    float outline = Difference(baseline, noOutline);
                    if (outline < 0.3f) throw new InvalidOperationException("Outlines were not visible.");
                    report.AppendLine($"PASS [{tier}]: outlines visible (mean difference {outline:0.00}).");

                    controller.PreviewBlend(0, 2, 0.5f);
                    var half = Capture(camera, $"{folder}/{tier}-blend-day-night.png");
                    float toDay = Difference(half, images[0]), toNight = Difference(half, images[2]);
                    if (toDay < 2 || toNight < 2) throw new InvalidOperationException("Profile blend did not produce an intermediate look.");
                    report.AppendLine($"PASS [{tier}]: day/night blend is intermediate ({toDay:0.0} / {toNight:0.0}).");
                }
                File.WriteAllText(folder + "/result.txt", report.ToString());
                Debug.Log("Stylized Look validation passed:\n" + report);
            }
            finally
            {
                StylizedLookController.DebugView = debug;
                QualitySettings.SetQualityLevel(quality, true);
                controller.SetProfile(active, true);
            }
        }

        public static void ValidateBatch()
        {
            try
            {
                EditorSceneManager.OpenScene(StylizedLookDemoBuilder.ScenePath);
                ValidateAndCapture();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Batch entry: rebuild the demo, validate, and exit with a status code.</summary>
        public static void BuildAndValidateBatch()
        {
            try
            {
                StylizedLookDemoBuilder.BuildDemo();
                StylizedLookDemoBuilder.ResetProfiles();
                EditorSceneManager.OpenScene(StylizedLookDemoBuilder.ScenePath);
                ValidateAndCapture();
                EditorSceneManager.SaveOpenScenes();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static float Average(Color32[] image)
        {
            long sum = 0; foreach (var c in image) sum += c.r + c.g + c.b;
            return sum / (image.Length * 3f);
        }

        static float Difference(Color32[] a, Color32[] b)
        {
            long sum = 0; for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
            return sum / (a.Length * 3f);
        }

        static Color32[] Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var old = RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
                var pixels = image.GetPixels32(); UnityEngine.Object.DestroyImmediate(image);
                return pixels;
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(target); }
        }
    }
}
