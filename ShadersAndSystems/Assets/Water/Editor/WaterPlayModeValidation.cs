using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Water.Editor
{
    [InitializeOnLoad]
    public static class WaterPlayModeValidation
    {
        const string Pending = "Water.PhysicsValidation.Pending";
        const string StopAfter = "Water.PhysicsValidation.StopAfter";
        static double started = -1;
        static Vector3 raftStart;
        static WaterBuoyantBody passiveBody;
        static bool trackingMotion;
        static Vector3 referenceUp, passiveStart;
        static float minimumY, maximumY, maximumRocking, maximumDrift;

        static WaterPlayModeValidation() => EditorApplication.update += Tick;

        [MenuItem("Tools/Water/Validate flotation and wakes in Play")]
        public static void Start()
        {
            Directory.CreateDirectory("Logs/WaterValidation");
            File.Delete("Logs/WaterValidation/flotation-result.txt");
            started = -1;
            trackingMotion = false;
            SessionState.SetBool(Pending, true);
            SessionState.SetBool(StopAfter, !EditorApplication.isPlaying);
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (started < 0)
            {
                started = Time.timeAsDouble;
                var raft = UnityEngine.Object.FindAnyObjectByType<WaterDemoFloater>();
                raftStart = raft ? raft.transform.position : Vector3.zero;
                foreach (var body in UnityEngine.Object.FindObjectsByType<WaterBuoyantBody>(FindObjectsInactive.Exclude))
                    if (body.name == "Floating crate") passiveBody = body;
                return;
            }
            if (Time.timeAsDouble - started > 3 && passiveBody)
            {
                Vector3 p = passiveBody.transform.position;
                if (!trackingMotion)
                {
                    trackingMotion = true;
                    minimumY = maximumY = p.y;
                    referenceUp = passiveBody.transform.up;
                    passiveStart = p;
                    maximumRocking = maximumDrift = 0;
                }
                minimumY = Mathf.Min(minimumY, p.y);
                maximumY = Mathf.Max(maximumY, p.y);
                maximumRocking = Mathf.Max(maximumRocking, Vector3.Angle(referenceUp, passiveBody.transform.up));
                maximumDrift = Mathf.Max(maximumDrift, new Vector2(p.x - passiveStart.x, p.z - passiveStart.z).magnitude);
            }
            if (Time.timeAsDouble - started < 12) return;
            try
            {
                var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
                var bodies = UnityEngine.Object.FindObjectsByType<WaterBuoyantBody>(FindObjectsInactive.Exclude);
                var raft = UnityEngine.Object.FindAnyObjectByType<WaterDemoFloater>();
                if (!water || bodies.Length < 3 || !raft) throw new InvalidOperationException("Missing floating demo objects.");
                foreach (var buoyancy in bodies)
                {
                    var body = buoyancy.GetComponent<Rigidbody>();
                    float error = Mathf.Abs(body.position.y - water.HeightAt(body.position));
                    if (!buoyancy.IsSubmerged || error > 0.9f || float.IsNaN(body.position.y) || body.linearVelocity.sqrMagnitude > 100)
                        throw new InvalidOperationException("Unstable flotation: " + buoyancy.name + ", height error " + error);
                    if (Vector3.Dot(buoyancy.transform.up, Vector3.up) < 0.5f)
                        throw new InvalidOperationException("Floating body capsized: " + buoyancy.name);
                }
                Vector3 displacement = raft.transform.position - raftStart;
                displacement.y = 0;
                if (displacement.magnitude < 0.5f) throw new InvalidOperationException("The raft did not move.");
                if (water.ActiveRippleCount < 1 || water.ActiveRippleCount > WaterSurface.MaxRipples)
                    throw new InvalidOperationException("Moving objects did not emit bounded ripple events.");
                if (!trackingMotion || maximumY - minimumY < 0.025f || maximumRocking < 1 || maximumDrift < 0.005f)
                    throw new InvalidOperationException("Passive object did not bob, rock and drift with the gentle waves: " +
                        (maximumY - minimumY) + " m, " + maximumRocking + " degrees, " + maximumDrift + " m drift.");
                var camera = Camera.main;
                camera.transform.position = new Vector3(0, 7, -9);
                camera.transform.LookAt(new Vector3(0, 0, 4));
                WaterEditorTools.Capture(camera, Path.GetFullPath("Logs/WaterValidation/Toon-floating-live.png"));
                File.WriteAllText("Logs/WaterValidation/flotation-result.txt",
                    "PASS: three rigidbodies remain buoyant and upright after 12 seconds.\n" +
                    "Raft moved " + displacement.magnitude.ToString("F2") + " m; active segments: " + water.ActiveRippleCount + "/24.\n" +
                    "Passive crate: " + (maximumY - minimumY).ToString("F3") + " m bob range, " + maximumRocking.ToString("F2") +
                    " degrees rocking, " + maximumDrift.ToString("F3") + " m wave drift (after settling).\n");
                Debug.Log("Water flotation and wake validation passed.");
            }
            catch (Exception exception)
            {
                File.WriteAllText("Logs/WaterValidation/flotation-result.txt", "FAIL: " + exception.Message);
                Debug.LogException(exception);
            }
            finally
            {
                SessionState.SetBool(Pending, false);
                if (SessionState.GetBool(StopAfter, false)) EditorApplication.isPlaying = false;
            }
        }
    }
}
