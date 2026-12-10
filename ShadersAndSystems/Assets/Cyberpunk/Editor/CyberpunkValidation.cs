using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    public static class CyberpunkValidation
    {
        public const string Output = "Logs/CyberpunkValidation";
        [MenuItem("Tools/Cyberpunk/Validate and capture", priority = 81)]
        public static void ValidateAndCapture()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != CyberpunkDemoBuilder.ScenePath)
                throw new InvalidOperationException("Open the Cyberpunk scene first.");
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            try
            {
                var camera = Camera.main;
                var reflection = UnityEngine.Object.FindAnyObjectByType<CyberpunkReflection>();
                if (!camera || !reflection || !RenderSettings.skybox) throw new InvalidOperationException("Missing camera, reflection or sky.");
                foreach (string name in new[] { "Night Sky", "Neon", "Wet Road", "Atmosphere" })
                {
                    var shader = Shader.Find("ShadersAndSystems/Cyberpunk/" + name);
                    if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported shader: " + name);
                    var material = new Material(shader); ShaderUtil.CompilePass(material, 0, true); UnityEngine.Object.DestroyImmediate(material);
                    foreach (var error in ShaderUtil.GetShaderMessages(shader))
                        if (error.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                            throw new InvalidOperationException(name + ": " + error.message + " at line " + error.line);
                }
                report.AppendLine("PASS: four Cyberpunk shaders compile on the active graphics API.");
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>())
                    foreach (var m in r.sharedMaterials)
                        if (!m || !m.shader || !m.shader.isSupported) throw new InvalidOperationException("Missing material: " + r.name);
                var particles = UnityEngine.Object.FindObjectsByType<ParticleSystem>();
                foreach (var system in particles) { system.Simulate(8, true, true); system.Pause(); }
                reflection.RenderReflection(camera);
                var image = Capture(camera, Output + "/Cyberpunk.png");
                float average = image.Average(c => (c.r + c.g + c.b) / 3f);
                int errors = image.Count(c => c.r > 245 && c.b > 245 && c.g < 10);
                if (average < 8 || errors > image.Length / 100) throw new InvalidOperationException("Black render or magenta error shader.");
                report.AppendLine($"PASS: main render is visible (mean {average:F1}/255); no magenta error surfaces.");
                // Reflection must visibly affect the road; this also catches black render targets.
                reflection.road.SetPropertyBlock(null);
                var unreflected = Capture(camera, Output + "/Cyberpunk-no-reflection.png", false);
                long difference = 0;
                for (int i = 0; i < image.Length; i++) difference += Math.Abs(image[i].r - unreflected[i].r) + Math.Abs(image[i].g - unreflected[i].g) + Math.Abs(image[i].b - unreflected[i].b);
                float reflectionDifference = difference / (image.Length * 3f);
                if (reflectionDifference < 0.2f) throw new InvalidOperationException("Planar reflection has no visible effect: " + reflectionDifference);
                report.AppendLine($"PASS: wet-road reflection changes rendered pixels ({reflectionDifference:F2}/255).");
                reflection.RenderReflection(camera);
                Vector3 position = camera.transform.position; Quaternion rotation = camera.transform.rotation;
                try
                {
                    camera.transform.position = new Vector3(-2.5f, 2.4f, 8.5f);
                    camera.transform.LookAt(new Vector3(-0.8f, 3.6f, 25));
                    reflection.RenderReflection(camera); Capture(camera, Output + "/Cyberpunk-detail.png");
                    camera.transform.position = new Vector3(0, 5, -10);
                    camera.transform.LookAt(new Vector3(-2, 25, 60));
                    reflection.RenderReflection(camera); Capture(camera, Output + "/Cyberpunk-skyline.png");
                }
                finally { camera.transform.SetPositionAndRotation(position, rotation); reflection.RenderReflection(camera); }
                if (particles.Length < 4 || particles.Any(p => p.particleCount == 0)) throw new InvalidOperationException("Missing rain, mist or steam particles.");
                report.AppendLine("PASS: rain, low mist and two steam emitters produce particles; detail and skyline rendered.");
                foreach (var system in particles) system.Play();
                File.Delete(Output + "/error.txt");
                File.WriteAllText(Output + "/result.txt", report.ToString());
                Debug.Log("Cyberpunk validation passed:\n" + report);
            }
            catch (Exception e) { File.WriteAllText(Output + "/result.txt", report + "FAIL: " + e); Debug.LogException(e); throw; }
        }
        public static Color32[] Capture(Camera camera, string path, bool updateReflection = true)
        {
            var target = RenderTexture.GetTemporary(1600, 1000, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var output = RenderTexture.GetTemporary(1600, 1000, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var old = RenderTexture.active;
            bool oldSrgb = GL.sRGBWrite;
            var image = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            try
            {
                camera.aspect = 1.6f;
                if (updateReflection) UnityEngine.Object.FindAnyObjectByType<CyberpunkReflection>()?.RenderReflection(camera);
                VolumeManager.instance.ResetMainStack();
                VolumeManager.instance.Update(camera.transform, camera.GetUniversalAdditionalCameraData().volumeLayerMask);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(target, output);
                RenderTexture.active = output; image.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG()); return image.GetPixels32();
            }
            finally { camera.ResetAspect(); GL.sRGBWrite = oldSrgb; RenderTexture.active = old; RenderTexture.ReleaseTemporary(target); RenderTexture.ReleaseTemporary(output); UnityEngine.Object.DestroyImmediate(image); }
        }
        public static void BuildAndValidateBatch()
        {
            try { CyberpunkDemoBuilder.Build(); ValidateAndCapture(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
