using UnityEditor;
using UnityEngine;

namespace ShadersAndSystems.Look.Editor
{
    /// <summary>Artist-facing material inspector: only per-material tweaks; the mood lives in the profile.</summary>
    public sealed class StylizedLitShaderGUI : ShaderGUI
    {
        static bool showColor = true, showShading = true, showEmission, showOutline = true, showAdvanced;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty P(string name) => FindProperty(name, properties);
            EditorGUILayout.HelpBox("La luz, sombras, rim, niebla y contornos globales vienen del Stylized Look Profile activo. " +
                "Aqui solo se ajusta este material.", MessageType.None);
            if (GUILayout.Button("Abrir Look Manager")) StylizedLookWindow.Open();
            EditorGUILayout.Space(4);

            if (Section("Color", ref showColor))
            {
                editor.TexturePropertySingleLine(new GUIContent("Albedo"), P("_BaseMap"), P("_BaseColor"));
                editor.TextureScaleOffsetProperty(P("_BaseMap"));
                editor.ShaderProperty(P("_VertexColorStrength"), new GUIContent("Usar vertex color", "Multiplica por el color de vertice (pintado o bakeado)."));
            }
            if (Section("Sombreado toon", ref showShading))
            {
                editor.ShaderProperty(P("_RampOffset"), new GUIContent("Mover terminador", "Negativo = mas sombra, positivo = mas luz en este material."));
                editor.ShaderProperty(P("_ShadowTint"), new GUIContent("Tinte de sombra", "Multiplica el color de sombra global (ej. piel mas calida)."));
                editor.ShaderProperty(P("_RimMultiplier"), new GUIContent("Rim"));
                editor.ShaderProperty(P("_SpecMultiplier"), new GUIContent("Especular"));
            }
            if (Section("Emision", ref showEmission))
            {
                editor.ShaderProperty(P("_EmissionColor"), new GUIContent("Color de emision"));
                editor.ShaderProperty(P("_EmissionPractical"), new GUIContent("Sigue luces practicas",
                    "La emision se enciende segun el valor 'Luces practicas' del perfil (faroles, ventanas de noche)."));
            }
            if (Section("Contorno", ref showOutline))
            {
                editor.ShaderProperty(P("_OutlineWidth"), new GUIContent("Grosor (x global)", "0 desactiva el contorno en este material."));
                editor.ShaderProperty(P("_OutlineTint"), new GUIContent("Tinte"));
                editor.ShaderProperty(P("_OutlineNormals"), new GUIContent("Normales del contorno",
                    "Usar normales suavizadas (UV3) evita cortes en aristas duras. Bakearlas con Tools/Stylized Look/Bake outline normals."));
                if (P("_OutlineNormals").floatValue > 0.5f)
                    EditorGUILayout.HelpBox("El mesh necesita normales suavizadas en UV3. Selecciona el objeto y usa " +
                        "Tools > Stylized Look > Bake outline normals (selection).", MessageType.Info);
            }
            if (Section("Avanzado", ref showAdvanced))
            {
                editor.ShaderProperty(P("_Cull"), new GUIContent("Cull"));
                editor.EnableInstancingField();
                editor.RenderQueueField();
            }
        }

        static bool Section(string title, ref bool open)
        {
            EditorGUILayout.Space(2);
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, title);
            EditorGUILayout.EndFoldoutHeaderGroup();
            return open;
        }
    }
}
