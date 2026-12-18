using CityGame.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Player
{
    /// <summary>
    /// Owner only: casts a short ray from the camera, remembers the Interactable it hits and forwards
    /// Interact presses (E / left mouse / gamepad west) to it. Holding the button repeats for Interactables
    /// that support it. The server re-checks every request.
    /// </summary>
    public class PlayerInteractor : NetworkBehaviour
    {
        public const float Reach = 2.6f;
        private const float HoldDelay = 0.35f;
        private const float RepeatInterval = 0.15f;

        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerView view;

        private InputAction interactAction;
        private Collider lastCollider;
        private Interactable lastInteractable;
        private float heldTime;
        private float nextRepeat;

        /// <summary>The local player's interactor (null until the owner spawns).</summary>
        public static PlayerInteractor Local { get; private set; }

        private PlayerController controller;

        private bool InVehicle
        {
            get
            {
                if (controller == null)
                {
                    controller = GetComponent<PlayerController>();
                }
                return controller != null && controller.Mount != null;
            }
        }

        /// <summary>The Interactable currently aimed at, or null.</summary>
        public Interactable Target { get; private set; }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                enabled = false;
                return;
            }
            Local = this;
            interactAction = controls.FindAction("Player/Interact", true);
            interactAction.Enable();
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // Inside a vehicle E gets out; nothing outside can be used through the windows.
            Target = view.HasControl && !InVehicle && !Health.PlayerHealth.LocalCollapsed ? FindTarget() : null;
            if (Target == null)
            {
                heldTime = 0f;
                return;
            }

            if (interactAction.WasPressedThisFrame())
            {
                Target.Interact(false);
                heldTime = 0f;
                nextRepeat = HoldDelay;
            }
            else if (interactAction.IsPressed() && Target.Repeats)
            {
                heldTime += Time.deltaTime;
                if (heldTime >= nextRepeat)
                {
                    Target.Interact(true);
                    nextRepeat += RepeatInterval;
                }
            }
        }

        private Interactable FindTarget()
        {
            Transform eye = playerCamera.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                return null;
            }
            if (hit.collider != lastCollider)
            {
                lastCollider = hit.collider;
                lastInteractable = hit.collider.GetComponent<Interactable>();
            }
            return lastInteractable != null && lastInteractable.isActiveAndEnabled ? lastInteractable : null;
        }
    }
}
