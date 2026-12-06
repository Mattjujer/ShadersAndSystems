using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Sky.Editor
{
    [InitializeOnLoad]
    public static class SkyPlayModeValidation
    {
        const string Pending = "SkyToons.ValidatePlay";
        static int phase;
        static double start;
        static float sourceCoverage, previousPhase;
        static Vector4 previousWind;
        static string sourceMaterial;
        static ToonSkyController controller;
        static bool stopWhenDone;
        static SkyPlayModeValidation() => EditorApplication.update += Update;

        [MenuItem("Tools/Sky Toons/Validate weather in Play")]
        public static void Run()
        {
            if (!UnityEngine.Object.FindAnyObjectByType<ToonSkyController>()) throw new InvalidOperationException("Open SkyToons first.");
            Directory.CreateDirectory(Path.GetFullPath("Logs/SkyValidation"));
            File.Delete(Path.GetFullPath("Logs/SkyValidation/play-result.txt"));
            SessionState.SetBool(Pending,true);
            SessionState.SetBool(Pending+".stop",!EditorApplication.isPlaying);
            phase = 0;
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }
        static void Update()
        {
            if (!SessionState.GetBool(Pending,false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (phase == 0)
                {
                    controller = UnityEngine.Object.FindAnyObjectByType<ToonSkyController>();
                    if (!controller || !controller.RuntimeMaterial) return;
                    stopWhenDone = SessionState.GetBool(Pending+".stop",true);
                    sourceMaterial = EditorJsonUtility.ToJson(controller.presets[0].skyMaterial);
                    sourceCoverage = controller.presets[0].skyMaterial.GetFloat("_Coverage");
                    if (controller.RuntimeMaterial == controller.presets[0].skyMaterial) throw new InvalidOperationException("Weather modified a shared material.");
                    controller.SelectWeather(0,true); controller.transitionSeconds = 1;
                    controller.SelectWeather(3); start = EditorApplication.timeSinceStartup; phase = 1;
                }
                else if (phase == 1 && EditorApplication.timeSinceStartup-start > 0.45)
                {
                    float value = controller.RuntimeMaterial.GetFloat("_Coverage");
                    if (value <= controller.presets[0].coverage || value >= controller.presets[3].coverage)
                        throw new InvalidOperationException("Weather did not interpolate cloud coverage.");
                    phase = 2;
                }
                else if (phase == 2 && EditorApplication.timeSinceStartup-start > 2)
                {
                    int count = controller.rain.LiveParticles;
                    if (count <= 0 || count > ToonRainSystem.ParticleLimit) throw new InvalidOperationException("Rain did not emit within its budget.");
                    string folder = Path.GetFullPath("Logs/SkyValidation"); Directory.CreateDirectory(folder);
                    SkyToonsEditor.Capture(Camera.main,folder+"/Rainy-live.png");
                    controller.SelectWeather(0,true); start = EditorApplication.timeSinceStartup; phase = 3;
                }
                else if (phase == 3 && EditorApplication.timeSinceStartup-start > ToonRainSystem.Lifetime+0.4)
                {
                    if (controller.rain.LiveParticles != 0) throw new InvalidOperationException("Rain did not expire after returning to Sunny.");
                    if (!Mathf.Approximately(sourceCoverage,controller.presets[0].skyMaterial.GetFloat("_Coverage")))
                        throw new InvalidOperationException("The preset material changed during Play.");
                    int budget = QualitySettings.GetQualityLevel() == 0 ? ToonSkyController.MobileSteps : ToonSkyController.PCSteps;
                    if (controller.RuntimeMaterial.GetFloat("_StepCount") != budget) throw new InvalidOperationException("Cloud step budget is incorrect.");
                    int maximum = QualitySettings.GetQualityLevel() == 0 ? ToonSkyController.MobileMaximumSteps : ToonSkyController.PCMaximumSteps;
                    if (controller.RuntimeMaterial.GetFloat("_MaxSteps") != maximum) throw new InvalidOperationException("Adaptive cloud step limit is incorrect.");
                    previousWind = controller.RuntimeMaterial.GetVector("_WindOffset");
                    previousPhase = controller.RuntimeMaterial.GetFloat("_MorphPhase");
                    controller.windSpeedMultiplier = controller.deformationSpeedMultiplier = 0;
                    start = EditorApplication.timeSinceStartup; phase = 4;
                }
                else if (phase == 4 && EditorApplication.timeSinceStartup-start>0.4)
                {
                    if ((controller.RuntimeMaterial.GetVector("_WindOffset")-previousWind).sqrMagnitude>0.0001f ||
                        Mathf.Abs(controller.RuntimeMaterial.GetFloat("_MorphPhase")-previousPhase)>0.0001f)
                        throw new InvalidOperationException("A frozen animation clock moved or jumped.");
                    controller.amountMultiplier = 0; controller.sizeMultiplier = 1.25f;
                    start = EditorApplication.timeSinceStartup; phase = 5;
                }
                else if (phase == 5 && EditorApplication.timeSinceStartup-start>0.2)
                {
                    if (controller.RuntimeMaterial.GetFloat("_CloudAmount")!=0 ||
                        !Mathf.Approximately(controller.RuntimeMaterial.GetFloat("_CloudSize"),1.25f))
                        throw new InvalidOperationException("Live cloud controls did not reach the runtime material.");
                    controller.amountMultiplier = controller.deformationSpeedMultiplier = 1;
                    previousPhase = controller.RuntimeMaterial.GetFloat("_MorphPhase");
                    start = EditorApplication.timeSinceStartup; phase = 6;
                }
                else if (phase == 6 && EditorApplication.timeSinceStartup-start>0.5)
                {
                    if ((controller.RuntimeMaterial.GetVector("_WindOffset")-previousWind).sqrMagnitude>0.0001f ||
                        controller.RuntimeMaterial.GetFloat("_MorphPhase")<=previousPhase)
                        throw new InvalidOperationException("Deformation could not run with stopped wind.");
                    previousPhase = controller.RuntimeMaterial.GetFloat("_MorphPhase");
                    controller.windSpeedMultiplier = 2; controller.deformationSpeedMultiplier = 0;
                    start = EditorApplication.timeSinceStartup; phase = 7;
                }
                else if (phase == 7 && EditorApplication.timeSinceStartup-start>0.4)
                {
                    if ((controller.RuntimeMaterial.GetVector("_WindOffset")-previousWind).sqrMagnitude<0.01f ||
                        Mathf.Abs(controller.RuntimeMaterial.GetFloat("_MorphPhase")-previousPhase)>0.0001f)
                        throw new InvalidOperationException("Wind could not run with frozen shape evolution.");
                    if (sourceMaterial!=EditorJsonUtility.ToJson(controller.presets[0].skyMaterial))
                        throw new InvalidOperationException("Live controls modified the preset material.");
                    controller.amountMultiplier = controller.sizeMultiplier = controller.windSpeedMultiplier = controller.deformationSpeedMultiplier = 1;
                    File.WriteAllText(Path.GetFullPath("Logs/SkyValidation/play-result.txt"),
                        "PASS: smooth weather transitions, isolated material, rain budget/expiry, quality step limits, live amount/size controls, independent wind/deformation clocks and speed changes without clock jumps.\n");
                    Debug.Log("SkyToons Play validation passed."); Finish();
                }
            }
            catch (Exception e) { File.WriteAllText(Path.GetFullPath("Logs/SkyValidation/play-result.txt"),"FAIL: "+e.Message); Debug.LogException(e); Finish(); }
        }
        static void Finish()
        {
            SessionState.SetBool(Pending,false); phase = 0;
            if (stopWhenDone) EditorApplication.isPlaying = false;
        }
    }
}
