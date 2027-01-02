using CityGame.Core;
using CityGame.Life;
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
        private const float AssistSeconds = 0.08f;
        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerView view;

        private InputAction interactAction;
        private InputAction enterAction;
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
                return controller != null && controller.Mount != null && controller.OnDeck == null;
            }
        }

        /// <summary>The Interactable currently aimed at, or null.</summary>
        public Interactable Target { get; private set; }

        /// <summary>The target is only near the middle of the screen (see AimAssist).</summary>
        public bool Assisted { get; private set; }

        private Interactable assist;
        private float assistAt;

        /// <summary>
        /// This press of the interact action is for the target and not for the thing in the hand. The mouse button uses what is in the hand when somebody
        /// only looks near a desk or car; E still uses the desk.
        /// </summary>
        public bool TakesInteract(bool holding)
        {
            return Target != null && (!Assisted || !Target.UsesEnterKey && !(holding && interactAction.activeControl != null && interactAction.activeControl.device is Mouse));
        }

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
            enterAction = controls.FindAction("Player/EnterExit", true);
            enterAction.Enable();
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

            // Inside a vehicle the dashboard has its own way of clicking; nothing outside can be used through the windows.
            Target = view.HasControl && !InVehicle && !Health.PlayerHealth.LocalCollapsed ? FindTarget() : null;
            if (Target != null && Housing.UI.BuildMode.Active && !Housing.UI.BuildMode.LetsUse(Target))
            {
                Target = null;
            }
            if (Target == null)
            {
                heldTime = 0f;
                return;
            }

            if (!Target.UsesEnterKey && !TakesInteract(PlayerLife.Local != null && PlayerLife.Local.Status.item != 0))
            {
                return;
            }
            InputAction action = Target.UsesEnterKey ? enterAction : interactAction;
            if (action.WasPressedThisFrame())
            {
                Target.Interact(false);
                heldTime = 0f;
                nextRepeat = HoldDelay;
            }
            else if (action.IsPressed() && Target.Repeats)
            {
                heldTime += Time.deltaTime;
                if (heldTime >= nextRepeat)
                {
                    Target.Interact(true);
                    nextRepeat += RepeatInterval;
                }
            }
        }

        /// <summary>
        /// The first thing on the line of sight that is not the player's own body. The solid shape of a CharacterController is a bit smaller than the
        /// controller and ends just under the eyes, so who looks down (at a rowing boat, from a pier) would otherwise only ever see themselves.
        /// </summary>
        public static Collider Seen(Transform eye, Transform self)
        {
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, Hits, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Collider nearest = null;
            float distance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider c = Hits[i].collider;
                // An area that nobody can see and that does nothing here never hides a desk behind it.
                if (Hits[i].distance < distance && c.transform != self && (!c.isTrigger || c.TryGetComponent(out Interactable _)))
                {
                    distance = Hits[i].distance;
                    nearest = Hits[i].collider;
                }
            }
            return nearest;
        }

        private Deck.DeckTarget onBoard;

        private Interactable FindTarget()
        {
            Interactable aimed = Aimed();
            Assisted = false;
            if (aimed != null || controller.OnDeck != null || Characters.PlayerPose.Local != null && Characters.PlayerPose.Local.OnFurniture(out _))
            {
                assist = null;
                assistAt = 0f;
                return aimed;
            }
            if (Time.unscaledTime >= assistAt)
            {
                assistAt = Time.unscaledTime + AssistSeconds;
                assist = AimAssist.Find(playerCamera.transform, transform);
            }
            Assisted = assist != null && assist.isActiveAndEnabled;
            return Assisted ? assist : null;
        }

        private Interactable Aimed()
        {
            if (controller.OnDeck != null)
            {
                if (onBoard == null)
                {
                    onBoard = new GameObject("DeckTarget").AddComponent<Deck.DeckTarget>();
                    onBoard.transform.SetParent(transform, false);
                }
                return onBoard.Look(controller.OnDeck, playerCamera.transform);
            }
            Collider seen = Seen(playerCamera.transform, transform);
            if (seen == null)
            {
                return null;
            }
            if (seen != lastCollider)
            {
                lastCollider = seen;
                lastInteractable = seen.GetComponent<Interactable>();
            }
            return lastInteractable != null && lastInteractable.isActiveAndEnabled ? lastInteractable : null;
        }
    }
}
