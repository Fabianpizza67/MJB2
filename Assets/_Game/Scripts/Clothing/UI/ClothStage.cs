using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Clothing.Drawing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.Clothing.UI
{
    /// <summary>
    /// The body in the clothes designer: one standing person with the piece of clothing on, far below the city, drawn into a small picture. It is only drawn again when
    /// something changed.
    /// </summary>
    public sealed class ClothStage : MonoBehaviour
    {
        public const int Wide = 560;
        public const int High = 800;
        private static readonly Vector3 Origin = new Vector3(60f, -1000f, 0f);

        private Camera look;
        private MeshFilter body;
        private CharacterLooks looks;
        private int step = -1;
        private int frames;
        private float yaw;
        private float pitch;
        private float away = 1.6f;
        private Vector3 middle = new Vector3(0f, 1f, 0f);

        public RenderTexture Picture { get; private set; }

        /// <summary>Where every dot of the pattern is on this body.</summary>
        public ClothSurface Surface { get; private set; }

        public static ClothStage Create()
        {
            GameObject go = new GameObject("ClothStage") { layer = CharacterStudio.Layer };
            go.transform.position = Origin;
            ClothStage stage = go.AddComponent<ClothStage>();
            stage.Build();
            return stage;
        }

        private void Build()
        {
            GameObject model = new GameObject("Body") { layer = CharacterStudio.Layer };
            model.transform.SetParent(transform, false);
            body = model.AddComponent<MeshFilter>();
            MeshRenderer seen = model.AddComponent<MeshRenderer>();
            seen.sharedMaterial = CharacterMeshCache.StudioMaterial;
            seen.shadowCastingMode = ShadowCastingMode.Off;
            GameObject eye = new GameObject("Camera") { layer = CharacterStudio.Layer };
            eye.transform.SetParent(transform, false);
            look = eye.AddComponent<Camera>();
            look.cullingMask = CharacterStudio.LayerMask;
            look.clearFlags = CameraClearFlags.SolidColor;
            look.backgroundColor = new Color(0.78f, 0.8f, 0.83f);
            look.fieldOfView = 30f;
            look.nearClipPlane = 0.05f;
            look.farClipPlane = 12f;
            look.allowHDR = false;
            look.allowMSAA = true;
            look.depth = 9f;
            UniversalAdditionalCameraData data = eye.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            Picture = new RenderTexture(Wide, High, 16, RenderTextureFormat.ARGB32) { name = "ClothStage", antiAliasing = 2 };
            look.targetTexture = Picture;
            look.enabled = false;
        }

        /// <summary>Somebody with this on and nothing else but underwear, so that it can be seen from all sides.</summary>
        /// <param name="design">The number of the design; <see cref="DesignTextures.Drawing"/> for the one that is being made.</param>
        public void Show(string item, int design)
        {
            ClothesSlot slot = ClothesCatalog.Of(item).slot;
            CharacterLooks next = PlayerCharacter.Local != null ? PlayerCharacter.Local.Looks : CharacterLooks.Default;
            next.uniform = 0;
            WornClothes worn = new WornClothes { Dressed = true };
            worn.Set(slot, item, ClothesMark.Make(0, design));
            next.clothes = worn;
            Mesh mesh = CharacterMeshCache.Acquire(next, CharacterMeshCache.Finest);
            Free();
            looks = next;
            step = CharacterMeshCache.Finest;
            body.sharedMesh = mesh;
            Surface = design == DesignTextures.Drawing ? new ClothSurface(mesh) : null;
            Bounds room = Surface != null ? Surface.Room : ClothSurface.RoomOf(mesh);
            middle = room.center;
            away = Mathf.Clamp(room.size.magnitude * 1.55f, 0.35f, 4.5f);
            yaw = slot == ClothesSlot.Shoes ? 35f : slot == ClothesSlot.Bag ? -40f : 12f;
            pitch = slot == ClothesSlot.Shoes ? 25f : 5f;
            Again();
        }

        private void Free()
        {
            if (step >= 0)
            {
                CharacterMeshCache.Release(looks, step);
                step = -1;
            }
        }

        /// <summary>Draws the picture again in the next frames.</summary>
        public void Again()
        {
            frames = 2;
        }

        public void Turn(float across, float up)
        {
            yaw = Mathf.Repeat(yaw + across, 360f);
            pitch = Mathf.Clamp(pitch + up, -80f, 80f);
            Again();
        }

        /// <summary>Seen from one side: 0 the front, 180 the back.</summary>
        public void Face(float degrees)
        {
            yaw = Mathf.Repeat(degrees, 360f);
            Again();
        }

        /// <summary>How many dots of the picture one metre on the body is, about.</summary>
        public float DotsPerMetre => High / (2f * Mathf.Max(0.1f, away - 0.1f) * Mathf.Tan(look.fieldOfView * 0.5f * Mathf.Deg2Rad));

        public void Zoom(float steps)
        {
            away = Mathf.Clamp(away * Mathf.Pow(1.12f, steps), 0.25f, 5f);
            Again();
        }

        private void LateUpdate()
        {
            look.enabled = frames > 0;
            if (frames <= 0)
            {
                return;
            }
            frames--;
            // The studio takes this layer off every camera when it is made.
            look.cullingMask = CharacterStudio.LayerMask;
            Place();
        }

        private void Place()
        {
            // The body turns and the camera stays in front, so the light always comes from the same side.
            body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 at = body.transform.localRotation * middle;
            Quaternion tilt = Quaternion.Euler(-pitch, 0f, 0f);
            look.transform.localPosition = at + tilt * new Vector3(0f, 0f, away);
            look.transform.localRotation = Quaternion.LookRotation(at - look.transform.localPosition);
        }

        /// <summary>What is under a point of the picture, from (0, 0) at the bottom left to (1, 1).</summary>
        public bool Under(Vector2 point, out ClothSurface.Hit hit)
        {
            hit = default;
            if (Surface == null)
            {
                return false;
            }
            Place();
            Ray ray = look.ViewportPointToRay(new Vector3(point.x, point.y, 0f));
            return Surface.Ray(body.transform.InverseTransformPoint(ray.origin), body.transform.InverseTransformDirection(ray.direction), out hit);
        }

        private void OnDestroy()
        {
            Free();
            if (Picture != null)
            {
                Picture.Release();
                Destroy(Picture);
            }
        }
    }
}
