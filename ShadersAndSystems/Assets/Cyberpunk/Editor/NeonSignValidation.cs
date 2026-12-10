using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    public static class NeonSignValidation
    {
        [MenuItem("Tools/Cyberpunk/Validate editable neon signs", priority = 84)]
        public static void ValidateAndCapture()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run the editing checks outside Play.");
            Directory.CreateDirectory(CyberpunkValidation.Output);
            var signs = UnityEngine.Object.FindObjectsByType<NeonSign>();
            if (signs.Length < 8) throw new InvalidOperationException("Expected eight editable Cyberpunk signs.");
            // Typed snapshots preserve live Unity object references across restores.
            var snapshots = signs.Select(s => (s.text, s.color, s.intensity, s.mode, s.speed, s.minimumBrightness, s.dutyCycle)).ToArray();
            var materialSnapshots = signs.Select(s => s.neonMaterial).Distinct().ToDictionary(m => m, m => EditorJsonUtility.ToJson(m));
            var hero = signs.First(s => s.text == "AFTER HOURS");
            var neighbour = signs.First(s => s != hero && s.neonMaterial == hero.neonMaterial);
            var report = new StringBuilder();
            try
            {
                foreach (var sign in signs) sign.Refresh();
                Assert(hero.GeneratedMesh && hero.GeneratedMesh.GetIndexCount(0) > 0, "Main sign has no lettering mesh.");
                Color neighbourEmission = Emission(neighbour, 0);
                hero.SetText("CAFÉ 2077\nOpen all night");
                hero.SetColor(new Color(1, 0.2f, 0.05f)); hero.SetIntensity(5);
                Assert(hero.GeneratedMesh.GetIndexCount(0) > 0, "Edited Unicode/multiline text has no visible geometry.");
                Assert(((Vector4)(Emission(hero, 0) - hero.CurrentEmission)).sqrMagnitude < 0.000001f, "HDR emission was converted twice.");
                Assert(((Vector4)(Emission(neighbour, 0) - neighbourEmission)).sqrMagnitude < 0.000001f, "Editing one sign changed a neighbouring sign.");
                Assert(hero.GeneratedMesh.bounds.size.x < Mathf.Max(hero.textSize.x, hero.frameSize.x) + 0.2f, "Edited text escaped the layout box.");
                report.AppendLine("PASS: editable multiline text with accents/lowercase; layout fits; shared-material neighbours stay independent.");
                foreach (NeonMode mode in Enum.GetValues(typeof(NeonMode)))
                {
                    hero.mode = mode; hero.speed = 1; hero.minimumBrightness = 0.07f; hero.dutyCycle = 0.6f;
                    float min = float.MaxValue, max = float.MinValue;
                    for (int i = 0; i < 150; i++)
                    {
                        float time = i * 0.113f;
                        float value = hero.SampleBrightness(time);
                        Assert(!float.IsNaN(value) && value >= 0 && value <= 1, mode + " produced an invalid brightness.");
                        Assert(value == hero.SampleBrightness(time), "Animation is not deterministic.");
                        min = Mathf.Min(min, value); max = Mathf.Max(max, value);
                        hero.PreviewAtTime(time);
                        foreach (var binding in hero.linkedLights)
                        {
                            Assert(binding.light, "A saved light binding is missing.");
                            Assert(Mathf.Abs(binding.light.intensity - binding.gain * hero.intensity * value) < 0.001f, mode + " light and emission are out of sync.");
                            Assert(((Vector4)(binding.light.color - hero.color)).sqrMagnitude < 0.000001f, "Linked light did not follow the sign color.");
                        }
                    }
                    if (mode == NeonMode.Constant) Assert(min == 1 && max == 1, "Constant mode is not steady.");
                    else if (mode == NeonMode.Off) Assert(min == 0 && max == 0, "Off mode is still emitting.");
                    else Assert(max - min > 0.15f, mode + " has no visible variation.");
                    report.AppendLine($"PASS: {mode} [{min:F2}..{max:F2}], deterministic animation and synchronized linked lights.");
                }
                hero.mode = NeonMode.Flicker; hero.minimumBrightness = 0.9f;
                for (int i = 0; i < 100; i++) Assert(hero.SampleBrightness(i * 0.137f) >= 0.9f, "Flicker ignored the minimum brightness control.");
                hero.mode = NeonMode.Constant;
                hero.SetIntensity(0); Assert(Emission(hero, 0).maxColorComponent <= 0.001f, "Zero intensity still emits light.");
                Assert(hero.linkedLights.All(b => b.light.intensity == 0), "Zero intensity did not turn linked lights off.");
                hero.SetIntensity(5); hero.SetText("");
                Assert(hero.GeneratedMesh.GetIndexCount(0) == 0 && hero.GeneratedMesh.GetIndexCount(1) > 0, "Empty text did not leave a valid frame.");
                // Adding a glyph can rebuild the shared font atlas; every other sign must refresh its UVs.
                foreach (var sign in signs) sign.Refresh();
                foreach (var pair in materialSnapshots) Assert(EditorJsonUtility.ToJson(pair.Key) == pair.Value, "A shared material asset was modified.");
                var ambience = UnityEngine.Object.FindAnyObjectByType<CyberpunkAmbience>();
                var controlled = signs.SelectMany(s => s.linkedLights).Select(b => b.light).ToArray();
                Assert(ambience.flickeringLights.All(l => !controlled.Contains(l)), "Legacy ambience still controls a sign's light.");
                report.AppendLine("PASS: zero intensity, empty text, shared atlas refresh and light ownership; material assets unchanged.");
                Restore();
                var camera = Camera.main;
                CyberpunkValidation.Capture(camera, CyberpunkValidation.Output + "/Neon-signs.png");
                Vector3 position = camera.transform.position; Quaternion rotation = camera.transform.rotation;
                try
                {
                    camera.transform.position = new Vector3(-2.5f, 2.4f, 8.5f); camera.transform.LookAt(new Vector3(-0.8f, 3.6f, 25));
                    CyberpunkValidation.Capture(camera, CyberpunkValidation.Output + "/Neon-detail.png");
                    hero.SetText("CAFÉ 2077\nOPEN ALL NIGHT"); hero.SetColor(new Color(1, 0.22f, 0.07f)); hero.SetIntensity(8);
                    CyberpunkValidation.Capture(camera, CyberpunkValidation.Output + "/Neon-edited.png");
                }
                finally { camera.transform.SetPositionAndRotation(position, rotation); }
                report.AppendLine("PASS: original scene and edited-text/color example rendered.");
                File.WriteAllText(CyberpunkValidation.Output + "/neon-result.txt", report.ToString());
                File.Delete(CyberpunkValidation.Output + "/error.txt");
                Debug.Log("Neon validation passed:\n" + report);
            }
            catch (Exception e) { File.WriteAllText(CyberpunkValidation.Output + "/neon-result.txt", report + "FAIL: " + e); throw; }
            finally { Restore(); }
            void Restore()
            {
                for (int i = 0; i < signs.Length; i++)
                {
                    var saved = snapshots[i]; var sign = signs[i];
                    sign.text = saved.text; sign.color = saved.color; sign.intensity = saved.intensity;
                    sign.mode = saved.mode; sign.speed = saved.speed; sign.minimumBrightness = saved.minimumBrightness;
                    sign.dutyCycle = saved.dutyCycle; sign.Refresh();
                }
                foreach (var sign in signs) sign.Refresh();
            }
        }
        static Color Emission(NeonSign sign, int slot)
        {
            var block = new MaterialPropertyBlock(); sign.GetComponent<Renderer>().GetPropertyBlock(block, slot);
            return (Color)block.GetVector("_Color");
        }
        static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
