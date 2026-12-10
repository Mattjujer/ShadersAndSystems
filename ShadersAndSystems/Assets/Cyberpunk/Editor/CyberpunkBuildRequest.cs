using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    // Explicit local requests let an already-open Unity editor build/capture without a second editor process.
    // No command is run unless this project-local marker is deliberately written.
    [InitializeOnLoad]
    public static class CyberpunkBuildRequest
    {
        const string Request = "Temp/Cyberpunk.request";
        static CyberpunkBuildRequest() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim(); File.Delete(Request);
            try
            {
                if (command == "build") { CyberpunkDemoBuilder.Build(); CyberpunkValidation.ValidateAndCapture(); }
                else if (command == "neon") { NeonSignIntegration.InstallAndSave(); NeonSignValidation.ValidateAndCapture(); }
                else if (command == "reload-neon")
                {
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the scene before reloading neon validation.");
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(CyberpunkDemoBuilder.ScenePath);
                    NeonSignValidation.ValidateAndCapture();
                }
                else if (command == "validate-neon") NeonSignValidation.ValidateAndCapture();
                else if (command == "play") CyberpunkPlayValidation.Start();
                else if (command == "capture") CyberpunkValidation.ValidateAndCapture();
            }
            catch (Exception e) { Directory.CreateDirectory(CyberpunkValidation.Output); File.WriteAllText(CyberpunkValidation.Output + "/error.txt", e.ToString()); Debug.LogException(e); }
        }
    }
}
