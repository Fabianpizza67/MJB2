using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.Vehicles
{
    public enum MirrorQuality : byte
    {
        /// <summary>No camera: a still picture of sky, horizon and road in the light of the time of day.</summary>
        Still = 0,
        /// <summary>A small picture, a quarter of the frames.</summary>
        Small = 1,
        /// <summary>A sharp picture, every frame.</summary>
        Full = 2
    }

    /// <summary>
    /// The mirrors of the car the local player sits in: one backward camera (no shadows, no post effects, short view, no small details) that
    /// renders into one texture. The interior mirror shows its middle, the side mirrors its left and right parts. Only one exists at a time.
    /// A truck has two tall mirrors with a camera each, because a trailer hides the road behind the middle: they take turns, so it costs the same.
    /// With <see cref="MirrorQuality.Still"/> there is no camera at all.
    /// </summary>
    public sealed class VehicleMirrors : MonoBehaviour
    {
        private const float Aspect = 8f / 3f;
        private const float TintSeconds = 1f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static Texture2D still;
        private float nextTint;

        public MirrorQuality Quality { get; private set; }

        /// <summary>What a level shows: always a real picture on High and Medium; the player can switch it off, or on at Low.</summary>
        public static MirrorQuality For(CityGame.Settings.GraphicsPreset level, int choice)
        {
            if (choice == 1 || choice == 0 && level == CityGame.Settings.GraphicsPreset.Low)
            {
                return MirrorQuality.Still;
            }
            return level == CityGame.Settings.GraphicsPreset.High ? MirrorQuality.Full : MirrorQuality.Small;
        }

        private const float TallAspect = 0.5f;

        private readonly Camera[] cameras = new Camera[2];
        private readonly RenderTexture[] textures = new RenderTexture[2];
        private readonly MeshRenderer[] glass = new MeshRenderer[2];
        private int count;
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

        public static VehicleMirrors Create(Transform car, VehicleModelMeshes meshes, Material mirrorMaterial, ushort missing, MirrorQuality quality)
        {
            GameObject root = new GameObject("Mirrors");
            root.transform.SetParent(car, false);
            VehicleMirrors m = root.AddComponent<VehicleMirrors>();
            m.Quality = quality;
            m.block = new MaterialPropertyBlock();
            bool tall = meshes.style.shape == VehicleShape.Semi;
            m.count = tall ? 2 : 1;
            for (int i = 0; i < m.count; i++)
            {
                int side = !tall ? 0 : i == 0 ? -1 : 1;
                if (side == 0 || !VehicleLooseParts.Has(missing, side < 0 ? VehicleLooseParts.MirrorLeft : VehicleLooseParts.MirrorRight))
                {
                    m.Add(i, side, meshes, mirrorMaterial, side == 0 ? m.GlassOf(meshes.mirrors, missing) : m.OneOf(meshes.mirrors, i));
                }
            }
            return m;
        }

        /// <summary>Only the left (0) or the right (1) face.</summary>
        private Mesh OneOf(Mesh all, int face)
        {
            int[] own = new int[6];
            System.Array.Copy(all.triangles, face * 6, own, 0, 6);
            Mesh mesh = Instantiate(all);
            mesh.SetTriangles(own, 0);
            if (face == 0)
            {
                ownGlass = mesh;
            }
            else
            {
                ownRight = mesh;
            }
            return mesh;
        }

        private Mesh ownRight;

        /// <summary>One picture and what shows it. Side 0 is the whole view behind a car, -1 and 1 the view along one side of a truck.</summary>
        private void Add(int at, int side, VehicleModelMeshes meshes, Material mirrorMaterial, Mesh mesh)
        {
            VehicleStyle style = meshes.style;
            bool full = Quality == MirrorQuality.Full;
            if (Quality != MirrorQuality.Still)
            {
                int width = side == 0 ? full ? 512 : 192 : full ? 192 : 72;
                int height = side == 0 ? full ? 192 : 72 : full ? 384 : 144;
                textures[at] = new RenderTexture(width, height, 16, RenderTextureFormat.Default) { name = "Car mirror", antiAliasing = 1 };
                textures[at].Create();
            }
            GameObject pane = new GameObject("MirrorGlass");
            pane.transform.SetParent(transform, false);
            pane.AddComponent<MeshFilter>().sharedMesh = mesh;
            glass[at] = pane.AddComponent<MeshRenderer>();
            glass[at].sharedMaterial = mirrorMaterial;
            glass[at].shadowCastingMode = ShadowCastingMode.Off;
            glass[at].receiveShadows = false;
            block.SetTexture("_BaseMap", textures[at] != null ? textures[at] : Still());
            glass[at].SetPropertyBlock(block);
            if (Quality == MirrorQuality.Still)
            {
                return;
            }

            GameObject camObject = new GameObject("MirrorCamera");
            camObject.transform.SetParent(transform, false);
            camObject.transform.localPosition = side == 0 ? new Vector3(0f, style.roofY - 0.05f, style.roofRearZ - 0.2f)
                : new Vector3(side * (style.halfWidth + 0.2f), style.beltY + 0.3f, style.windshieldBottomZ - 0.4f);
            // Along a truck: the own trailer on the inner edge, the road and the rear wheels in the rest.
            camObject.transform.localRotation = Quaternion.Euler(side == 0 ? 4f : 9f, 180f - side * 8f, 0f);
            Camera mirrorCamera = camObject.AddComponent<Camera>();
            cameras[at] = mirrorCamera;
            mirrorCamera.targetTexture = textures[at];
            mirrorCamera.fieldOfView = side == 0 ? 34f : 46f;
            mirrorCamera.nearClipPlane = 0.3f;
            mirrorCamera.farClipPlane = full ? 160f : 90f;
            mirrorCamera.aspect = side == 0 ? Aspect : TallAspect;
            // Leave out UI, labels and the small detail layers (9 Detail, 10 Labels, 11 DetailSmall).
            mirrorCamera.cullingMask = ~((1 << 5) | (1 << 9) | (1 << 10) | (1 << 11) | CityGame.Characters.CharacterStudio.LayerMask);
            mirrorCamera.allowHDR = false;
            mirrorCamera.allowMSAA = false;
            mirrorCamera.useOcclusionCulling = false;
            mirrorCamera.enabled = false;
            UniversalAdditionalCameraData data = camObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
        }

        private void LateUpdate()
        {
            if (Quality == MirrorQuality.Still)
            {
                if (Time.unscaledTime >= nextTint)
                {
                    nextTint = Time.unscaledTime + TintSeconds;
                    block.SetColor(BaseColor, StillTint(VehicleVisual.Night));
                    for (int i = 0; i < count; i++)
                    {
                        if (glass[i] != null)
                        {
                            glass[i].SetPropertyBlock(block);
                        }
                    }
                }
                return;
            }
            // A quarter of the frames is plenty for a small mirror; two mirrors take turns.
            frame++;
            bool full = Quality == MirrorQuality.Full;
            for (int i = 0; i < count; i++)
            {
                bool draw = full ? count == 1 || (frame & 1) == i : (frame & 3) == i * 2;
                if (cameras[i] != null && cameras[i].enabled != draw)
                {
                    cameras[i].enabled = draw;
                }
            }
        }

        /// <summary>The still picture in the light of now: full by day, dark blue at night.</summary>
        public static Color StillTint(float night)
        {
            return Color.Lerp(new Color(0.85f, 0.87f, 0.9f), new Color(0.05f, 0.06f, 0.1f), Mathf.Clamp01(night));
        }

        /// <summary>1 x 32 pixels: road below, a soft horizon, sky above.</summary>
        private static Texture2D Still()
        {
            if (still == null)
            {
                still = new Texture2D(1, 32, TextureFormat.RGBA32, false) { name = "Still mirror", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < 32; y++)
                {
                    float up = y / 31f;
                    Color road = Color.Lerp(new Color(0.2f, 0.21f, 0.22f), new Color(0.38f, 0.39f, 0.38f), up / 0.45f);
                    Color sky = Color.Lerp(new Color(0.78f, 0.84f, 0.88f), new Color(0.45f, 0.62f, 0.82f), (up - 0.45f) / 0.55f);
                    still.SetPixel(0, y, Color.Lerp(road, sky, Mathf.InverseLerp(0.4f, 0.5f, up)));
                }
                still.Apply(false, true);
            }
            return still;
        }

        public void Release()
        {
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < count; i++)
            {
                if (cameras[i] != null)
                {
                    cameras[i].targetTexture = null;
                }
                if (textures[i] != null)
                {
                    textures[i].Release();
                    Destroy(textures[i]);
                }
            }
            if (ownGlass != null)
            {
                Destroy(ownGlass);
            }
            if (ownRight != null)
            {
                Destroy(ownRight);
            }
        }
    }
}
