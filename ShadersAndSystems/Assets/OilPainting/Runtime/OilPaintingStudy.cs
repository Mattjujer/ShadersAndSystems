using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShadersAndSystems.OilPainting
{
    /// <summary>Play-mode study controls. Material copies keep the saved palette intact.</summary>
    public sealed class OilPaintingStudy : MonoBehaviour
    {
        public Vector3 focus = new Vector3(0, 2, 0.4f);
        readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Material, Vector4> settings = new Dictionary<Material, Vector4>();
        readonly Dictionary<Material, float> dryBrush = new Dictionary<Material, float>();
        float brushSize = 1, relief = 1;
        bool showPanel = true, compare;
        Vector3 initialPosition;
        Quaternion initialRotation;

        void OnEnable()
        {
            initialPosition = transform.position; initialRotation = transform.rotation;
            foreach (var renderer in FindObjectsByType<MeshRenderer>())
            {
                var source = renderer.sharedMaterials;
                var replacement = (Material[])source.Clone();
                bool changed = false;
                for (int i = 0; i < source.Length; i++)
                {
                    var mat = source[i];
                    if (!mat || mat.shader.name != "ShadersAndSystems/Oil Paint") continue;
                    if (!copies.TryGetValue(mat, out var copy))
                    {
                        copy = new Material(mat); copies.Add(mat, copy);
                        settings.Add(copy, new Vector4(mat.GetFloat("_BrushScale"), mat.GetFloat("_Impasto"), mat.GetFloat("_PaintVariation"), mat.GetFloat("_TemperatureVariation")));
                        dryBrush.Add(copy, mat.GetFloat("_DryBrush"));
                    }
                    replacement[i] = copy; changed = true;
                }
                if (changed) { originals.Add(renderer, source); renderer.sharedMaterials = replacement; }
            }
        }
        void OnDisable()
        {
            foreach (var pair in originals) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            foreach (var copy in copies.Values) if (copy) Destroy(copy);
            originals.Clear(); copies.Clear(); settings.Clear(); dryBrush.Clear();
        }
        void Update()
        {
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) showPanel = !showPanel;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            { transform.SetPositionAndRotation(initialPosition, initialRotation); }
            if (mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                transform.RotateAround(focus, Vector3.up, delta.x * 0.12f);
                float pitch = Mathf.DeltaAngle(0, transform.eulerAngles.x);
                float targetPitch = Mathf.Clamp(pitch - delta.y * 0.10f, -5, 65);
                transform.RotateAround(focus, transform.right, targetPitch - pitch);
                transform.LookAt(focus);
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0)
            {
                float distance = Vector3.Distance(transform.position, focus);
                float next = Mathf.Clamp(distance * Mathf.Exp(-scroll * 0.001f), 4, 19);
                transform.position = focus + (transform.position - focus).normalized * next;
            }
        }
        void OnGUI()
        {
            if (!showPanel) return;
            float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.5f);
            var previousMatrix = GUI.matrix; GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            var title = new GUIStyle(GUI.skin.label) { fontSize = 27, fontStyle = FontStyle.Bold };
            var subtitle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            GUI.Label(new Rect(28, 22, 500, 40), "ÓLEO / Estudio junto al mar", title);
            GUI.Label(new Rect(30, 62, 600, 24), "Ocres, lino y azul · luz de la tarde", subtitle);
            GUILayout.BeginArea(new Rect(26, Screen.height / scale - 205, 280, 185), GUI.skin.box);
            GUILayout.Label("ESTUDIO DE PINCELADA");
            GUILayout.Label("Tamaño"); float size = GUILayout.HorizontalSlider(brushSize, 0.5f, 2.5f);
            GUILayout.Label("Relieve"); float impasto = GUILayout.HorizontalSlider(relief, 0, 2.5f);
            bool flat = GUILayout.Toggle(compare, "Comparar sin pinceladas");
            if (size != brushSize || impasto != relief || flat != compare)
            {
                brushSize = size; relief = impasto; compare = flat;
                foreach (var pair in settings)
                {
                    pair.Key.SetFloat("_BrushScale", pair.Value.x / brushSize);
                    pair.Key.SetFloat("_Impasto", compare ? 0 : pair.Value.y * relief);
                    pair.Key.SetFloat("_PaintVariation", compare ? 0 : pair.Value.z);
                    pair.Key.SetFloat("_TemperatureVariation", compare ? 0 : pair.Value.w);
                    pair.Key.SetFloat("_DryBrush", compare ? 0 : dryBrush[pair.Key]);
                }
            }
            GUILayout.Label("Botón derecho: orbitar · rueda: zoom\nR: volver · F1: ocultar interfaz", subtitle);
            GUILayout.EndArea(); GUI.matrix = previousMatrix;
        }
    }
}
