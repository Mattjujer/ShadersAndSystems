using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ShadersAndSystems.Water
{
    /// <summary>One fullscreen absorption pass, only when the camera touches a water volume.</summary>
    public sealed class UnderwaterRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] Shader underwaterShader;
        [SerializeField] Texture2D waterPattern;
        Material material;
        UnderwaterPass pass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            if (underwaterShader)
            {
                material = CoreUtils.CreateEngineMaterial(underwaterShader);
                // Persistent imported asset: no transient RenderGraph textures in property blocks.
                material.SetTexture("_WaterPattern", waterPattern);
            }
            pass = new UnderwaterPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            if (!material || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection ||
                renderingData.cameraData.renderType == CameraRenderType.Overlay) return;
            var water = WaterSurface.FindVolume(camera);
            if (!water) return;
            pass.Setup(material, water);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        sealed class UnderwaterPass : ScriptableRenderPass
        {
            Material material;
            WaterSurface water;

            public void Setup(Material effectMaterial, WaterSurface volume)
            {
                material = effectMaterial;
                water = volume;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || !water) return;
                var position = water.transform.position;
                // A property block per recording prevents cross-camera parameter leaks.
                var properties = new MaterialPropertyBlock();
                properties.SetVector("_WaterBoundsMin", position + new Vector3(-water.size * 0.5f, -water.depth, -water.size * 0.5f));
                properties.SetVector("_WaterBoundsMax", position + new Vector3(water.size * 0.5f, 0, water.size * 0.5f));
                properties.SetVector("_WaterWaves", new Vector4(water.waveHeight, water.waveLength,
                    water.SimulationTime * water.waveSpeed, water.MaximumWaveHeight));
                properties.SetVector("_WaterAbsorption", water.material.GetVector("_Absorption") *
                    water.material.GetFloat("_Density") * water.material.GetFloat("_UnderwaterDensity"));
                // Match the surface shader's linear color space explicitly.
                properties.SetVector("_WaterScatter", water.material.GetColor("_UnderwaterColor").linear);
                properties.SetFloat("_WaterBrightness", water.material.GetFloat("_UnderwaterBrightness"));
                properties.SetFloat("_WaterNearClip", frameData.Get<UniversalCameraData>().camera.nearClipPlane);
                properties.SetVector("_WaterCaustics", new Vector4(
                    material.GetTexture("_WaterPattern") ? water.material.GetFloat("_CausticsStrength") : 0,
                    water.material.GetFloat("_CausticsScale"), water.material.GetFloat("_CausticsSpeed"),
                    water.material.GetFloat("_CausticsDepthFade")));
                water.CopyRippleProperties(properties);
                var source = resources.activeColorTexture;
                var description = graph.GetTextureDesc(source);
                description.name = "Underwater absorption";
                description.clearBuffer = false;
                var destination = graph.CreateTexture(description);
                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0)
                {
                    propertyBlock = properties
                };
                // Declare the sampled global depth dependency explicitly for RenderGraph lifetime tracking.
                using (var builder = graph.AddBlitPass(parameters, passName: "Water / Underwater absorption", returnBuilder: true))
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                resources.cameraColor = destination;
            }
        }
    }
}
