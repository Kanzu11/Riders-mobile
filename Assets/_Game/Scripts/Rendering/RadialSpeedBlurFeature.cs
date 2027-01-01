using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.Rendering
{
    /// <summary>
    /// Unity 6 (6000.3) URP RenderGraph fullscreen post-processing feature
    /// applying a 6-tap center-clear radial speed blur toward screen edges.
    /// Zero GPU cost when RuntimeIntensity <= 0.001f.
    /// </summary>
    public class RadialSpeedBlurFeature : ScriptableRendererFeature
    {
        public static float RuntimeIntensity { get; set; }
        public static Vector2 RuntimeCenter { get; set; } = new Vector2(0.5f, 0.52f);
        public static float CenterClearRadius { get; set; } = 0.24f;
        public static float EdgeFullRadius { get; set; } = 0.78f;

        [SerializeField] private Shader radialBlurShader;

        private Material m_Material;
        private RadialSpeedBlurPass m_Pass;

        private static readonly int ParamsId = Shader.PropertyToID("_RadialBlurParams");
        private static readonly int CenterId = Shader.PropertyToID("_RadialBlurCenter");

        public override void Create()
        {
            if (radialBlurShader == null)
            {
                radialBlurShader = Shader.Find("RidersMobile/URP_RadialSpeedBlur");
            }

            if (radialBlurShader != null && m_Material == null)
            {
                m_Material = CoreUtils.CreateEngineMaterial(radialBlurShader);
            }

            if (m_Pass == null)
            {
                m_Pass = new RadialSpeedBlurPass("RadialSpeedBlurPass")
                {
                    renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
                };
            }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (RuntimeIntensity <= 0.001f)
            {
                return;
            }

            if (renderingData.cameraData.cameraType != CameraType.Game ||
                UniversalRenderer.IsOffscreenDepthTexture(ref renderingData.cameraData))
            {
                return;
            }

            if (m_Material == null)
            {
                if (radialBlurShader == null)
                {
                    radialBlurShader = Shader.Find("RidersMobile/URP_RadialSpeedBlur");
                }
                if (radialBlurShader == null)
                {
                    return;
                }
                m_Material = CoreUtils.CreateEngineMaterial(radialBlurShader);
            }

            m_Material.SetVector(ParamsId, new Vector4(RuntimeIntensity, CenterClearRadius, EdgeFullRadius, 0f));
            m_Material.SetVector(CenterId, new Vector4(RuntimeCenter.x, RuntimeCenter.y, 0f, 0f));

            m_Pass.Setup(m_Material);
            m_Pass.requiresIntermediateTexture = true;
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
            m_Material = null;
        }

        private sealed class RadialSpeedBlurPass : ScriptableRenderPass
        {
            private Material m_PassMaterial;

            private sealed class CopyPassData
            {
                internal TextureHandle source;
            }

            private sealed class BlurPassData
            {
                internal TextureHandle source;
                internal Material material;
            }

            public RadialSpeedBlurPass(string passName)
            {
                profilingSampler = new ProfilingSampler(passName);
            }

            public void Setup(Material material)
            {
                m_PassMaterial = material;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (m_PassMaterial == null)
                {
                    return;
                }

                UniversalResourceData resourcesData = frameData.Get<UniversalResourceData>();
                if (resourcesData.isActiveTargetBackBuffer || !resourcesData.activeColorTexture.IsValid())
                {
                    return;
                }

                TextureHandle activeColor = resourcesData.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(activeColor);
                desc.name = "_RadialSpeedBlurTemp";
                desc.msaaSamples = MSAASamples.None;
                desc.depthBufferBits = 0;
                desc.clearBuffer = false;

                TextureHandle tempColor = renderGraph.CreateTexture(desc);

                // Pass 1: Copy active color to temporary color texture
                using (var builder = renderGraph.AddRasterRenderPass<CopyPassData>("RadialSpeedBlur_Copy", out var copyData, profilingSampler))
                {
                    copyData.source = activeColor;
                    builder.UseTexture(copyData.source, AccessFlags.Read);
                    builder.SetRenderAttachment(tempColor, 0, AccessFlags.Write);
                    builder.SetRenderFunc((CopyPassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), 0f, false);
                    });
                }

                // Pass 2: 6-tap center-clear radial speed blur back to active color
                using (var builder = renderGraph.AddRasterRenderPass<BlurPassData>("RadialSpeedBlur_Apply", out var blurData, profilingSampler))
                {
                    blurData.source = tempColor;
                    blurData.material = m_PassMaterial;
                    builder.UseTexture(blurData.source, AccessFlags.Read);
                    builder.SetRenderAttachment(activeColor, 0, AccessFlags.Write);
                    builder.SetRenderFunc((BlurPassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                    });
                }
            }
        }
    }
}
