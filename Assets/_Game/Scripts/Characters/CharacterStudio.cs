using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.Characters
{
    /// <summary>
    /// A small hidden stage far below the city (out of every view distance, on its own layer) with one model, a pedestal
    /// and a camera. The creator shows it live in part of the screen; ID card portraits are rendered from it once into a
    /// texture. The studio camera draws only the studio layer, with no shadows and no post-processing, so it is cheap.
    /// </summary>
    public sealed class CharacterStudio : MonoBehaviour
    {
        public const int Layer = 30;
        public const int LayerMask = 1 << Layer;
        private static readonly Vector3 Origin = new Vector3(0f, -1000f, 0f);
        private static readonly Color Backdrop = new Color(0.78f, 0.8f, 0.83f);

        private static CharacterStudio instance;

        private Camera studioCamera;
        private CharacterModel model;
        private float yaw = 20f;
        private float framing;
        private float framingTarget;
        private float pitch;

        public static CharacterStudio Get()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("CharacterStudio");
                go.transform.position = Origin;
                instance = go.AddComponent<CharacterStudio>();
                instance.Build();
            }
            return instance;
        }

        /// <summary>Removes the studio layer from cameras that look at the world.</summary>
        public static void HideFromCameras(Camera[] cameras)
        {
            for (int i = 0; i < cameras.Length; i++)
            {
                if (instance == null || cameras[i] != instance.studioCamera)
                {
                    cameras[i].cullingMask &= ~LayerMask;
                }
            }
        }

        private void Build()
        {
            gameObject.layer = Layer;
            model = CharacterModel.Create(transform, Layer);
            model.SetStudio(true);

            GameObject pedestal = new GameObject("Pedestal");
            pedestal.layer = Layer;
            pedestal.transform.SetParent(transform, false);
            BodyMeshKit kit = new BodyMeshKit();
            kit.Ball(new Vector3(0f, -0.05f, 0f), new Vector3(0.55f, 0.05f, 0.55f), 16, 2, new Color32(150, 154, 160, 255));
            pedestal.AddComponent<MeshFilter>().sharedMesh = kit.ToMesh("StudioPedestal");
            MeshRenderer renderer = pedestal.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CharacterMeshCache.StudioMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            GameObject cameraObject = new GameObject("StudioCamera");
            cameraObject.layer = Layer;
            cameraObject.transform.SetParent(transform, false);
            studioCamera = cameraObject.AddComponent<Camera>();
            studioCamera.cullingMask = LayerMask;
            studioCamera.clearFlags = CameraClearFlags.SolidColor;
            studioCamera.backgroundColor = Backdrop;
            studioCamera.fieldOfView = 24f;
            studioCamera.nearClipPlane = 0.1f;
            studioCamera.farClipPlane = 20f;
            studioCamera.allowHDR = false;
            studioCamera.allowMSAA = false;
            studioCamera.depth = 10f;
            studioCamera.enabled = false;
            UniversalAdditionalCameraData data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            HideFromCameras(Camera.allCameras);
        }

        // ---------------------------------------------------------------- live preview (creator)

        /// <summary>Shows the studio in a part of the screen (0..1 viewport rect), or hides it.</summary>
        public void SetLive(bool on, Rect viewport)
        {
            studioCamera.rect = viewport;
            studioCamera.targetTexture = null;
            studioCamera.enabled = on;
            if (on)
            {
                Frame(true);
            }
        }

        /// <summary>Draws into a picture instead of on the screen, for the mirror beside the clothes pages; null stops it.</summary>
        public void SetMirror(RenderTexture picture)
        {
            studioCamera.rect = new Rect(0f, 0f, 1f, 1f);
            studioCamera.targetTexture = picture;
            studioCamera.enabled = picture != null;
            if (picture != null)
            {
                Frame(true);
            }
        }

        public void SetLooks(CharacterLooks looks)
        {
            model.Show(looks, true);
        }

        /// <summary>0 = whole body, 1 = head and shoulders.</summary>
        public void SetFraming(float target)
        {
            framingTarget = Mathf.Clamp01(target);
        }

        public void Turn(float degrees)
        {
            yaw = Mathf.Repeat(yaw + degrees, 360f);
        }

        private void LateUpdate()
        {
            if (!studioCamera.enabled)
            {
                return;
            }
            framing = Mathf.MoveTowards(framing, framingTarget, Time.unscaledDeltaTime * 2.5f);
            Frame(false);
        }

        private void Frame(bool snap)
        {
            if (snap)
            {
                framing = framingTarget;
            }
            float s = model.transform.localScale.y;
            float t = Mathf.SmoothStep(0f, 1f, framing);
            Vector3 look = new Vector3(0f, Mathf.Lerp(0.95f, 1.6f, t) * s, 0f);
            float distance = Mathf.Lerp(5.4f, 1.95f, t) * Mathf.Lerp(s, 1f, t);
            model.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            studioCamera.transform.localPosition = look + new Vector3(0f, Mathf.Lerp(0.15f, 0.02f, t), distance);
            studioCamera.transform.localRotation = Quaternion.LookRotation(look - studioCamera.transform.localPosition);
        }

        // ---------------------------------------------------------------- portraits (ID card)

        /// <summary>Renders a passport-style head shot of a look in one of the three poses into a new texture.</summary>
        public RenderTexture Portrait(CharacterLooks looks, byte pose, int width, int height)
        {
            bool wasLive = studioCamera.enabled;
            float oldYaw = yaw;
            float oldFraming = framing;
            float oldTarget = framingTarget;
            Rect oldRect = studioCamera.rect;
            Color oldBackground = studioCamera.backgroundColor;

            RenderTexture texture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32) { name = "IdPortrait", antiAliasing = 1 };
            model.Show(looks, true);
            yaw = pose == 1 ? 32f : 0f;
            pitch = pose == 2 ? -9f : 0f;
            framing = 1f;
            framingTarget = 1f;
            studioCamera.rect = new Rect(0f, 0f, 1f, 1f);
            studioCamera.backgroundColor = new Color(0.86f, 0.89f, 0.92f);
            Frame(true);
            studioCamera.transform.localPosition += new Vector3(0f, 0f, -0.2f);

            RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest { destination = texture };
            if (RenderPipeline.SupportsRenderRequest(studioCamera, request))
            {
                RenderPipeline.SubmitRenderRequest(studioCamera, request);
            }
            else
            {
                studioCamera.targetTexture = texture;
                studioCamera.Render();
                studioCamera.targetTexture = null;
            }

            pitch = 0f;
            yaw = oldYaw;
            framing = oldFraming;
            framingTarget = oldTarget;
            studioCamera.rect = oldRect;
            studioCamera.backgroundColor = oldBackground;
            studioCamera.enabled = wasLive;
            if (wasLive)
            {
                Frame(false);
            }
            return texture;
        }

        /// <summary>After a portrait the live preview must show the look being edited again.</summary>
        public void Restore(CharacterLooks editing)
        {
            model.Show(editing, true);
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
