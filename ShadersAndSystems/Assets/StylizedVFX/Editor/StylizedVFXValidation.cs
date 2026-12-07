using System;
using System.IO;
using System.Linq;
using System.Text;
using ShadersAndSystems.Look;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.VFX.Editor
{
    /// <summary>Render and behaviour checks: effects visible in every mood, look-driven emission, shafts and mist.</summary>
    public static class StylizedVFXValidation
    {
        [MenuItem("Tools/Stylized VFX/Validate and capture", priority = 60)]
        public static void ValidateAndCapture()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<StylizedLookController>();
            var root = GameObject.Find("VFX");
            var camera = Camera.main;
            if (!controller || !root || !camera) throw new InvalidOperationException("Open the StylizedVFX scene first.");
            string folder = Path.GetFullPath("Logs/VFXValidation"); Directory.CreateDirectory(folder);
            var report = new StringBuilder();

            foreach (string name in new[] { StylizedVFXAssets.ParticleShader, StylizedVFXAssets.ShaftShader, StylizedVFXAssets.FogShader })
            {
                var shader = Shader.Find(name);
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported shader: " + name);
                var probe = new Material(shader); ShaderUtil.CompilePass(probe, 0, true); UnityEngine.Object.DestroyImmediate(probe);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new InvalidOperationException(name + ": " + message.message + " (line " + message.line + ")");
            }
            report.AppendLine("PASS: Stylized Particle, Light Shaft and Fog Card shaders compiled.");

            var effects = root.GetComponentsInChildren<StylizedEffect>(true);
            var fireflies = effects.First(e => e.preset && e.preset.followPracticalLights > 0.5f);
            var dust = effects.First(e => e.preset && e.preset.followSunlight > 0.5f);
            var shafts = root.GetComponentInChildren<LightShaftGroup>();
            var fogs = root.GetComponentsInChildren<FogCardVolume>();
            var fire = GameObject.Find("VFX/Campfire").transform;

            int active = controller.ActiveIndex, quality = QualitySettings.GetQualityLevel();
            var cameraPose = (camera.transform.position, camera.transform.rotation);
            try
            {
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    string tier = QualitySettings.names[q];
                    float dayFog = 0, mistFog = 0;
                    for (int i = 0; i < controller.profiles.Length; i++)
                    {
                        string profile = controller.profiles[i].name;
                        controller.SetProfile(i, true);
                        Prepare(root);
                        var on = Capture(camera, $"{folder}/{tier}-{profile}.png");
                        if (Angle(shafts.transform.forward, controller.sun.transform.forward) > 0.5f)
                            throw new InvalidOperationException("Light shafts are not aligned with the sun in " + profile);

                        root.SetActive(false);
                        var off = Capture(camera, $"{folder}/{tier}-{profile}-no-vfx.png");
                        root.SetActive(true);
                        Prepare(root);
                        float vfx = Difference(on, off);
                        if (vfx < 0.5f) throw new InvalidOperationException($"Effects were not visible in {profile} ({vfx:0.00}).");

                        // Same paused particle state for both captures: only the mist differs.
                        var withMist = Capture(camera, $"{folder}/{tier}-{profile}-mist-reference.png");
                        foreach (var fog in fogs) fog.gameObject.SetActive(false);
                        var noFog = Capture(camera, $"{folder}/{tier}-{profile}-no-mist.png");
                        foreach (var fog in fogs) { fog.gameObject.SetActive(true); fog.Rebuild(); }
                        float mist = Difference(withMist, noFog);
                        if (i == 0) dayFog = mist;
                        if (i == 3) mistFog = mist;

                        int flies = fireflies.System.particleCount, motes = dust.System.particleCount;
                        report.AppendLine($"[{tier}] {profile}: effects {vfx:0.00}, mist {mist:0.00}, fireflies {flies}, dust {motes}.");
                        if (i == 0 && (flies > 2 || motes < 10)) throw new InvalidOperationException("Day should show dust and no fireflies.");
                        if (i == 2 && (flies < 10 || motes > 2)) throw new InvalidOperationException("Night should show fireflies and no dust.");

                        if (q == QualitySettings.names.Length - 1)
                        {
                            camera.transform.SetPositionAndRotation(fire.position + new Vector3(3.2f, 1.6f, -3.4f), Quaternion.identity);
                            camera.transform.LookAt(fire.position + Vector3.up * 0.9f);
                            Capture(camera, $"{folder}/closeup-campfire-{profile}.png");
                            var chimney = GameObject.Find("VFX/Chimney smoke");
                            if (chimney)
                            {
                                camera.transform.position = chimney.transform.position + new Vector3(-6, 0.5f, -9);
                                camera.transform.LookAt(chimney.transform.position + Vector3.up * 2.5f);
                                Capture(camera, $"{folder}/closeup-chimney-{profile}.png");
                            }
                            camera.transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation);
                        }
                    }
                    if (mistFog <= dayFog * 1.5f) throw new InvalidOperationException($"Mist did not thicken with the misty look ({dayFog:0.00} -> {mistFog:0.00}).");
                    report.AppendLine($"PASS [{tier}]: all moods render effects; shafts follow the sun; fireflies at night only; dust in sunlight only; mist {dayFog:0.00} -> {mistFog:0.00}.");
                }
                File.WriteAllText(folder + "/result.txt", report.ToString());
                Debug.Log("Stylized VFX validation passed:\n" + report);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation);
                QualitySettings.SetQualityLevel(quality, true);
                controller.SetProfile(active, true);
            }
        }

        static void Prepare(GameObject root)
        {
            foreach (var shaft in root.GetComponentsInChildren<LightShaftGroup>()) shaft.Rebuild();
            foreach (var fog in root.GetComponentsInChildren<FogCardVolume>()) fog.Rebuild();
            foreach (var effect in root.GetComponentsInChildren<StylizedEffect>())
            {
                effect.Apply();
                effect.System.Simulate(5, true, true);
            }
        }

        public static void ValidateBatch()
        {
            try
            {
                EditorSceneManager.OpenScene(StylizedVFXDemoBuilder.ScenePath);
                ValidateAndCapture();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void BuildAndValidateBatch()
        {
            try
            {
                StylizedVFXDemoBuilder.BuildDemo();
                EditorSceneManager.OpenScene(StylizedVFXDemoBuilder.ScenePath);
                ValidateAndCapture();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static float Angle(Vector3 a, Vector3 b) => Vector3.Angle(a, b);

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
