using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Cyberpunk.Editor
{
    [CustomEditor(typeof(NeonSign)), CanEditMultipleObjects]
    public sealed class NeonSignEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Section("Texto y tamaño");
            Field("text", "Texto"); Field("textSize", "Área del texto (m)");
            Field("letterSpacing", "Espacio entre letras"); Field("lineSpacing", "Espacio entre líneas");
            Section("Color y brillo");
            Field("color", "Color"); Field("intensity", "Intensidad de emisión");
            Field("mode", "Modo");
            var mode = serializedObject.FindProperty("mode");
            if (mode.hasMultipleDifferentValues || (NeonMode)mode.enumValueIndex != NeonMode.Constant && (NeonMode)mode.enumValueIndex != NeonMode.Off)
            {
                Field("speed", "Velocidad"); Field("minimumBrightness", "Brillo mínimo"); Field("seed", "Variación / semilla");
                if (mode.hasMultipleDifferentValues || (NeonMode)mode.enumValueIndex == NeonMode.Blink) Field("dutyCycle", "Tiempo encendido");
            }
            Field("scanlines", "Líneas de pantalla");
            Field("previewInEditor", "Animar en el editor");
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("En edición se muestra encendido para facilitar los cambios. Activá la vista previa para ver el parpadeo. El modo Off siempre apaga el cartel.", MessageType.Info);
            Section("Marco"); Field("showFrame", "Mostrar marco");
            if (serializedObject.FindProperty("showFrame").boolValue || serializedObject.FindProperty("showFrame").hasMultipleDifferentValues)
            {
                Field("frameSize", "Tamaño (m)"); Field("frameOffset", "Desplazamiento");
                Field("frameThickness", "Grosor"); Field("frameDepth", "Separación detrás del texto"); Field("frameIntensity", "Brillo relativo");
            }
            Section("Luces vinculadas");
            EditorGUILayout.HelpBox("El color y el parpadeo se sincronizan con estas luces. Gain controla cuánta luz produce cada unidad de emisión del cartel.", MessageType.None);
            Field("linkedLights", "Luces");
            Section("Recursos"); Field("font", "Fuente"); Field("neonMaterial", "Material Neon");
            serializedObject.ApplyModifiedProperties();
            foreach (var item in targets) ((NeonSign)item).Refresh();
        }
        void Field(string name, string label) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name), new GUIContent(label), true);
        static void Section(string label) { EditorGUILayout.Space(8); EditorGUILayout.LabelField(label, EditorStyles.boldLabel); }

        [MenuItem("GameObject/Effects/Neon Sign", false, 20)]
        static void Create(MenuCommand command)
        {
            var go = new GameObject("Neon Sign");
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create neon sign");
            var sign = Undo.AddComponent<NeonSign>(go);
            sign.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            sign.neonMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Cyberpunk/Demo/Materials/Electric cyan.mat");
            var lamp = new GameObject("Neon spill").AddComponent<Light>();
            lamp.transform.SetParent(go.transform, false); lamp.transform.localPosition = new Vector3(0, -0.4f, -0.7f);
            lamp.type = LightType.Point; lamp.range = 8; lamp.shadows = LightShadows.None;
            sign.linkedLights = new[] { new NeonLightBinding { light = lamp, gain = 6 } }; sign.Refresh();
            Selection.activeGameObject = go;
        }
    }

    [InitializeOnLoad]
    static class NeonSignEditorPreview
    {
        static double next;
        static NeonSignEditorPreview() { EditorApplication.update += Update; }
        static void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.05;
            bool preview = false;
            foreach (var sign in UnityEngine.Object.FindObjectsByType<NeonSign>())
                if (sign.isActiveAndEnabled && sign.previewInEditor) { sign.Refresh(); preview = true; }
            if (preview) { EditorApplication.QueuePlayerLoopUpdate(); SceneView.RepaintAll(); }
        }
    }
}
