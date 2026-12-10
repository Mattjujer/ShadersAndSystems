using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    [InitializeOnLoad]
    public static class CyberpunkPlayValidation
    {
        const string Pending = "Cyberpunk.PlayValidation";
        static double started = -1;
        static int firstFrame;
        static string error;
        static CyberpunkPlayValidation()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (SessionState.GetBool(Pending, false) && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)) error = message;
            };
        }
        [MenuItem("Tools/Cyberpunk/Validate animation in Play", priority = 82)]
        public static void Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != CyberpunkDemoBuilder.ScenePath)
                throw new InvalidOperationException("Open Cyberpunk first.");
            Directory.CreateDirectory(CyberpunkValidation.Output);
            started = -1; error = null; SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }
        static void Tick()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (started < 0) { started = EditorApplication.timeSinceStartup; firstFrame = Time.frameCount; return; }
            if (EditorApplication.timeSinceStartup - started < 6 || Time.frameCount - firstFrame < 8) return;
            try
            {
                if (error != null) throw new InvalidOperationException("Runtime log: " + error);
                var reflection = UnityEngine.Object.FindAnyObjectByType<CyberpunkReflection>();
                var block = new MaterialPropertyBlock(); reflection.road.GetPropertyBlock(block);
                var texture = block.GetTexture("_CyberReflectionTexture") as RenderTexture;
                if (!texture || !texture.IsCreated() || GL.invertCulling || reflection.source.targetTexture)
                    throw new InvalidOperationException("Reflection did not update or leaked render state.");
                var systems = UnityEngine.Object.FindObjectsByType<ParticleSystem>();
                if (systems.Length < 4 || systems.Any(p => !p.isPlaying || p.particleCount == 0))
                    throw new InvalidOperationException("An atmosphere emitter stopped during Play.");
                CyberpunkValidation.Capture(Camera.main, CyberpunkValidation.Output + "/Cyberpunk-live.png");
                File.WriteAllText(CyberpunkValidation.Output + "/play-result.txt",
                    $"PASS: {Time.frameCount - firstFrame} frames in Play; planar reflection updates, render state restored, four particle systems alive; no runtime errors.\n");
                Debug.Log("Cyberpunk Play validation passed.");
            }
            catch (Exception e) { File.WriteAllText(CyberpunkValidation.Output + "/play-result.txt", "FAIL: " + e); Debug.LogException(e); }
            finally { SessionState.SetBool(Pending, false); EditorApplication.isPlaying = false; started = -1; }
        }
    }
}
