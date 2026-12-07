using System.Collections.Generic;
using UnityEngine;

namespace ShadersAndSystems.Water
{
    /// <summary>Bounded analytic waterline contacts for primitives; custom meshes use scene depth.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Renderer))]
    public sealed class WaterFoamContact : MonoBehaviour
    {
        public enum ContactShape { Auto, Ellipsoid, Box, Cylinder, Capsule, DepthOnly }
        static readonly List<WaterFoamContact> Active = new();
        [Tooltip("Auto detects built-in primitives. Other meshes use their rendered depth, never a surrounding circle.")]
        public ContactShape shape = ContactShape.Auto;
        // Kept for existing scenes/prefabs and editor scripts. Auto now detects the actual primitive.
        [HideInInspector] public bool spherical = true;
        Renderer cachedRenderer;
        MeshFilter cachedFilter;
        Mesh previousMesh;
        ContactShape autoShape = ContactShape.DepthOnly;

        void OnEnable()
        {
            cachedRenderer = GetComponent<Renderer>(); cachedFilter = GetComponent<MeshFilter>();
            if (!Active.Contains(this)) Active.Add(this);
        }
        void OnDisable() => Active.Remove(this);

        public bool Geometry(out Matrix4x4 worldToShape,out ContactShape resolved,out Bounds bounds,out Vector2 capsule)
        {
            worldToShape = Matrix4x4.identity; resolved = shape; bounds = default; capsule = Vector2.zero;
            if (!cachedRenderer || !cachedRenderer.enabled) return false;
            bounds = cachedRenderer.bounds;
            Mesh mesh = cachedFilter ? cachedFilter.sharedMesh : null;
            if (mesh != previousMesh)
            {
                previousMesh = mesh;
                autoShape = (mesh ? mesh.name : "") switch {
                    "Sphere" => ContactShape.Ellipsoid, "Cube" => ContactShape.Box,
                    "Cylinder" => ContactShape.Cylinder, "Capsule" => ContactShape.Capsule,
                    _ => ContactShape.DepthOnly
                };
            }
            if (resolved == ContactShape.Auto) resolved = autoShape;
            Bounds local = mesh ? mesh.bounds : cachedRenderer.localBounds;
            var extent = local.extents;
            if (resolved == ContactShape.Capsule) extent.y = Mathf.Max(extent.x,extent.z);
            var inverse = new Vector3(1/Mathf.Max(extent.x,0.0001f),1/Mathf.Max(extent.y,0.0001f),1/Mathf.Max(extent.z,0.0001f));
            worldToShape = Matrix4x4.Scale(inverse)*Matrix4x4.Translate(-local.center)*transform.worldToLocalMatrix;
            capsule = new Vector2(Mathf.Max(0,local.extents.y*inverse.y-1),local.extents.y*inverse.y);
            return true;
        }

        public static int FillNearest(WaterSurface water,Vector3 viewer,Vector4[] output,float[] distances,
            Vector4[] localX,Vector4[] localY,Vector4[] localZ,Vector4[] vertical)
        {
            int count = 0;
            foreach (var contact in Active)
            {
                if (!contact || !contact.Geometry(out var matrix,out var shape,out var bounds,out var capsule)) continue;
                Vector3 center = bounds.center;
                float waterHeight = water.HeightAt(center), waveMargin = water.MaximumWaveHeight;
                if (waterHeight<bounds.min.y-waveMargin || waterHeight>bounds.max.y+waveMargin) continue;
                // This radius is ONLY a conservative culling bound, never the drawn contour.
                float radius = Mathf.Max(bounds.extents.x,bounds.extents.z);
                if (Mathf.Abs(center.x-water.transform.position.x)>water.size*0.5f+radius ||
                    Mathf.Abs(center.z-water.transform.position.z)>water.size*0.5f+radius) continue;
                float distance = (center.x-viewer.x)*(center.x-viewer.x)+(center.z-viewer.z)*(center.z-viewer.z);
                int insertion = count;
                while (insertion>0 && distances[insertion-1]>distance) insertion--;
                if (insertion>=output.Length) continue;
                for (int i=Mathf.Min(count,output.Length-1);i>insertion;i--)
                {
                    output[i]=output[i-1]; distances[i]=distances[i-1];
                    localX[i]=localX[i-1]; localY[i]=localY[i-1]; localZ[i]=localZ[i-1]; vertical[i]=vertical[i-1];
                }
                output[insertion]=new Vector4(center.x,center.z,radius,shape==ContactShape.DepthOnly ? 0 : (int)shape);
                localX[insertion]=matrix.GetRow(0); localY[insertion]=matrix.GetRow(1); localZ[insertion]=matrix.GetRow(2);
                vertical[insertion]=new Vector4(bounds.min.y,bounds.max.y,capsule.x,capsule.y);
                distances[insertion]=distance; count=Mathf.Min(count+1,output.Length);
            }
            return count;
        }
    }
}
