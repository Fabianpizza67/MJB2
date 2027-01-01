using CityGame.Core;
using CityGame.Player.Deck;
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
    public partial class PlayerView : NetworkBehaviour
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
        private float walkingFov;

        /// <summary>Getting into or out of a seat takes this long for the view; the server has decided long before.</summary>
        public const float SlideSeconds = 1f;
        private const float LongestSlide = 5f;
        private float slide = SlideSeconds;
        private Vector3 slideFrom;
        private Vector3 slideDoor;
        private Quaternion slideTurn;
        private float slideFov;
        private IPlayerMount lastMount;

        /// <summary>The slide runs in the space of this vehicle, so it is the same standing still and at full speed. Null for the world.</summary>
        private Transform slideRoot;
        private float deckHeight;

        /// <summary>The way the camera looks in the world, also when <see cref="Yaw"/> is measured in a vehicle.</summary>
        public float WorldYaw => controller.Mount != null ? playerCamera.transform.eulerAngles.y : yaw;

        /// <summary>Stepping on board to walk around there: from now on the look is measured in the vehicle, and goes on where it was.</summary>
        public void ToDeck(Transform root)
        {
            yaw = Mathf.Repeat(playerCamera.transform.eulerAngles.y - root.eulerAngles.y, 360f);
        }

        /// <summary>The view is on its way into or out of a seat.</summary>
        public bool IsSliding => slide < SlideSeconds;

        /// <summary>Current local look yaw in degrees (owner only).</summary>
        public float Yaw => yaw;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>In a vehicle: how far the view is turned from straight ahead, right is positive (owner only).</summary>
        public float SeatYaw => float.IsNaN(TestSeatYaw) ? mountYaw : TestSeatYaw;

        /// <summary>Automatic test clients look aside in their seat with this (NaN = use the real look).</summary>
        public static float TestSeatYaw { get; set; } = float.NaN;
#else
        /// <summary>In a vehicle: how far the view is turned from straight ahead, right is positive (owner only).</summary>
        public float SeatYaw => mountYaw;
#endif

        /// <summary>The recoil of a gun: degrees up and to the side.</summary>
        public void Kick(float up, float side)
        {
            pitch = Mathf.Clamp(pitch - up, minPitch, maxPitch);
            yaw = Mathf.Repeat(yaw + side, 360f);
        }

        /// <summary>Current local look pitch in degrees, positive = down (owner only). Sent so others see the head follow.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public float Pitch => float.IsNaN(TestPitch) ? pitch : TestPitch;

        /// <summary>Automatic test clients look up or down with this (NaN = use the real look).</summary>
        public static float TestPitch { get; set; } = float.NaN;

        /// <summary>Automatic test clients look at a place with this, as with the mouse.</summary>
        public void TestLookAt(Vector3 point)
        {
            Vector3 way = point - playerCamera.transform.position;
            way = controller.OnDeck != null ? controller.OnDeck.Vehicle.InverseTransformDirection(way) : controller.Mount?.EyeAnchor != null ? controller.Mount.EyeAnchor.InverseTransformDirection(way) : way;
            yaw = Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 360f);
            pitch = Mathf.Clamp(-Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, minPitch, maxPitch);
        }

        public Transform TestEye => playerCamera.transform;
#else
        public float Pitch => pitch;
