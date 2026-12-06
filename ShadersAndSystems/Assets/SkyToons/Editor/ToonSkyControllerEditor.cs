using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Sky.Editor
{
    [CustomEditor(typeof(ToonSkyController))]
    public sealed class ToonSkyControllerEditor : UnityEditor.Editor
    {
        bool setup, distribution, appearance = true, lighting;
        public override void OnInspectorGUI()
        {
            var controller = (ToonSkyController)target;
            serializedObject.Update();
            EditorGUILayout.LabelField("SkyToons / Control del cielo",EditorStyles.boldLabel);
            if (controller.presets == null || controller.presets.Length == 0) { DrawDefaultInspector(); return; }
            string[] names = new string[controller.presets.Length];
            for (int i=0;i<names.Length;i++) names[i] = controller.presets[i] ? controller.presets[i].displayName : "Sin preset";
            int selected = EditorGUILayout.Popup("Clima",controller.SelectedPreset,names);
            if (selected != controller.SelectedPreset)
            {
                Undo.RecordObject(controller,"Cambiar clima"); controller.SelectWeather(selected);
                EditorUtility.SetDirty(controller);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("transitionSeconds"),new GUIContent("Transicion (s)"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Multiplicadores durante Play",EditorStyles.boldLabel);
            string[] globalNames = {"amountMultiplier","sizeMultiplier","windSpeedMultiplier","deformationSpeedMultiplier","showControls"};
            string[] globalLabels = {"Cantidad (multiplicador)","Tamano (multiplicador)","Desplazamiento","Deformacion","Mostrar panel en Play"};
            for (int i=0;i<globalNames.Length;i++)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(globalNames[i]),new GUIContent(globalLabels[i]));
            serializedObject.ApplyModifiedProperties();
            var preset = controller.presets[Mathf.Clamp(controller.SelectedPreset,0,controller.presets.Length-1)];
            if (!preset) return;
            var weather = new SerializedObject(preset);
            weather.Update();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preset activo / cambios guardados",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            appearance = EditorGUILayout.Foldout(appearance,"Nubes, forma y movimiento",true);
            if (appearance)
            {
                string[] cloudNames = {"amount","size","bottom","thickness","scale","deformation","deformationSpeed","edgeSoftness","shadowStrength"};
                string[] cloudLabels = {"Grupos visibles (0-1)","Tamano del cuerpo","Altura de la capa (m)","Espesor vertical (m)","Escala / separacion","Intensidad de deformacion","Velocidad de deformacion","Suavidad del contorno","Contraste de sombras"};
                for (int i=0;i<cloudNames.Length;i++)
                    EditorGUILayout.PropertyField(weather.FindProperty("clouds").FindPropertyRelative(cloudNames[i]),new GUIContent(cloudLabels[i]));
                EditorGUILayout.PropertyField(weather.FindProperty("coverage"),new GUIContent("Cobertura / union"));
                EditorGUILayout.PropertyField(weather.FindProperty("density"),new GUIContent("Densidad / opacidad"));
                EditorGUILayout.PropertyField(weather.FindProperty("wind"),new GUIContent("Viento X/Z (m/s)"));
                EditorGUILayout.HelpBox("Cantidad retira grupos completos. Tamano cambia su cuerpo; escala cambia tambien las separaciones. Velocidad de deformacion y viento son independientes.",MessageType.Info);
            }
            lighting = EditorGUILayout.Foldout(lighting,"Colores, sol, ambiente, niebla y lluvia",true);
            if (lighting)
            {
                string[] namesOfFields = {"zenith","horizon","ground","cloudLight","cloudShadow","sunColor","sunVisibility","sunRotation","sunIntensity","ambientColor","fogColor","fogDensity","rainRate"};
                string[] labels = {"Cielo alto","Horizonte","Bajo el horizonte","Luz de las nubes","Sombra de las nubes","Color del sol","Visibilidad del sol","Rotacion del sol","Intensidad del sol","Luz ambiente","Color de niebla","Densidad de niebla","Cantidad de lluvia"};
                for (int i=0;i<namesOfFields.Length;i++) EditorGUILayout.PropertyField(weather.FindProperty(namesOfFields[i]),new GUIContent(labels[i]));
            }
            bool changed = EditorGUI.EndChangeCheck();
            weather.ApplyModifiedProperties();
            if (changed)
            {
                if (!Application.isPlaying) ToonSkyController.ConfigureMaterial(preset);
                controller.SelectWeather(controller.SelectedPreset,true);
                EditorUtility.SetDirty(preset);
                if (!Application.isPlaying) EditorUtility.SetDirty(preset.skyMaterial);
                SceneView.RepaintAll();
            }
            distribution = EditorGUILayout.Foldout(distribution,"Distribucion compartida / regenerar",true);
            if (distribution)
            {
                var settings = SkyToonsEditor.Distribution();
                var data = new SerializedObject(settings); data.Update();
                EditorGUILayout.PropertyField(data.FindProperty("seed"),new GUIContent("Semilla"));
                EditorGUILayout.PropertyField(data.FindProperty("groupCount"),new GUIContent("Grupos disponibles"));
                EditorGUILayout.PropertyField(data.FindProperty("minimumSeparation"),new GUIContent("Separacion minima"));
                data.ApplyModifiedProperties();
                EditorGUILayout.HelpBox("Estos tres valores requieren regenerar. La textura se comparte entre climas. Si no entran los grupos, reduci cantidad o separacion. Los demas controles son inmediatos.",MessageType.Info);
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                    if (GUILayout.Button("Regenerar distribucion de nubes"))
                    {
                        try { SkyToonsEditor.RebakeCloudVolume(); }
                        catch (System.InvalidOperationException e)
                        {
                            EditorUtility.DisplayDialog("No se pudo distribuir las nubes",e.Message+"\nReduci la cantidad o la separacion minima. La textura anterior se conserva.","Aceptar");
                        }
                    }
            }
            setup = EditorGUILayout.Foldout(setup,"Referencias de la escena",true);
            if (setup)
            {
                serializedObject.Update();
                foreach (string name in new[]{"presets","sun","rain"}) EditorGUILayout.PropertyField(serializedObject.FindProperty(name),true);
                serializedObject.ApplyModifiedProperties();
            }
        }
    }
}
