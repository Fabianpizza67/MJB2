using CityGame.Core;
using CityGame.Health;
using CityGame.Player;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Life.UI
{
    /// <summary>The own player's keys for pockets and hands: 1 to 6, Tab, the left mouse button with something in the hand, hands up, the menu for people.</summary>
    public sealed class LifeControls : MonoBehaviour, IVisualOnly
    {
        private readonly InputAction[] pockets = new InputAction[Pack.Pockets];
        private InputAction inventory;
        private InputAction interact;
        private InputAction person;
        private InputAction handsUp;
        private InputAction drop;
        private InputAction show;
        private PlayerController controller;
        private PlayerView view;
        private float useStarted = -1f;
        private int heldSlot = -1;

        /// <summary>The pocket whose item is in the hand, as this computer thinks; -1 for none.</summary>
        public int HeldSlot => PlayerLife.Local != null && PlayerLife.Local.Status.item != 0 ? heldSlot : -1;

        public bool OnFoot => controller != null && controller.Mount == null;

        /// <summary>0 to 1 while eating or drinking, else negative.</summary>
        public float UsePart => useStarted < 0f ? -1f : Mathf.Clamp01((Time.unscaledTime - useStarted) / ItemService.UseSeconds);

        private void Start()
        {
            controller = GetComponent<PlayerController>();
            view = GetComponent<PlayerView>();
            InputActionAsset asset = VehicleControlsWindow.Controls;
            for (int i = 0; i < pockets.Length; i++)
            {
                pockets[i] = Find(asset, "Player/Pocket" + (i + 1));
            }
            inventory = Find(asset, "Player/Inventory");
            interact = Find(asset, "Player/Interact");
            person = Find(asset, "Player/PersonMenu");
            handsUp = Find(asset, "Player/HandsUp");
            drop = Find(asset, "Player/DropItem");
            show = Find(asset, "Player/ShowItem");
            LifeWindow.Ensure();
            Papers.UI.PaperWindow.Ensure();
            Scene.TaskMarker.Ensure();
        }

        private static InputAction Find(InputActionAsset asset, string name)
        {
            InputAction action = asset.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void Update()
        {
            LifeNet net = LifeNet.Instance;
            if (net == null || PlayerHealth.LocalCollapsed || UiFocus.IsOpen || PhoneFocus.Active || Companies.UI.ShopPlacing.Active || !OnFoot)
            {
                useStarted = -1f;
                return;
            }
            if (useStarted >= 0f)
            {
                if (HeldSlot < 0)
                {
                    useStarted = -1f;
                }
                else if (UsePart >= 1f)
                {
                    useStarted = -1f;
                    net.Ask(LifeAsk.UseHeld);
                }
                return;
            }
            if (inventory.WasPressedThisFrame())
            {
                InventoryWindow.Open();
                return;
            }
            for (int i = 0; i < pockets.Length; i++)
            {
                if (pockets[i].WasPressedThisFrame())
                {
                    Pocket(net, i);
                    return;
                }
            }
            if (handsUp.WasPressedThisFrame())
            {
                net.Ask(LifeAsk.HandsUp);
            }
            else if (person.WasPressedThisFrame())
            {
                net.OpenPage("person");
            }
            else if (HeldSlot >= 0 && drop.WasPressedThisFrame())
            {
                net.Ask(LifeAsk.Drop, heldSlot, 1);
            }
            else if (HeldSlot >= 0 && show.WasPressedThisFrame())
            {
                net.Ask(LifeAsk.Give, heldSlot, 1);
            }
            else if (HeldSlot >= 0 && interact.WasPressedThisFrame() && view.HasControl && (PlayerInteractor.Local == null || !PlayerInteractor.Local.TakesInteract(true)))
            {
                ItemDef held = LifeClient.ItemAt(heldSlot);
                if (held != null && held.Eatable)
                {
                    useStarted = Time.unscaledTime;
                    LifeSounds.Play(held.use == "drink" ? "sip" : "bite", 0.5f);
                }
                else
                {
                    net.Ask(LifeAsk.UseHeld);
                }
            }
        }

        /// <summary>A number key: takes the thing in the hand; with a backpack it is put on at once.</summary>
        public void Pocket(LifeNet net, int slot)
        {
            ItemDef def = LifeClient.ItemAt(slot);
            if (def == null)
            {
                if (HeldSlot >= 0)
                {
                    net.Ask(LifeAsk.Hold, -1);
                }
                return;
            }
            if (def.use == "wear" || def.use == "read")
            {
                net.Ask(LifeAsk.Use, slot);
                return;
            }
            if (def.id == Items.RepairKit)
            {
                GameMessages.Show("Stand at a car and press " + InputLabels.Key("Vehicle/RepairKit") + " to use the repair kit.");
                return;
            }
            // Asking for the pocket that is in the hand puts it away.
            net.Ask(LifeAsk.Hold, slot);
            heldSlot = slot;
        }
    }
}
