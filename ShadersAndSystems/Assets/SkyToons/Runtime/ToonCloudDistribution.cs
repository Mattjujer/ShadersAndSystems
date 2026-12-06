using UnityEngine;

namespace ShadersAndSystems.Sky
{
    [CreateAssetMenu(menuName = "Shaders and Systems/Cloud distribution")]
    public sealed class ToonCloudDistribution : ScriptableObject
    {
        [InspectorName("Semilla")]
        public int seed = 74039;
        [Range(1,40), InspectorName("Grupos disponibles")]
        public int groupCount = 24;
        [Range(12,28), InspectorName("Separacion minima"), Tooltip("En unidades del volumen: una unidad equivale a 6.25 m con la escala inicial.")]
        public float minimumSeparation = 19;
    }
}
