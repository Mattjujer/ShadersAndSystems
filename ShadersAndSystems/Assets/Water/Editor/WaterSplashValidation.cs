using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Water.Editor
{
    [InitializeOnLoad]
    public static class WaterSplashValidation
    {
        const string Pending = "Water.SplashValidation.Pending";
        const string StopAfter = "Water.SplashValidation.StopAfter";
        static int phase;
        static double phaseStarted;
        static WaterSurface water;
        static WaterSplashSystem splashes;
        static Rigidbody crate, raft;
        static WaterDemoFloater motor;
        static bool motorWasEnabled;
        static int impactBaseline, sprayBaseline, sprayAtStop, systemCount;
        static float impactVisibility, sprayVisibility;

        static WaterSplashValidation() => EditorApplication.update += Tick;

        [MenuItem("Tools/Water/Validate toon splashes in Play")]
        public static void Start()
        {
            Directory.CreateDirectory("Logs/WaterValidation");
            File.Delete("Logs/WaterValidation/splash-result.txt");
            phase = 0;
            SessionState.SetBool(Pending, true);
            SessionState.SetBool(StopAfter, !EditorApplication.isPlaying);
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (phase == 0)
                {
                    water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
                    splashes = water ? water.splashes : null;
                    motor = UnityEngine.Object.FindAnyObjectByType<WaterDemoFloater>();
                    if (!water || !splashes || !motor) throw new InvalidOperationException("Install toon splashes in WaterDemo first.");
                    motorWasEnabled = motor.enabled;
                    raft = motor.GetComponent<Rigidbody>();
                    crate = GameObject.Find("Floating crate")?.GetComponent<Rigidbody>();
                    if (!crate) throw new InvalidOperationException("Missing demo crate.");
                    systemCount = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude).Length;
                    Advance(1);
                    return;
                }
                double elapsed = Time.timeAsDouble - phaseStarted;
                if (phase == 1 && elapsed > 3.5)
                {
                    if (splashes.TotalSprayBursts != 0) throw new InvalidOperationException("Calm floating/autopilot produced fast spray.");
                    impactBaseline = splashes.TotalImpactBursts;
                    motor.enabled = false;
                    raft.linearVelocity = Vector3.zero;
                    crate.position = new Vector3(-1.5f, water.transform.position.y + 2.5f, 0);
                    crate.rotation = Quaternion.identity;
                    crate.angularVelocity = Vector3.zero;
                    crate.linearVelocity = Vector3.down * 2.5f;
                    Advance(2);
                }
                else if (phase == 2)
                {
                    if (splashes.TotalImpactBursts > impactBaseline) Advance(3);
                    else if (elapsed > 2) throw new InvalidOperationException("Falling crate did not produce an impact splash.");
                }
                else if (phase == 3 && elapsed > 0.12)
                {
                    if (splashes.TotalImpactBursts != impactBaseline + 1)
                        throw new InvalidOperationException("A single water entry emitted repeated splash bursts.");
                    impactVisibility = CaptureVisibility("Toon-impact-splash", new Vector3(3.5f, 3, -5), new Vector3(-1.5f, 0.3f, 0));
                    if (impactVisibility < 0.005f) throw new InvalidOperationException("Impact particles existed but were not visible.");
                    sprayBaseline = splashes.TotalSprayBursts;
                    raft.position = new Vector3(1, water.HeightAt(new Vector3(1, 0, 3)) + 0.1f, 3);
                    raft.rotation = Quaternion.identity;
                    raft.angularVelocity = Vector3.zero;
                    raft.linearVelocity = Vector3.forward * 3.4f;
                    Advance(4);
                }
                else if (phase == 4)
                {
                    Vector3 velocity = raft.linearVelocity;
                    raft.linearVelocity = new Vector3(0, velocity.y, 3.4f);
                    if (elapsed < 0.65) return;
                    if (splashes.TotalSprayBursts < sprayBaseline + 2)
                        throw new InvalidOperationException("Fast raft did not emit bow spray.");
                    sprayVisibility = CaptureVisibility("Toon-fast-spray", new Vector3(5, 2.8f, 0), raft.position + Vector3.forward * 0.5f);
                    if (sprayVisibility < 0.003f) throw new InvalidOperationException("Fast spray was not visible.");
                    sprayAtStop = splashes.TotalSprayBursts;
                    raft.linearVelocity = new Vector3(0, raft.linearVelocity.y, 0);
                    Advance(5);
                }
                else if (phase == 5 && elapsed > WaterSplashSystem.MaximumLifetime + 0.3f)
                {
                    if (splashes.TotalSprayBursts != sprayAtStop) throw new InvalidOperationException("Spray continued after stopping the raft.");
                    if (splashes.LiveParticleCount != 0) throw new InvalidOperationException("Splash particles did not expire.");
                    for (int i = 0; i < 20; i++) splashes.EmitImpact(new Vector3(0, 0, 1), 6, 0.6f);
                    if (splashes.LiveParticleCount > WaterSplashSystem.MaximumParticles ||
                        splashes.CurrentFrameEmissions > WaterSplashSystem.MaximumEmissionsPerFrame)
                        throw new InvalidOperationException("Splash pool/frame budget was exceeded.");
                    if (UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude).Length != systemCount)
                        throw new InvalidOperationException("Splash events created extra particle systems.");
                    Advance(6);
                }
                else if (phase == 6 && elapsed > WaterSplashSystem.MaximumLifetime + 0.3f)
                {
                    if (splashes.LiveParticleCount != 0 || splashes.PeakParticleCount > WaterSplashSystem.MaximumParticles)
                        throw new InvalidOperationException("Stress particles leaked or exceeded the pool.");
                    File.WriteAllText("Logs/WaterValidation/splash-result.txt",
                        "PASS: one burst on water entry; visible impact droplets verified against hidden-particle baseline.\n" +
                        "Fast raft: bow spray visible; calm movement and stopping do not emit spray.\n" +
                        "Budget: peak " + splashes.PeakParticleCount + "/128 live particles; frame emissions capped at 64; systems remain " + systemCount + ".\n" +
                        "Cleanup: all particles expire after stopping and after a 20-impact stress burst.\n");
                    Debug.Log("Water toon splash validation passed.");
                    Finish();
                }
            }
            catch (Exception exception)
            {
                File.WriteAllText("Logs/WaterValidation/splash-result.txt", "FAIL: " + exception.Message);
                Debug.LogException(exception);
                Finish();
            }
        }

        static void Advance(int next) { phase = next; phaseStarted = Time.timeAsDouble; }

        static float CaptureVisibility(string name, Vector3 position, Vector3 target)
        {
            var camera = Camera.main;
            camera.transform.position = position;
            camera.transform.LookAt(target);
            var visible = WaterEditorTools.Capture(camera, Path.GetFullPath("Logs/WaterValidation/" + name + ".png"));
            var renderer = splashes.GetComponent<ParticleSystemRenderer>();
            renderer.enabled = false;
            Color32[] hidden;
            try { hidden = WaterEditorTools.Capture(camera, Path.GetFullPath("Logs/WaterValidation/" + name + "-hidden.png")); }
            finally { renderer.enabled = true; }
            long difference = 0;
            for (int i = 0; i < visible.Length; i++)
                difference += Math.Abs(visible[i].r - hidden[i].r) + Math.Abs(visible[i].g - hidden[i].g) + Math.Abs(visible[i].b - hidden[i].b);
            return difference / (visible.Length * 3f);
        }

        static void Finish()
        {
            SessionState.SetBool(Pending, false);
            if (motor) motor.enabled = motorWasEnabled;
            if (SessionState.GetBool(StopAfter, false)) EditorApplication.isPlaying = false;
        }
    }
}
