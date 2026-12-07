using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace ShadersAndSystems.Water.Editor
{
    public static class WaterFoamValidation
    {
        [MenuItem("Tools/Water/Validate contact geometry")]
        public static void Validate()
        {
            string results=Path.GetFullPath("Logs/WaterValidation/ContactRegression/result.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(results)); File.Delete(results);
            foreach (string name in new[]{"ShadersAndSystems/Water Toon","ShadersAndSystems/Water"})
            {
                var shader = Shader.Find(name);
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported shader: "+name);
                var material = new Material(shader);
                try { ShaderUtil.CompilePass(material,0,true); }
                finally { UnityEngine.Object.DestroyImmediate(material); }
                foreach (var error in ShaderUtil.GetShaderMessages(shader))
                    if (error.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new InvalidOperationException(error.message);
            }
            int samples = ValidateMeshes();
            Capture();
            File.WriteAllText(Path.GetFullPath("Logs/WaterValidation/ContactRegression/result.txt"),
                "PASS: both water shaders compiled; "+samples+" actual mesh/water-plane intersections verified for rotated, nonuniformly scaled spheres, boxes, cylinders and capsules under a transformed parent.\n"+
                "Unknown meshes fall back to rendered depth; PC/Mobile views captured for Shore rockTest at two wave times and for the realistic shader.\n");
        }
        static int ValidateMeshes()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            int samples = 0;
            try
            {
                var parent = new GameObject("Contact geometry validation");
                SceneManager.MoveGameObjectToScene(parent,scene);
                parent.transform.SetPositionAndRotation(new Vector3(7,-0.3f,5),Quaternion.Euler(11,28,8));
                parent.transform.localScale = new Vector3(1.15f,0.9f,1.3f);
                foreach (var type in new[]{PrimitiveType.Sphere,PrimitiveType.Cube,PrimitiveType.Cylinder,PrimitiveType.Capsule})
                {
                    var body = GameObject.CreatePrimitive(type);
                    SceneManager.MoveGameObjectToScene(body,scene);
                    body.transform.SetParent(parent.transform,false);
                    body.transform.localRotation = Quaternion.Euler(29,41,17);
                    body.transform.localScale = new Vector3(3.6f,2.8f,2.2f);
                    var contact = body.AddComponent<WaterFoamContact>();
                    if (!contact.Geometry(out var matrix,out var shape,out _,out var capsule) || shape==WaterFoamContact.ContactShape.DepthOnly)
                        throw new InvalidOperationException("Primitive geometry was not detected: "+type);
                    var mesh = body.GetComponent<MeshFilter>().sharedMesh;
                    var vertices = mesh.vertices; var indices = mesh.triangles;
                    int bodySamples = 0;
                    for (int i=0;i<indices.Length;i+=3)
                    for (int edge=0;edge<3;edge++)
                    {
                        Vector3 a = body.transform.TransformPoint(vertices[indices[i+edge]]);
                        Vector3 b = body.transform.TransformPoint(vertices[indices[i+(edge+1)%3]]);
                        if (a.y*b.y>=0 || Mathf.Abs(a.y-b.y)<0.00001f) continue;
                        Vector3 world = Vector3.Lerp(a,b,a.y/(a.y-b.y));
                        Vector3 q = matrix.MultiplyPoint3x4(world);
                        float error;
                        if (shape==WaterFoamContact.ContactShape.Box) error = Mathf.Abs(Mathf.Max(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z))-1);
                        else if (shape==WaterFoamContact.ContactShape.Cylinder)
                            error = Mathf.Abs(Mathf.Max(new Vector2(q.x,q.z).magnitude-1,Mathf.Abs(q.y)-1));
                        else
                        {
                            if (shape==WaterFoamContact.ContactShape.Capsule) q.y-=Mathf.Clamp(q.y,-capsule.x,capsule.x);
                            error = Mathf.Abs(q.magnitude-1);
                        }
                        if (error>0.065f) throw new InvalidOperationException(type+" contour disagrees with its actual mesh: "+error);
                        bodySamples++;
                    }
                    if (bodySamples<8) throw new InvalidOperationException("Insufficient mesh/water intersections for "+type);
                    samples+=bodySamples;
                    // A custom mesh must never silently inherit the old circular footprint.
                    var custom = UnityEngine.Object.Instantiate(mesh); custom.name = "Irregular custom test rock";
                    body.GetComponent<MeshFilter>().sharedMesh = custom;
                    contact.Geometry(out _,out var fallback,out _,out _);
                    if (fallback!=WaterFoamContact.ContactShape.DepthOnly) throw new InvalidOperationException("Unknown mesh used an approximate circle.");
                    UnityEngine.Object.DestroyImmediate(body); UnityEngine.Object.DestroyImmediate(custom);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            return samples;
        }
        [MenuItem("Tools/Water/Capture contact foam regression")]
        public static void Capture()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            var camera = Camera.main;
            var rock = GameObject.Find("Shore rockTest");
            if (!water || !camera || !rock) throw new InvalidOperationException("Open WaterToon with Shore rockTest.");
            var center = rock.GetComponent<Renderer>().bounds.center;
            center.y = water.transform.position.y;
            string folder = Path.GetFullPath("Logs/WaterValidation/ContactRegression"); Directory.CreateDirectory(folder);
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            int quality = QualitySettings.GetQualityLevel(); float? time = water.EditorPreviewTime;
            var original = water.material;
            var realistic = new Material(original) { shader = Shader.Find("ShadersAndSystems/Water"),hideFlags = HideFlags.HideAndDontSave };
            try
            {
                for (int q=0;q<QualitySettings.names.Length;q++)
                {
                    QualitySettings.SetQualityLevel(q,true);
                    foreach (float t in new[]{3.25f,5.25f})
                    {
                        water.EditorPreviewTime = t; water.RefreshSurface();
                        camera.transform.position = center+new Vector3(4,5,-6);
                        camera.transform.LookAt(center);
                        string prefix = folder+"/"+QualitySettings.names[q]+"-"+t.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                        WaterEditorTools.Capture(camera,prefix+"-rock.png");
                        camera.transform.position = center+new Vector3(0,9,-0.1f);
                        camera.transform.LookAt(center);
                        WaterEditorTools.Capture(camera,prefix+"-top.png");
                    }
                    water.material = realistic; water.EditorPreviewTime = 3.25f; water.RefreshSurface();
                    WaterEditorTools.Capture(camera,folder+"/"+QualitySettings.names[q]+"-realistic-top.png");
                    water.material = original; water.RefreshSurface();
                }
            }
            finally
            {
                water.material = original; UnityEngine.Object.DestroyImmediate(realistic);
                camera.transform.SetPositionAndRotation(position,rotation);
                water.EditorPreviewTime = time; water.RefreshSurface(); QualitySettings.SetQualityLevel(quality,true);
            }
        }
    }
}
