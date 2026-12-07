using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShadersAndSystems.Water.Editor
{
    public static class WaterIllustratedStyle
    {
        [MenuItem("Tools/Water/Apply illustrated surface style")]
        public static void Apply()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play before applying the illustrated style.");
            if (SceneManager.GetActiveScene().path!="Assets/Scenes/WaterToon.unity")
            {
                if (SceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveOpenScenes();
                EditorSceneManager.OpenScene("Assets/Scenes/WaterToon.unity");
            }
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            if (!water || !water.material) throw new InvalidOperationException("WaterToon has no water material.");
            Undo.RecordObject(water.material,"Apply illustrated water style");
            // Preserve every authored color and all wave/interaction settings.
            water.material.SetFloat("_SurfaceGlintStrength",0.85f);
            water.material.SetFloat("_ContactRimStrength",0.85f);
            water.material.SetFloat("_DepthBlend",0.8f);
            EditorUtility.SetDirty(water.material); AssetDatabase.SaveAssets();
            Selection.activeGameObject = water.gameObject;
            Debug.Log("Illustrated water style applied; existing palette and physics preserved.");
        }

        [MenuItem("Tools/Water/Capture illustrated surface style")]
        public static void Capture()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Capture outside Play mode.");
            var water = UnityEngine.Object.FindAnyObjectByType<WaterSurface>();
            var camera = Camera.main;
            if (!water || !camera) throw new InvalidOperationException("Open WaterToon first.");
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            float? time = water.EditorPreviewTime;
            int quality = QualitySettings.GetQualityLevel();
            float rim = water.material.GetFloat("_ContactRimStrength"), glints = water.material.GetFloat("_SurfaceGlintStrength");
            string folder = Path.GetFullPath("Logs/WaterValidation/Illustrated"); Directory.CreateDirectory(folder);
            string result = folder+"/result.txt"; File.Delete(result);
            try
            {
                for (int q=0;q<QualitySettings.names.Length;q++)
                {
                    QualitySettings.SetQualityLevel(q,true);
                    water.EditorPreviewTime = 3.25f; water.RefreshSurface();
                    camera.transform.position = new Vector3(13,17,5);
                    camera.transform.LookAt(new Vector3(18,0,18));
                    string prefix = folder+"/"+QualitySettings.names[q];
                    var top = WaterEditorTools.Capture(camera,prefix+"-shore.png");
                    water.material.SetFloat("_ContactRimStrength",0);
                    var noRim = WaterEditorTools.Capture(camera,prefix+"-rim-disabled.png");
                    water.material.SetFloat("_ContactRimStrength",rim);
                    if (Difference(top,noRim)<0.025f) throw new InvalidOperationException("Graphic contact/shore rim is not visible.");
                    camera.transform.position = new Vector3(0,13,-8);
                    camera.transform.LookAt(new Vector3(0,0,2));
                    var surface = WaterEditorTools.Capture(camera,prefix+"-surface.png");
                    water.material.SetFloat("_SurfaceGlintStrength",0);
                    var noGlints = WaterEditorTools.Capture(camera,prefix+"-glints-disabled.png");
                    water.material.SetFloat("_SurfaceGlintStrength",glints);
                    if (Difference(surface,noGlints)<0.003f) throw new InvalidOperationException("Illustrated surface glints are not visible.");
                    water.EditorPreviewTime = 5.25f; water.RefreshSurface();
                    WaterEditorTools.Capture(camera,prefix+"-surface-later.png");
                    File.AppendAllText(result,QualitySettings.names[q]+": PASS; graphic rims and sparse glints visible against disabled baselines.\n");
                }
            }
            finally
            {
                water.material.SetFloat("_ContactRimStrength",rim); water.material.SetFloat("_SurfaceGlintStrength",glints);
                water.EditorPreviewTime = time; water.RefreshSurface();
                QualitySettings.SetQualityLevel(quality,true);
                camera.transform.SetPositionAndRotation(position,rotation);
            }
        }
        static float Difference(Color32[] a,Color32[] b)
        {
            long difference = 0;
            for (int i=0;i<a.Length;i++) difference+=Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);
            return difference/(a.Length*3f);
        }
    }
}
