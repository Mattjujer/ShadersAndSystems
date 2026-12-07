using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.VFX.Editor
{
    /// <summary>Library of stylized effects: spawn, assign and tune presets and atmosphere tools.</summary>
    public sealed class StylizedVFXWindow : EditorWindow
    {
        Vector2 scroll;
        StylizedParticlePreset editing;
        UnityEditor.Editor presetEditor, materialEditor;
        bool showAtmosphere = true;

        [MenuItem("Tools/Stylized VFX/VFX Library", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<StylizedVFXWindow>("VFX Library");
            window.minSize = new Vector2(380, 420);
        }

        void OnDisable()
        {
            if (presetEditor) DestroyImmediate(presetEditor);
            if (materialEditor) DestroyImmediate(materialEditor);
        }

        void OnSelectionChange()
        {
            var effect = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<StylizedEffect>() : null;
            if (effect && effect.preset) editing = effect.preset;
            Repaint();
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Stylized VFX Library", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Particulas toon con erosion, rayos de luz y niebla falsa. Todo sigue al Stylized Look activo.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(6);

            DrawPresets();
            EditorGUILayout.Space(8);
            DrawAtmosphere();
            EditorGUILayout.Space(8);
            DrawSceneTools();
            EditorGUILayout.Space(8);
            DrawEditing();
            EditorGUILayout.EndScrollView();
        }

        void DrawPresets()
        {
            EditorGUILayout.LabelField("Presets de particulas", EditorStyles.boldLabel);
            var presets = StylizedVFXAssets.AllPresets().OrderBy(p => p.name).ToList();
            if (presets.Count == 0)
            {
                EditorGUILayout.HelpBox("No hay presets todavia.", MessageType.Info);
                if (GUILayout.Button("Crear libreria de presets")) StylizedVFXAssets.EnsureLibrary();
                return;
            }
            foreach (var preset in presets)
            {
                using (new EditorGUILayout.VerticalScope(preset == editing ? "SelectionRect" : EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(preset.displayName, EditorStyles.boldLabel);
                        if (GUILayout.Button("Crear", GUILayout.Width(52))) Spawn(preset);
                        using (new EditorGUI.DisabledScope(!Selection.activeGameObject))
                            if (GUILayout.Button("Asignar", GUILayout.Width(58))) Assign(preset);
                        if (GUILayout.Button("Editar", GUILayout.Width(50))) editing = preset;
                        if (GUILayout.Button("Duplicar", GUILayout.Width(62))) editing = Duplicate(preset);
                    }
                    var rect = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true));
                    DrawGradient(rect, preset);
                    if (!string.IsNullOrEmpty(preset.notes)) EditorGUILayout.LabelField(preset.notes, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        static void DrawGradient(Rect rect, StylizedParticlePreset preset)
        {
            const int steps = 24;
            var tint = preset.material && preset.material.HasProperty("_Color") ? preset.material.GetColor("_Color") : Color.white;
            float max = Mathf.Max(1, tint.maxColorComponent);
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                var c = preset.colorOverLife.Evaluate(t) * Color.Lerp(preset.colorA, preset.colorB, 0.5f) * (tint / max);
                var background = (i & 1) == 0 ? new Color(0.18f, 0.18f, 0.18f) : new Color(0.25f, 0.25f, 0.25f);
                var cell = new Rect(rect.x + rect.width * i / steps, rect.y, rect.width / steps + 1, rect.height);
                EditorGUI.DrawRect(cell, Color.Lerp(background, new Color(c.r, c.g, c.b, 1), preset.colorOverLife.Evaluate(t).a));
            }
        }

        static Vector3 SpawnPoint()
        {
            var view = SceneView.lastActiveSceneView;
            if (view) return view.pivot;
            return Selection.activeTransform ? Selection.activeTransform.position : Vector3.zero;
        }

        public static GameObject Spawn(StylizedParticlePreset preset)
        {
            var go = new GameObject(preset.displayName, typeof(ParticleSystem));
            Undo.RegisterCreatedObjectUndo(go, "Create stylized effect");
            go.transform.position = SpawnPoint();
            if (Selection.activeTransform) go.transform.SetParent(Selection.activeTransform.parent, true);
            go.AddComponent<StylizedEffect>().preset = preset;
            go.GetComponent<StylizedEffect>().Apply();
            Selection.activeGameObject = go;
            return go;
        }

        static void Assign(StylizedParticlePreset preset)
        {
            foreach (var go in Selection.gameObjects)
            {
                if (!go.TryGetComponent<ParticleSystem>(out _)) Undo.AddComponent<ParticleSystem>(go);
                if (!go.TryGetComponent<StylizedEffect>(out var effect)) effect = Undo.AddComponent<StylizedEffect>(go);
                Undo.RecordObject(effect, "Assign stylized preset");
                effect.preset = preset;
                effect.Apply();
                EditorUtility.SetDirty(effect);
            }
        }

        static StylizedParticlePreset Duplicate(StylizedParticlePreset source)
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source));
            var copy = Instantiate(source);
            copy.displayName = source.displayName + " (copia)";
            if (source.material)
            {
                var material = new Material(source.material);
                AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(StylizedVFXAssets.MaterialFolder + "/" + source.material.name + " copia.mat"));
                copy.material = material;
            }
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + source.name + " copia.asset"));
            AssetDatabase.SaveAssets();
            return copy;
        }

        void DrawAtmosphere()
        {
            showAtmosphere = EditorGUILayout.Foldout(showAtmosphere, "Atmosfera", true, EditorStyles.foldoutHeader);
            if (!showAtmosphere) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Crear rayos de luz")) CreateShafts(SpawnPoint());
                if (GUILayout.Button("Crear volumen de niebla")) CreateFog(SpawnPoint());
            }
            if (GUILayout.Button("Alinear todos los rayos al sol"))
                foreach (var group in FindObjectsByType<LightShaftGroup>(FindObjectsInactive.Exclude)) { Undo.RecordObject(group.transform, "Align shafts"); group.AlignToSun(); }
            EditorGUILayout.LabelField("Los rayos terminan en el objeto y llegan desde la direccion del sol; toman su color. " +
                "La niebla se hace mas densa con la 'niebla baja' del perfil de Look.", EditorStyles.wordWrappedMiniLabel);
        }

        public static LightShaftGroup CreateShafts(Vector3 position)
        {
            var go = new GameObject("Light shafts", typeof(MeshFilter), typeof(MeshRenderer), typeof(LightShaftGroup));
            Undo.RegisterCreatedObjectUndo(go, "Create light shafts");
            go.transform.position = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = StylizedVFXAssets.ShaftMaterial();
            var group = go.GetComponent<LightShaftGroup>();
            group.Rebuild();
            Selection.activeGameObject = go;
            return group;
        }

        public static FogCardVolume CreateFog(Vector3 position)
        {
            var go = new GameObject("Fog cards", typeof(MeshFilter), typeof(MeshRenderer), typeof(FogCardVolume));
            Undo.RegisterCreatedObjectUndo(go, "Create fog volume");
            go.transform.position = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = StylizedVFXAssets.FogMaterial();
            var volume = go.GetComponent<FogCardVolume>();
            volume.Rebuild();
            Selection.activeGameObject = go;
            return volume;
        }

        void DrawSceneTools()
        {
            EditorGUILayout.LabelField("Escena", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Reiniciar particulas"))
                    foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude))
                        if (!ps.transform.parent || !ps.transform.parent.GetComponent<ParticleSystem>()) { ps.Clear(true); ps.Simulate(2, true, true); ps.Play(true); }
                if (GUILayout.Button("Seleccionar efectos"))
                    Selection.objects = FindObjectsByType<StylizedEffect>(FindObjectsInactive.Exclude).Select(e => (Object)e.gameObject).ToArray();
            }
            EditorGUILayout.LabelField("En edicion, Unity solo anima las particulas seleccionadas. 'Reiniciar' las simula 2 s para revisar el estado.", EditorStyles.wordWrappedMiniLabel);
        }

        void DrawEditing()
        {
            if (!editing) return;
            EditorGUILayout.LabelField("Editar: " + editing.displayName, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Los cambios se aplican en vivo a todos los efectos que usan este preset.", MessageType.None);
            UnityEditor.Editor.CreateCachedEditor(editing, null, ref presetEditor);
            presetEditor.OnInspectorGUI();
            if (editing.material)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("Material: " + editing.material.name, EditorStyles.boldLabel);
                UnityEditor.Editor.CreateCachedEditor(editing.material, null, ref materialEditor);
                if (materialEditor is MaterialEditor me) { me.DrawHeader(); me.OnInspectorGUI(); }
            }
        }
    }
}