#endif

        /// <summary>True while the cursor is captured, no menu window is open and gameplay input should be read.</summary>
        public bool HasControl => Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen;

        private void Awake()
        {
            eyePosition = playerCamera.transform.localPosition;
            walkingFov = playerCamera.fieldOfView;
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

            if (controller.Mount != null && controller.OnDeck == null)
            {
                // In a vehicle the look is relative to the vehicle and cannot turn all the way round.
                mountYaw = Mathf.Clamp(mountYaw + look.x * scale, -MaxMountYaw, MaxMountYaw);
            }
            else
            {
                yaw = Mathf.Repeat(yaw + look.x * scale, 360f);
            }
            bool seated = controller.Mount != null && controller.OnDeck == null;
            pitch = Mathf.Clamp(pitch - look.y * scale, seated ? controller.Mount.LookUp : minPitch, seated ? controller.Mount.LookDown : maxPitch);
        }

        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            IPlayerMount mount = controller.Mount;
            if (mount is DeckMount deck)
            {
                if (lastMount != mount)
                {
                    StartSlide(mount, deck.Vehicle);
                    wasMounted = true;
                    lastMount = mount;
                    deckHeight = deck.Local.y;
                }
                ShowDeck(deck);
                return;
            }
            if (mount != null)
            {
                if (lastMount is DeckMount)
                {
                    // From their feet onto a seat on board.
                    mountYaw = 0f;
                    pitch = 6f;
                    StartSlide(mount, mount.Vehicle);
                }
                else if (!wasMounted)
                {
                    // Getting in: look straight ahead through the windscreen.
                    mountYaw = 0f;
                    pitch = 6f;
                    StartSlide(mount, null);
                }
                wasMounted = true;
                lastMount = mount;
                Transform eye = mount.EyeAnchor;
                Show(eye.position, eye.rotation * Quaternion.Euler(Pitch, SeatYaw, 0f), mount.FieldOfView);
                return;
            }
            if (wasMounted)
            {
                // Getting out: keep looking where the camera looked.
                wasMounted = false;
                yaw = Mathf.Repeat(playerCamera.transform.eulerAngles.y, 360f);
                pitch = 0f;
                StartSlide(lastMount, null);
                lastMount = null;
            }

            // After a correction by the server the camera glides to the right place instead of jumping.
            bool lies = Life.PlayerLife.Local != null && Life.PlayerLife.Local.Status.Stance == Characters.Animation.Stance.Down;
            lying = Mathf.MoveTowards(lying, lies ? 1f : 0f, Time.deltaTime * 2.2f);
            Vector3 eyes = lying > 0f ? Vector3.Lerp(eyePosition, new Vector3(0f, 0.34f, -0.35f), Mathf.SmoothStep(0f, 1f, lying)) : eyePosition;
            Vector3 at = transform.TransformPoint(eyes) + controller.Glide;
            Quaternion way = Quaternion.Euler(pitch, yaw, lying * 11f);
            FromFurniture(ref at, ref way);
            Show(at, way, walkingFov);
        }

        /// <summary>0 on the feet, 1 flat on the ground.</summary>
        private float lying;

        /// <summary>On board: the eyes above the feet, turned with the vehicle. Steps of a stair are smoothed.</summary>
        private void ShowDeck(DeckMount deck)
        {
            Transform root = deck.Vehicle;
            Vector3 local = deck.Local + controller.Glide;
            deckHeight = Mathf.Abs(local.y - deckHeight) > 1f ? local.y : Mathf.Lerp(deckHeight, local.y, 1f - Mathf.Exp(-14f * Time.deltaTime));
            local.y = deckHeight + (Life.PlayerLife.Local != null && Life.PlayerLife.Local.Status.Stance == Characters.Animation.Stance.Down ? 0.34f : deck.Deck.Shape.eye);
            Quaternion turn = Vehicles.VehicleClientSettings.ReduceShake ? Quaternion.Euler(0f, root.eulerAngles.y, 0f) : root.rotation;
            Show(root.TransformPoint(local), turn * Quaternion.Euler(pitch, yaw, 0f), walkingFov);
        }

        private void StartSlide(IPlayerMount through, Transform root)
        {
            slideRoot = root;
            slideFrom = playerCamera.transform.position;
            slideTurn = playerCamera.transform.rotation;
            slideFov = playerCamera.fieldOfView;
            // A car that is already gone has no door to slide past.
            bool there = through != null && through.EyeAnchor != null;
            slideDoor = there ? through.DoorPoint : slideFrom;
            slide = there ? 0f : SlideSeconds;
            if (root != null)
            {
                slideDoor = root.InverseTransformPoint(slideDoor);
                slideFrom = root.InverseTransformPoint(slideFrom);
                slideTurn = Quaternion.Inverse(root.rotation) * slideTurn;
            }
        }

        /// <summary>Puts the camera where it belongs, or somewhere on the way there while sliding through a door.</summary>
        private void Show(Vector3 position, Quaternion rotation, float fov)
        {
            if (slide < SlideSeconds)
            {
                slide += Time.deltaTime;
                bool inside = slideRoot != null;
                Vector3 slideFrom = inside ? slideRoot.TransformPoint(this.slideFrom) : this.slideFrom;
                Vector3 slideDoor = inside ? slideRoot.TransformPoint(this.slideDoor) : this.slideDoor;
                Quaternion slideTurn = inside ? slideRoot.rotation * this.slideTurn : this.slideTurn;
                if ((position - slideFrom).sqrMagnitude > LongestSlide * LongestSlide)
                {
                    // Put somewhere else by the server: no sliding through half the city.
                    slide = SlideSeconds;
                }
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(slide / SlideSeconds));
                position = SlidePoint(slideFrom, slideDoor, position, t);
                rotation = Quaternion.Slerp(slideTurn, rotation, t);
                fov = Mathf.Lerp(slideFov, fov, t);
            }
            // What a head injury or a drug does to the sight. Only the picture: where somebody really looks stays the same.
            rotation *= Medical.UI.Senses.Turn;
            fov = Medical.UI.Senses.Fov == 0f ? fov : Mathf.Clamp(fov + Medical.UI.Senses.Fov, 30f, 110f);
            playerCamera.transform.SetPositionAndRotation(position, rotation);
            if (playerCamera.fieldOfView != fov)
            {
                playerCamera.fieldOfView = fov;
            }
        }

        /// <summary>A smooth line from one place past the door to another, exactly through the door halfway.</summary>
        public static Vector3 SlidePoint(Vector3 from, Vector3 door, Vector3 to, float t)
        {
            Vector3 pull = 2f * door - 0.5f * (from + to);
            return (1f - t) * (1f - t) * from + 2f * t * (1f - t) * pull + t * t * to;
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
