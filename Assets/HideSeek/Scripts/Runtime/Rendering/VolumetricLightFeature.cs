using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Game.HideSeek.Rendering
{
    /// <summary>
    /// Light shafts in the air (HideSeekVolumetric.shader): sunlight through windows and trees, and a soft glow round
    /// lamps. Works at half size after the opaque and see-through objects, and only while a map with MapVisuals is open.
    /// </summary>
    public sealed class VolumetricLightFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader _shader;

        private Material _material;
        private ShaftsPass _pass;

        public override void Create()
        {
            CoreUtils.Destroy(_material);
            _material = _shader != null ? CoreUtils.CreateEngineMaterial(_shader) : null;
            _pass = new ShaftsPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            var map = MapVisuals.Current;
            if (_material == null || map == null || map.Shafts <= 0f) return;
            // A camera that sees nothing is a blinded Seeker: not one ray of light may reach it.
            if (camera.cameraType != CameraType.Game || camera.cullingMask == 0) return;
            _pass.Material = _material;
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        private sealed class ShaftsPass : ScriptableRenderPass
        {
            private static readonly int BlurStepId = Shader.PropertyToID("_HSBlurStep");
            private static readonly Vector4 FullScreen = new Vector4(1f, 1f, 0f, 0f);

            public Material Material;

            private class PassData
            {
                public TextureHandle Source;
                public Material Material;
                public int Pass;
                public Vector4 Step;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                if (!resources.cameraDepthTexture.IsValid()) return;
                var size = camera.cameraTargetDescriptor;
                var desc = new TextureDesc(Mathf.Max(1, size.width / 2), Mathf.Max(1, size.height / 2))
                {
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HideSeek Shafts",
                };
                var shafts = graph.CreateTexture(desc);
                desc.name = "HideSeek Shafts Smooth";
                var smooth = graph.CreateTexture(desc);
                Draw(graph, resources, "HideSeek light shafts", TextureHandle.nullHandle, shafts, 0, Vector4.zero);
                Draw(graph, resources, "HideSeek shafts smooth across", shafts, smooth, 1, new Vector4(1f / desc.width, 0f));
                Draw(graph, resources, "HideSeek shafts smooth down", smooth, shafts, 1, new Vector4(0f, 1f / desc.height));
                Draw(graph, resources, "HideSeek shafts add", shafts, resources.activeColorTexture, 2, Vector4.zero);
            }

            private void Draw(RenderGraph graph, UniversalResourceData resources, string name, TextureHandle source, TextureHandle target, int pass, Vector4 step)
            {
                using var builder = graph.AddRasterRenderPass<PassData>(name, out var data);
                data.Source = source;
                data.Material = Material;
                data.Pass = pass;
                data.Step = step;
                if (source.IsValid()) builder.UseTexture(source);
                if (pass != 1) builder.UseTexture(resources.cameraDepthTexture);
                if (pass == 0)
                {
                    if (resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture);
                    builder.UseAllGlobalTextures(true);
                }
                builder.AllowGlobalStateModification(true);
                builder.SetRenderAttachment(target, 0, pass == 2 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(BlurStepId, d.Step);
                    if (d.Source.IsValid()) Blitter.BlitTexture(context.cmd, d.Source, FullScreen, d.Material, d.Pass);
                    else Blitter.BlitTexture(context.cmd, FullScreen, d.Material, d.Pass);
                });
            }
        }
    }
}
