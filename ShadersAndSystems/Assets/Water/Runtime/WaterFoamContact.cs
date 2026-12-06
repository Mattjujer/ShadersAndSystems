using System.Collections.Generic;
using UnityEngine;

namespace ShadersAndSystems.Water
{
    /// <summary>Cheap circular waterline footprint for rocks/pilings. No colliders, particles or extra draws.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Renderer))]
    public sealed class WaterFoamContact : MonoBehaviour
    {
        static readonly List<WaterFoamContact> Active = new();
        [Tooltip("Use the horizontal section of an ellipsoid for rocks; disable for upright pilings.")]
        public bool spherical = true;
        Renderer cachedRenderer;

        void OnEnable()
        {
            cachedRenderer = GetComponent<Renderer>();
            if (!Active.Contains(this)) Active.Add(this);
        }

        void OnDisable() => Active.Remove(this);

        public static int FillNearest(WaterSurface water, Vector3 viewer, Vector4[] output, float[] distances)
        {
            int count = 0;
            foreach (var contact in Active)
            {
                if (!contact || !contact.cachedRenderer || !contact.cachedRenderer.enabled) continue;
                Bounds bounds = contact.cachedRenderer.bounds;
                Vector3 center = bounds.center;
                float waterHeight = water.HeightAt(center);
                if (waterHeight < bounds.min.y || waterHeight > bounds.max.y) continue;
                float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
                if (contact.spherical)
                {
                    float heightFraction = (waterHeight - center.y) / Mathf.Max(bounds.extents.y, 0.001f);
                    radius *= Mathf.Sqrt(Mathf.Max(0, 1 - heightFraction * heightFraction));
                }
                if (Mathf.Abs(center.x - water.transform.position.x) > water.size * 0.5f + radius ||
                    Mathf.Abs(center.z - water.transform.position.z) > water.size * 0.5f + radius) continue;
                float distance = (center.x - viewer.x) * (center.x - viewer.x) + (center.z - viewer.z) * (center.z - viewer.z);
                int insertion = count;
                while (insertion > 0 && distances[insertion - 1] > distance) insertion--;
                if (insertion >= output.Length) continue;
                for (int i = Mathf.Min(count, output.Length - 1); i > insertion; i--)
                {
                    output[i] = output[i - 1];
                    distances[i] = distances[i - 1];
                }
                output[insertion] = new Vector4(center.x, center.z, radius, 0);
                distances[insertion] = distance;
                count = Mathf.Min(count + 1, output.Length);
            }
            return count;
        }
    }
}
