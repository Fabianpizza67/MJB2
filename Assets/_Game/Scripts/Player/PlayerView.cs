using CityGame.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CityGame.Player
{
    /// <summary>
    /// Owner-only presentation: first-person camera, local look (yaw + pitch), cursor lock,
    /// and hiding the own body. Runs nothing for remote players.
    /// Yaw is applied to the camera immediately so looking never waits for the server;
    /// the server receives the yaw with the movement commands and rotates the body for everyone else.
    /// </summary>
    public class PlayerView : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private PlayerController controller;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;
        [SerializeField] private Renderer[] bodyRenderers;

        [Header("Look")]
        [SerializeField, Tooltip("Degrees per pixel of mouse movement.")]
        private float mouseSensitivity = 0.1f;
        [SerializeField, Tooltip("Degrees per second at full stick deflection.")]
        private float stickSensitivity = 180f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        /// <summary>How far the head turns left or right inside a vehicle.</summary>
        public const float MaxMountYaw = 150f;

        private InputAction lookAction;
        private InputAction interactAction;
        private InputAction releaseCursorAction;

        private float yaw;
        private float pitch;
        private float mountYaw;
        private bool wasMounted;
        private Camera sceneCamera;
        private bool uiWasOpen;
        private Vector3 eyePosition;

        /// <summary>Current local look yaw in degrees (owner only).</summary>
        public float Yaw => yaw;

        /// <summary>Current local look pitch in degrees, positive = down (owner only). Sent so others see the head follow.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public float Pitch => float.IsNaN(TestPitch) ? pitch : TestPitch;

        /// <summary>Automatic test clients look up or down with this (NaN = use the real look).</summary>
        public static float TestPitch { get; set; } = float.NaN;
#else
        public float Pitch => pitch;
#endif

        /// <summary>True while the cursor is captured, no menu window is open and gameplay input should be read.</summary>
        public bool HasControl => Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen;

        private void Awake()
        {
            eyePosition = playerCamera.transform.localPosition;
            SetOwnerCameraActive(false);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                return;
            }

            lookAction = controls.FindAction("Player/Look", true);
            interactAction = controls.FindAction("Player/Interact", true);
            releaseCursorAction = controls.FindAction("System/ReleaseCursor", true);
            lookAction.Enable();
            interactAction.Enable();
            releaseCursorAction.Enable();

            yaw = transform.eulerAngles.y;
            pitch = 0f;

            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                // Keep the shadow so the owner still sees themselves on the ground.
                bodyRenderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

            sceneCamera = Camera.main;
            if (sceneCamera != null && sceneCamera != playerCamera)
            {
                sceneCamera.gameObject.SetActive(false);
            }

            SetOwnerCameraActive(true);
            LockCursor();
        }

        public override void OnNetworkDespawn()
        {
            if (!IsOwner)
            {
                return;
            }

            lookAction.Disable();
            interactAction.Disable();
            releaseCursorAction.Disable();

            SetOwnerCameraActive(false);
            if (sceneCamera != null)
            {
                sceneCamera.gameObject.SetActive(true);
            }

            UnlockCursor();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (UiFocus.IsOpen || PhoneFocus.Active)
            {
                // A menu window or the phone owns the mouse: keep the cursor free and ignore look input.
                uiWasOpen = true;
                if (Cursor.lockState != CursorLockMode.None)
                {
                    UnlockCursor();
                }
                return;
            }
            if (uiWasOpen)
            {
                // The last window just closed: go straight back to playing.
                uiWasOpen = false;
                LockCursor();
                // The Esc that closed the window must not free the cursor again.
                return;
            }

            if (releaseCursorAction.WasPressedThisFrame())
            {
                UnlockCursor();
                return;
            }

            if (!HasControl)
            {
                if (interactAction.WasPressedThisFrame() && Application.isFocused)
                {
                    LockCursor();
                }
                return;
            }

            Vector2 look = lookAction.ReadValue<Vector2>();
            InputControl activeControl = lookAction.activeControl;
            bool isPointerDelta = activeControl != null && activeControl.device is Pointer;
            float scale = isPointerDelta ? mouseSensitivity : stickSensitivity * Time.deltaTime;

            if (controller.Mount != null)
            {
                // In a vehicle the look is relative to the vehicle and cannot turn all the way round.
                mountYaw = Mathf.Clamp(mountYaw + look.x * scale, -MaxMountYaw, MaxMountYaw);
            }
            else
            {
                yaw = Mathf.Repeat(yaw + look.x * scale, 360f);
            }
            pitch = Mathf.Clamp(pitch - look.y * scale, minPitch, maxPitch);
        }

        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            IPlayerMount mount = controller.Mount;
            if (mount != null)
            {
                if (!wasMounted)
                {
                    // Getting in: look straight ahead through the windscreen.
                    wasMounted = true;
                    mountYaw = 0f;
                    pitch = 6f;
                }
                Transform eye = mount.EyeAnchor;
                playerCamera.transform.SetPositionAndRotation(eye.position, eye.rotation * Quaternion.Euler(pitch, mountYaw, 0f));
                return;
            }
            if (wasMounted)
            {
                // Getting out: keep looking where the camera looked.
                wasMounted = false;
                yaw = Mathf.Repeat(playerCamera.transform.eulerAngles.y, 360f);
                pitch = 0f;
            }

            // After a correction by the server the camera glides to the right place instead of jumping.
            playerCamera.transform.SetPositionAndRotation(transform.TransformPoint(eyePosition) + controller.Glide, Quaternion.Euler(pitch, yaw, 0f));
        }

        private void SetOwnerCameraActive(bool active)
        {
            playerCamera.enabled = active;
            audioListener.enabled = active;
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
