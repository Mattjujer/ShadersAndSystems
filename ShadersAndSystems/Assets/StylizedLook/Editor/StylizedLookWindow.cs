using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>
    /// One place to pick, compare, blend and edit the game's moods. Artists never touch
    /// individual materials to change lighting, shadows, fog or outlines.
    /// </summary>
    public sealed class StylizedLookWindow : EditorWindow
    {
        static readonly string[] DebugViews = { "Normal", "Iluminacion", "Valores", "Rampa", "Albedo" };
        static readonly string[] DebugHelp =
        {
            "Vista final.",
            "Albedo gris: revisa solo la forma de luz y sombra.",
            "Escala de grises: revisa contraste y lectura de siluetas (el contraste de valor importa mas que el color).",
            "Muestra la rampa aplicada a cada superficie: util para ver donde caen las bandas.",
            "Color plano sin luz: revisa la paleta de los materiales."
        };

        StylizedLookController controller;
        UnityEditor.Editor profileEditor;
        Vector2 scroll;
        int compareA, compareB = 1;
        float compareT;
        bool comparing, showTools = true;

        [MenuItem("Tools/Stylized Look/Look Manager", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<StylizedLookWindow>("Look Manager");
            window.minSize = new Vector2(380, 420);
        }

        void OnEnable() { EditorApplication.hierarchyChanged += Repaint; Undo.undoRedoPerformed += OnUndo; }
        void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Repaint; Undo.undoRedoPerformed -= OnUndo;
            if (profileEditor) DestroyImmediate(profileEditor);
            if (comparing && controller) controller.Refresh();
        }
        void OnUndo() { if (controller) controller.Refresh(); Repaint(); }

        void OnGUI()
        {
            if (!controller) controller = FindAnyObjectByType<StylizedLookController>();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Stylized Look Manager", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Moods globales: luz toon, sombras de color, rim, niebla, contornos, cielo y post.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(6);

            if (!controller)
            {
                EditorGUILayout.HelpBox("No hay un Stylized Look Controller en la escena abierta.", MessageType.Info);
                if (GUILayout.Button("Agregar controlador a esta escena")) AddController();
                if (GUILayout.Button("Crear escena demo (StylizedLook)")) StylizedLookDemoBuilder.BuildDemo();
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawProfiles();
            EditorGUILayout.Space(8);
            DrawCompare();
            EditorGUILayout.Space(8);
            DrawDebug();
            EditorGUILayout.Space(8);
            DrawTools();
            EditorGUILayout.Space(8);
            DrawActiveProfile();
            EditorGUILayout.EndScrollView();
        }

        void DrawProfiles()
        {
            EditorGUILayout.LabelField("Perfiles", EditorStyles.boldLabel);
            var profiles = controller.profiles ?? new StylizedLookProfile[0];
            for (int i = 0; i < profiles.Length; i++)
            {
                var profile = profiles[i];
                bool active = i == controller.ActiveIndex && !comparing;
                using (new EditorGUILayout.VerticalScope(active ? "SelectionRect" : EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string label = profile ? $"{i + 1}. {profile.displayName}" : $"{i + 1}. (vacio)";
                        EditorGUILayout.LabelField(label, active ? EditorStyles.whiteBoldLabel : EditorStyles.boldLabel);
                        using (new EditorGUI.DisabledScope(!profile))
                        {
                            if (GUILayout.Button(active ? "Activo" : "Aplicar", GUILayout.Width(64))) Apply(i);
                            if (GUILayout.Button("Duplicar", GUILayout.Width(64))) Duplicate(profile);
                            if (GUILayout.Button("Ping", GUILayout.Width(40))) EditorGUIUtility.PingObject(profile);
                        }
                        if (GUILayout.Button("x", GUILayout.Width(22)) &&
                            EditorUtility.DisplayDialog("Quitar perfil", "Quitar el perfil de la lista del controlador? El asset no se borra.", "Quitar", "Cancelar"))
                        {
                            Undo.RecordObject(controller, "Remove look profile");
                            controller.profiles = profiles.Where((_, index) => index != i).ToArray();
                            EditorUtility.SetDirty(controller);
                            GUIUtility.ExitGUI();
                        }
                    }
                    if (profile)
                    {
                        LookPreview.Strip(GUILayoutUtility.GetRect(10, 22, GUILayout.ExpandWidth(true)), profile);
                        if (!string.IsNullOrEmpty(profile.notes)) EditorGUILayout.LabelField(profile.notes, EditorStyles.wordWrappedMiniLabel);
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Nuevo desde el activo")) Duplicate(controller.ActiveProfile);
                var added = (StylizedLookProfile)EditorGUILayout.ObjectField(null, typeof(StylizedLookProfile), false);
                if (added && !profiles.Contains(added))
                {
                    Undo.RecordObject(controller, "Add look profile");
                    controller.profiles = profiles.Append(added).ToArray();
                    EditorUtility.SetDirty(controller);
                }
            }
        }

        void Apply(int index)
        {
            comparing = false;
            Undo.RecordObject(controller, "Apply look profile");
            if (controller.sun) Undo.RecordObject(controller.sun.transform, "Apply look profile");
            controller.SetProfile(index);
            EditorUtility.SetDirty(controller);
            SceneView.RepaintAll();
        }

        void Duplicate(StylizedLookProfile source)
        {
            if (!source) return;
            string path = AssetDatabase.GetAssetPath(source);
            string folder = string.IsNullOrEmpty(path) ? "Assets" : Path.GetDirectoryName(path);
            string copyPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + source.name + " copia.asset");
            var copy = Instantiate(source);
            copy.displayName = source.displayName + " (copia)";
            AssetDatabase.CreateAsset(copy, copyPath);
            AssetDatabase.SaveAssets();
            Undo.RecordObject(controller, "Duplicate look profile");
            controller.profiles = (controller.profiles ?? new StylizedLookProfile[0]).Append(copy).ToArray();
            EditorUtility.SetDirty(controller);
            Apply(controller.profiles.Length - 1);
        }

        void DrawCompare()
        {
            var profiles = controller.profiles;
            if (profiles == null || profiles.Length < 2) return;
            EditorGUILayout.LabelField("Comparar / mezclar dos looks", EditorStyles.boldLabel);
            string[] names = profiles.Select((p, i) => p ? $"{i + 1}. {p.displayName}" : $"{i + 1}. -").ToArray();
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                compareA = EditorGUILayout.Popup(Mathf.Clamp(compareA, 0, names.Length - 1), names);
                GUILayout.Label("->", GUILayout.Width(20));
                compareB = EditorGUILayout.Popup(Mathf.Clamp(compareB, 0, names.Length - 1), names);
            }
            compareT = EditorGUILayout.Slider("Mezcla", compareT, 0, 1);
            if (EditorGUI.EndChangeCheck())
            {
                comparing = true;
                if (Application.isPlaying) controller.SetProfile(compareT < 0.5f ? compareA : compareB);
                else controller.PreviewBlend(compareA, compareB, compareT);
                SceneView.RepaintAll();
            }
            if (comparing && GUILayout.Button("Terminar comparacion (volver al perfil activo)"))
            {
                comparing = false;
                controller.Refresh();
                SceneView.RepaintAll();
            }
            EditorGUILayout.LabelField("En Play, 'Aplicar' hace la transicion animada (ver Transition Seconds en el controlador).", EditorStyles.wordWrappedMiniLabel);
        }

        void DrawDebug()
        {
            EditorGUILayout.LabelField("Vistas de revision", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            int view = GUILayout.Toolbar(StylizedLookController.DebugView, DebugViews);
            if (EditorGUI.EndChangeCheck()) { StylizedLookController.DebugView = view; SceneView.RepaintAll(); }
            EditorGUILayout.LabelField(DebugHelp[StylizedLookController.DebugView], EditorStyles.wordWrappedMiniLabel);
        }

        void DrawTools()
        {
            showTools = EditorGUILayout.Foldout(showTools, "Herramientas", true, EditorStyles.foldoutHeader);
            if (!showTools) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake normales de contorno")) StylizedLookTools.BakeSelection();
                if (GUILayout.Button("Convertir materiales")) StylizedLookTools.ConvertSelection();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Seleccionar objetos Stylized Lit")) SelectStylizedObjects();
                if (GUILayout.Button("Seleccionar controlador")) Selection.activeObject = controller;
            }
            EditorGUILayout.LabelField("Los botones de bake y conversion trabajan sobre la seleccion actual.", EditorStyles.wordWrappedMiniLabel);
        }

        static void SelectStylizedObjects()
        {
            Selection.objects = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude)
                .Where(r => r.sharedMaterials.Any(m => m && m.shader && m.shader.name == StylizedLookTools.ShaderName))
                .Select(r => (Object)r.gameObject).ToArray();
        }

        void DrawActiveProfile()
        {
            var profile = controller.ActiveProfile;
            if (!profile) return;
            EditorGUILayout.LabelField("Editar: " + profile.displayName, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Los cambios se ven en vivo en la escena y se guardan en el asset del perfil.", MessageType.None);
            UnityEditor.Editor.CreateCachedEditor(profile, typeof(StylizedLookProfileEditor), ref profileEditor);
            profileEditor.OnInspectorGUI();
        }

        void AddController()
        {
            var go = new GameObject("Stylized Look / select mood here");
            Undo.RegisterCreatedObjectUndo(go, "Create look controller");
            var created = go.AddComponent<StylizedLookController>();
            created.sun = RenderSettings.sun ? RenderSettings.sun : FindObjectsByType<Light>(FindObjectsInactive.Exclude)
                .FirstOrDefault(l => l.type == LightType.Directional);
            created.profiles = StylizedLookDemoBuilder.EnsureProfiles();
            created.SetProfile(0, true);
            controller = created;
            Selection.activeGameObject = go;
        }

        void OnInspectorUpdate() { if (Application.isPlaying && controller && controller.IsTransitioning) Repaint(); }
    }
}
