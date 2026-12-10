using System;
using System.IO;
using System.Collections.Generic;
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
        static readonly Dictionary<NeonSign, Vector2> neonRanges = new Dictionary<NeonSign, Vector2>();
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
            if (started < 0)
            {
                started = EditorApplication.timeSinceStartup; firstFrame = Time.frameCount; neonRanges.Clear();
                foreach (var sign in UnityEngine.Object.FindObjectsByType<NeonSign>()) neonRanges.Add(sign, new Vector2(1, 0));
                return;
            }
            foreach (var sign in neonRanges.Keys.ToArray())
            {
                if (!sign) continue;
                var range = neonRanges[sign];
                neonRanges[sign] = new Vector2(Mathf.Min(range.x, sign.CurrentBrightness), Mathf.Max(range.y, sign.CurrentBrightness));
                foreach (var binding in sign.linkedLights)
                    if (binding.light && Mathf.Abs(binding.light.intensity - binding.gain * sign.intensity * sign.CurrentBrightness) > 0.01f)
                        error = "A neon sign and its linked light became desynchronized.";
            }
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
                if (neonRanges.Count < 8) throw new InvalidOperationException("Editable neon signs did not survive scene serialization.");
                foreach (var pair in neonRanges)
                {
                    if (!pair.Key.GeneratedMesh || pair.Key.GeneratedMesh.vertexCount == 0)
                        throw new InvalidOperationException("A neon lettering mesh was not recreated in Play.");
                    if (pair.Key.mode != NeonMode.Constant && pair.Key.mode != NeonMode.Off && pair.Value.y - pair.Value.x < 0.05f)
                        throw new InvalidOperationException(pair.Key.name + " did not animate in Play.");
                }
                CyberpunkValidation.Capture(Camera.main, CyberpunkValidation.Output + "/Cyberpunk-live.png");
                File.WriteAllText(CyberpunkValidation.Output + "/play-result.txt",
                    $"PASS: {Time.frameCount - firstFrame} frames in Play; planar reflection updates, render state restored, four particle systems alive; eight editable neon signs with synchronized animated lights; no runtime errors.\n");
                Debug.Log("Cyberpunk Play validation passed.");
            }
            catch (Exception e) { File.WriteAllText(CyberpunkValidation.Output + "/play-result.txt", "FAIL: " + e); Debug.LogException(e); }
            finally { SessionState.SetBool(Pending, false); EditorApplication.isPlaying = false; started = -1; }
        }
    }
}
