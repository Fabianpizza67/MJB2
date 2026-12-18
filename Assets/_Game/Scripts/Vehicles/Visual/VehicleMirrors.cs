using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Cheap mirrors for the car the local player sits in: one small backward camera (256x96, no shadows, no post effects, short view,
    /// no small details) that renders every second frame into one texture. The interior mirror shows its middle, the side mirrors its
    /// left and right parts. Only one exists at a time, and it is switched off on Low unless the player turns mirrors on.
    /// </summary>
    public sealed class VehicleMirrors : MonoBehaviour
    {
        private const int Width = 256;
        private const int Height = 96;
        private const float FarClip = 120f;

        private Camera mirrorCamera;
        private RenderTexture texture;
        private MeshRenderer glassRenderer;
        private MaterialPropertyBlock block;
        private int frame;
        private Mesh ownGlass;

        /// <summary>The mirror faces without those that fell off (two triangles each: left, right, inside).</summary>
        private Mesh GlassOf(Mesh all, ushort missing)
        {
            bool left = VehicleLooseParts.Has(missing, VehicleLooseParts.MirrorLeft);
            bool right = VehicleLooseParts.Has(missing, VehicleLooseParts.MirrorRight);
            if (!left && !right)
            {
                return all;
            }
            System.Collections.Generic.List<int> triangles = new System.Collections.Generic.List<int>(all.triangles);
            if (right)
            {
                triangles.RemoveRange(6, 6);
            }
            if (left)
            {
                triangles.RemoveRange(0, 6);
            }
            ownGlass = Instantiate(all);
            ownGlass.SetTriangles(triangles, 0);
            return ownGlass;
        }

        public static VehicleMirrors Create(Transform car, VehicleModelMeshes meshes, Material mirrorMaterial, ushort missing)
        {
            VehicleStyle style = meshes.style;
            GameObject root = new GameObject("Mirrors");
            root.transform.SetParent(car, false);
            VehicleMirrors m = root.AddComponent<VehicleMirrors>();
            m.texture = new RenderTexture(Width, Height, 16, RenderTextureFormat.Default) { name = "Car mirror", antiAliasing = 1 };
            m.texture.Create();

            GameObject glass = new GameObject("MirrorGlass");
            glass.transform.SetParent(root.transform, false);
            glass.AddComponent<MeshFilter>().sharedMesh = m.GlassOf(meshes.mirrors, missing);
            m.glassRenderer = glass.AddComponent<MeshRenderer>();
            m.glassRenderer.sharedMaterial = mirrorMaterial;
            m.glassRenderer.shadowCastingMode = ShadowCastingMode.Off;
            m.glassRenderer.receiveShadows = false;
            m.block = new MaterialPropertyBlock();
            m.block.SetTexture("_BaseMap", m.texture);
            m.glassRenderer.SetPropertyBlock(m.block);

            GameObject camObject = new GameObject("MirrorCamera");
            camObject.transform.SetParent(root.transform, false);
            camObject.transform.localPosition = new Vector3(0f, style.roofY - 0.05f, style.roofRearZ - 0.2f);
            camObject.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            m.mirrorCamera = camObject.AddComponent<Camera>();
            m.mirrorCamera.targetTexture = m.texture;
            m.mirrorCamera.fieldOfView = 34f;
            m.mirrorCamera.nearClipPlane = 0.3f;
            m.mirrorCamera.farClipPlane = FarClip;
            m.mirrorCamera.aspect = Width / (float)Height;
            // Leave out UI, labels and the small detail layers (9 Detail, 10 Labels, 11 DetailSmall).
            m.mirrorCamera.cullingMask = ~((1 << 5) | (1 << 9) | (1 << 10) | (1 << 11));
            m.mirrorCamera.allowHDR = false;
            m.mirrorCamera.allowMSAA = false;
            m.mirrorCamera.useOcclusionCulling = false;
            m.mirrorCamera.enabled = false;
            UniversalAdditionalCameraData data = camObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
            return m;
        }

        private void LateUpdate()
        {
            // Every second frame is plenty for a mirror.
            frame++;
            if ((frame & 1) == 0 && mirrorCamera != null)
            {
                mirrorCamera.enabled = true;
            }
            else if (mirrorCamera != null)
            {
                mirrorCamera.enabled = false;
            }
        }

        public void Release()
        {
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (mirrorCamera != null)
            {
                mirrorCamera.targetTexture = null;
            }
            if (ownGlass != null)
            {
                Destroy(ownGlass);
            }
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
        }
    }
}
