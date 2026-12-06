using System;
using UnityEngine;

namespace ShadersAndSystems.Sky
{
    [Serializable]
    public sealed class ToonCloudSettings
    {
        [Range(0,1), InspectorName("Grupos visibles (fraccion)"), Tooltip("Fraccion de las formaciones horneadas visibles. Cero deja el cielo vacio.")]
        public float amount = 1;
        [Range(0.45f,1.8f), InspectorName("Tamano de los grupos")]
        public float size = 1;
        [Min(1), InspectorName("Altura de la capa (m)")]
        public float bottom = 90;
        [Range(20,250), InspectorName("Espesor / volumen vertical (m)")]
        public float thickness = 85;
        [Range(0.001f,0.006f), InspectorName("Escala de distribucion"), Tooltip("Valores bajos separan mas los grupos y amplian el area del cielo.")]
        public float scale = 0.0025f;
        [Range(0,2), InspectorName("Intensidad de deformacion"), Tooltip("Cero mantiene la forma rigida. La deformacion esta acotada para conservar los huecos de cielo.")]
        public float deformation = 0.9f;
        [Range(0,4), InspectorName("Velocidad de deformacion"), Tooltip("Independiente del viento. Cero congela la forma sin detener el desplazamiento.")]
        public float deformationSpeed = 1;
        [Range(0.035f,0.18f), InspectorName("Suavidad del contorno")]
        public float edgeSoftness = 0.085f;
        [Range(0,1), InspectorName("Contraste de sombras")]
        public float shadowStrength = 0.82f;
    }
}
