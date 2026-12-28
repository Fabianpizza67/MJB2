using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CityGame.World
{
    /// <summary>
    /// Keeps the picture of the frame before at half size, with how far everything was. Wet streets, water, glass and cars look in it for what they
    /// mirror. Only on High and Ultra and only for the player's own view; mirrors and maps do without.
    /// </summary>
    public sealed class CityReflections : ScriptableRendererFeature
    {
        private const float Reach = 55f;
        private Material material;
        private KeepPass keep;
        private BeginPass begin;

        /// <summary>Steps along the mirrored way, for High and Ultra.</summary>
        public static int Steps => QualityTier.Ultra ? 26 : 16;

        private static readonly int MirrorId = Shader.PropertyToID("_CityMirror");
        private static readonly int ViewId = Shader.PropertyToID("_CityLastView");
        private static readonly int PictureId = Shader.PropertyToID("_CityLastPicture");
        private static readonly int DepthId = Shader.PropertyToID("_CityLastDepth");

        public override void Create()
        {
            keep?.Dispose();
            begin = new BeginPass { renderPassEvent = RenderPassEvent.BeforeRenderingOpaques };
            keep = new KeepPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            begin.keep = keep;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            if (material == null)
            {
                Material source = Resources.Load<Material>("World/KeepPicture");
                if (source == null)
                {
                    return;
                }
                material = source;
            }
            keep.material = material;
            bool own = renderingData.cameraData.cameraType == CameraType.Game && camera.CompareTag("MainCamera") && renderingData.cameraData.renderType == CameraRenderType.Base;
            begin.own = own;
            renderer.EnqueuePass(begin);
            if (own)
            {
                keep.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(keep);
            }
        }

        protected override void Dispose(bool disposing)
        {
            keep?.Dispose();
            keep = null;
        }

        private sealed class BeginData
        {
            public Vector4 mirror;
            public Matrix4x4 view;
            public RTHandle picture;
            public RTHandle depth;
        }

        /// <summary>Tells the shaders of this camera whether there is a picture to look in.</summary>
        private sealed class BeginPass : ScriptableRenderPass
        {
            public KeepPass keep;
            public bool own;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                using (IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("City mirror begin", out BeginData data))
                {
                    Camera camera = frame.Get<UniversalCameraData>().camera;
                    bool there = own && keep.Has(camera);
                    data.mirror = there ? new Vector4(Steps, Reach, 0f, 0f) : Vector4.zero;
                    data.view = keep.LastView;
                    data.picture = there ? keep.Picture : null;
                    data.depth = there ? keep.Depth : null;
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((BeginData d, UnsafeGraphContext context) =>
                    {
                        context.cmd.SetGlobalVector(MirrorId, d.mirror);
                        context.cmd.SetGlobalMatrix(ViewId, d.view);
                        CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        cmd.SetGlobalTexture(PictureId, d.picture != null ? d.picture.rt : (Texture)Texture2D.blackTexture);
                        cmd.SetGlobalTexture(DepthId, d.depth != null ? d.depth.rt : (Texture)Texture2D.blackTexture);
                    });
                }
            }
        }

        private sealed class KeepData
        {
            public TextureHandle color;
            public TextureHandle sceneDepth;
            public RTHandle picture;
            public RTHandle depth;
            public Material material;
            public Vector4 scale;
        }

        /// <summary>After everything solid and the sky: keeps it for the next frame.</summary>
        private sealed class KeepPass : ScriptableRenderPass
        {
            public Material material;
            public RTHandle Picture;
            public RTHandle Depth;
            public Matrix4x4 LastView { get; private set; } = Matrix4x4.identity;
            private Camera of;
            private int frame = -10;

            public bool Has(Camera camera)
            {
                return Picture != null && Depth != null && of == camera && Time.frameCount - frame < 4;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer context)
            {
                UniversalResourceData resources = context.Get<UniversalResourceData>();
                UniversalCameraData view = context.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer || material == null)
                {
                    return;
                }
                int width = Mathf.Max(64, view.cameraTargetDescriptor.width / 2);
                int height = Mathf.Max(64, view.cameraTargetDescriptor.height / 2);
                RenderTextureDescriptor d = new RenderTextureDescriptor(width, height, RenderTextureFormat.RGB111110Float, 0) { useMipMap = true, autoGenerateMips = false, sRGB = false };
                RenderingUtils.ReAllocateHandleIfNeeded(ref Picture, d, FilterMode.Trilinear, TextureWrapMode.Clamp, name: "City last picture");
                RenderTextureDescriptor z = new RenderTextureDescriptor(width, height, RenderTextureFormat.RFloat, 0) { sRGB = false };
                RenderingUtils.ReAllocateHandleIfNeeded(ref Depth, z, FilterMode.Point, TextureWrapMode.Clamp, name: "City last depth");
                of = view.camera;
                frame = Time.frameCount;
                LastView = view.camera.projectionMatrix * view.camera.worldToCameraMatrix;
                using (IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("City keep picture", out KeepData data))
                {
                    data.color = resources.activeColorTexture;
                    data.sceneDepth = resources.cameraDepthTexture;
                    data.picture = Picture;
                    data.depth = Depth;
                    data.material = material;
                    data.scale = new Vector4(1f, 1f, 0f, 0f);
                    builder.UseTexture(data.color);
                    builder.UseTexture(data.sceneDepth);
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((KeepData k, UnsafeGraphContext c) =>
                    {
                        CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(c.cmd);
                        CoreUtils.SetRenderTarget(cmd, k.picture);
                        Blitter.BlitTexture(cmd, k.color, k.scale, k.material, 0);
                        cmd.GenerateMips(k.picture.rt);
                        CoreUtils.SetRenderTarget(cmd, k.depth);
                        Blitter.BlitTexture(cmd, k.sceneDepth, k.scale, k.material, 1);
                    });
                }
            }

            public void Dispose()
            {
                Picture?.Release();
                Depth?.Release();
                Picture = null;
                Depth = null;
            }
        }
    }
}
