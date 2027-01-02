using CityGame.Characters;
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
        private InputAction nextItem;
        private InputAction interact;
        private InputAction person;
        private InputAction handsUp;
        private InputAction drop;
        private InputAction show;
        private InputAction punch;
        private InputAction block;
        private InputAction throws;
        private InputAction reload;
        private bool blocks;
        private bool trigger;
        private PlayerController controller;
        private PlayerView view;
        private float useStarted = -1f;
        private int heldSlot = -1;
        private const float LoseSeconds = 3f;
        private float loseUntil;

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
            nextItem = Find(asset, "Player/NextItem");
            interact = Find(asset, "Player/Interact");
            person = Find(asset, "Player/PersonMenu");
            handsUp = Find(asset, "Player/HandsUp");
            drop = Find(asset, "Player/DropItem");
            show = Find(asset, "Player/ShowItem");
            punch = Find(asset, "Player/Punch");
            block = Find(asset, "Player/Block");
            throws = Find(asset, "Player/Throw");
            reload = Find(asset, "Player/Reload");
            LifeWindow.Ensure();
            Papers.UI.PaperWindow.Ensure();
            Scene.TaskMarker.Ensure();
            Housing.UI.BuildMode.Ensure();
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
            if (net == null || PlayerHealth.LocalCollapsed || UiFocus.IsOpen || PhoneFocus.Active || Housing.UI.BuildMode.Active || !OnFoot)
            {
                useStarted = -1f;
                LetGo(net);
                return;
            }
            if (Fight(net))
            {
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
            if (nextItem.WasPressedThisFrame())
            {
                Next(net);
            }
            else if (drop.WasPressedThisFrame() && CityGame.Vehicles.CargoPrompts.Carries)
            {
                net.Ask(LifeAsk.CratesDown);
            }
            else if (handsUp.WasPressedThisFrame())
            {
                net.Ask(LifeAsk.HandsUp);
            }
            else if (person.WasPressedThisFrame())
            {
                net.OpenPage("person");
            }
            else if (HoldsCard && (drop.WasPressedThisFrame() || show.WasPressedThisFrame()
                || interact.WasPressedThisFrame() && view.HasControl && (PlayerInteractor.Local == null || !PlayerInteractor.Local.TakesInteract(true))))
            {
                Card(drop.WasPressedThisFrame());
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

        private bool HoldsCard => HeldSlot >= 0 && LifeClient.ItemAt(heldSlot)?.id == Items.IdCard;

        /// <summary>The ID card in the hand: the person in front sees it, or with nobody there the player looks at it. Dropping it is losing it, so that asks twice.</summary>
        private void Card(bool drops)
        {
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null)
            {
                return;
            }
            if (!drops)
            {
                character.SendShow();
            }
            else if (Time.unscaledTime <= loseUntil)
            {
                loseUntil = 0f;
                character.SendDrop();
            }
            else
            {
                loseUntil = Time.unscaledTime + LoseSeconds;
                GameMessages.Show("Press " + InputLabels.Key("Player/DropItem") + " again to drop your ID card. A dropped card is lost.");
            }
        }

        /// <summary>The keys for fighting. True when one of them was pressed now.</summary>
        private bool Fight(LifeNet net)
        {
            if (!view.HasControl)
            {
                LetGo(net);
                return false;
            }
            // With the phone out this button of a controller goes to the phone.
            bool phone = Phones.UI.PhoneController.Local != null && Phones.UI.PhoneController.Local.IsOpen;
            bool wants = block.IsPressed() && !(phone && block.activeControl != null && block.activeControl.device is Gamepad);
            if (wants != blocks)
            {
                blocks = !blocks;
                net.Fight(FightAsk.Block, blocks);
            }
            ItemDef held = HeldSlot >= 0 ? LifeClient.ItemAt(heldSlot) : null;
            bool gun = held != null && CityGame.Crime.Weapons.IsGun(held.id);
            if (trigger && (!gun || !interact.IsPressed()))
            {
                trigger = false;
                net.Fight(FightAsk.Trigger, false);
            }
            if (punch.WasPressedThisFrame())
            {
                useStarted = -1f;
                net.Fight(FightAsk.Punch);
                return true;
            }
            if (held != null && throws.WasPressedThisFrame() && !Housing.UI.BuildMode.Asked)
            {
                useStarted = -1f;
                net.Fight(FightAsk.Throw);
                return true;
            }
            if (gun && reload.WasPressedThisFrame())
            {
                net.Fight(FightAsk.Reload);
                return true;
            }
            if (gun && interact.WasPressedThisFrame() && (PlayerInteractor.Local == null || !PlayerInteractor.Local.TakesInteract(true)))
            {
                trigger = true;
                net.Fight(FightAsk.Trigger, true);
                return true;
            }
            return false;
        }

        /// <summary>A window opens or somebody gets into a car: no key is held any more.</summary>
        private void LetGo(LifeNet net)
        {
            if (net == null)
            {
                return;
            }
            if (blocks)
            {
                blocks = false;
                net.Fight(FightAsk.Block, false);
            }
            if (trigger)
            {
                trigger = false;
                net.Fight(FightAsk.Trigger, false);
            }
        }

        /// <summary>A controller has no number keys: the next thing that can be held, and after the last one empty hands.</summary>
        private void Next(LifeNet net)
        {
            for (int i = HeldSlot + 1; i < LifeClient.Size; i++)
            {
                ItemDef def = LifeClient.ItemAt(i);
                if (def != null && def.Holdable)
                {
                    Pocket(net, i);
                    return;
                }
            }
            if (HeldSlot >= 0)
            {
                net.Ask(LifeAsk.Hold, -1);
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
