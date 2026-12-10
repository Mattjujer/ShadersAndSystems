using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Cyberpunk
{
    /// <summary>One half-resolution planar reflection for the wet street. Excludes water and VFX layers.</summary>
    [DisallowMultipleComponent]
    public sealed class CyberpunkReflection : MonoBehaviour
    {
        public Camera source;
        public Renderer road;
        [Range(256, 2048)] public int resolution = 1024;
        [Range(1, 4)] public int frameInterval = 2;
        Camera reflectionCamera;
        RenderTexture texture;
        MaterialPropertyBlock properties;
        bool rendering;

        void LateUpdate()
        {
            if (source && Time.frameCount % frameInterval == 0) RenderReflection(source);
        }

        public void RenderReflection(Camera view)
        {
            if (rendering || !view || !road || GraphicsSettings.currentRenderPipeline == null) return;
            rendering = true;
            bool oldCulling = GL.invertCulling;
            try
            {
                if (!reflectionCamera)
                {
                    var go = new GameObject("Cyberpunk reflection camera (temporary)") { hideFlags = HideFlags.HideAndDontSave };
                    reflectionCamera = go.AddComponent<Camera>();
                    reflectionCamera.enabled = false;
                    var data = reflectionCamera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing = false;
                    data.renderShadows = false;
                    data.requiresColorTexture = false;
                    data.requiresDepthTexture = false;
                }
                int height = Mathf.Max(128, Mathf.RoundToInt(resolution / view.aspect));
                if (!texture || texture.width != resolution || texture.height != height)
                {
                    ReleaseTexture();
                    texture = new RenderTexture(resolution, height, 24, RenderTextureFormat.ARGBHalf)
                    { name = "Cyberpunk wet street reflection", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear };
                    texture.Create();
                }
                reflectionCamera.CopyFrom(view);
                reflectionCamera.enabled = false;
                reflectionCamera.targetTexture = texture;
                reflectionCamera.cullingMask = view.cullingMask & ~(1 << 4) & ~(1 << 2);
                reflectionCamera.useOcclusionCulling = false;
                float y = transform.position.y;
                var mirror = Matrix4x4.identity;
                mirror.m11 = -1; mirror.m13 = 2 * y;
                reflectionCamera.worldToCameraMatrix = view.worldToCameraMatrix * mirror;
                reflectionCamera.transform.position = new Vector3(view.transform.position.x, 2 * y - view.transform.position.y, view.transform.position.z);
                reflectionCamera.transform.rotation = Quaternion.LookRotation(mirror.MultiplyVector(view.transform.forward), mirror.MultiplyVector(view.transform.up));
                reflectionCamera.projectionMatrix = view.projectionMatrix;
                Vector3 point = reflectionCamera.worldToCameraMatrix.MultiplyPoint(new Vector3(0, y + 0.025f, 0));
                Vector3 normal = reflectionCamera.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
                reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
                GL.invertCulling = !oldCulling;
                RenderPipeline.SubmitRenderRequest(reflectionCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                properties ??= new MaterialPropertyBlock();
                road.GetPropertyBlock(properties);
                properties.SetTexture("_CyberReflectionTexture", texture);
                road.SetPropertyBlock(properties);
            }
            finally { GL.invertCulling = oldCulling; rendering = false; }
        }
        void ReleaseTexture()
        {
            if (!texture) return;
            texture.Release();
            if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture);
            texture = null;
        }
        void OnDisable()
        {
            if (road) road.SetPropertyBlock(null);
            ReleaseTexture();
            if (reflectionCamera)
            {
                if (Application.isPlaying) Destroy(reflectionCamera.gameObject); else DestroyImmediate(reflectionCamera.gameObject);
            }
        }
    }
}
