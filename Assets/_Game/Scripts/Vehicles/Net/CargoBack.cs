using CityGame.Core;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The words for loading and unloading, the same for every vehicle. They are made again only when a number changes.</summary>
    public sealed class CargoPrompts
    {
        private readonly VehicleNet net;
        private int crates = -1;
        private int room = -1;
        private bool locked;
        private bool pushes;
        private string load;
        private string take;
        private string boot;

        public CargoPrompts(VehicleNet net)
        {
            this.net = net;
        }

        /// <summary>The own player pushes a hand truck or a pallet cart, with or without crates.</summary>
        public static bool Pushes => PlayerLife.Local != null && PlayerLife.Local.Status.Pushes;

        /// <summary>No more crates fit in the hands or on the cart.</summary>
        public static bool Full => Carries && (!Pushes || PlayerLife.Local.Status.load >= PlayerLife.Local.Status.Room);

        /// <summary>The own player has a crate in the arms, or crates on a cart.</summary>
        public static bool Carries => PlayerLife.Local != null && PlayerLife.Local.Status.Has(LifeStatus.CrateFlag) && !PlayerLife.Local.Status.Marked(LifeStatus.PalletMark);

        /// <summary>What E does with crates here now, or null when there is nothing to load or to take out.</summary>
        public string Now
        {
            get
            {
                if (crates != net.Crates || room != net.CrateRoom || locked != net.Locked || pushes != Pushes || load == null)
                {
                    pushes = Pushes;
                    crates = net.Crates;
                    room = net.CrateRoom;
                    locked = net.Locked;
                    string more = locked ? ", locked" : string.Empty;
                    load = crates >= room ? "It is full (" + crates + " of " + room + " crates)" : (pushes ? "E: Load the crates (" : "E: Load the crate (") + crates + " of " + room + " inside" + more + ")";
                    take = (pushes ? "E: Fill the cart (" : "E: Take out a crate (") + crates + " inside" + more + ")";
                    boot = "E: Boot" + (crates > 0 ? " (" + crates + (crates == 1 ? " crate" : " crates") + " inside" + more + ")" : locked ? " (locked)" : string.Empty);
                }
                return Carries ? room > 0 ? load : null : net.HasBoot ? boot : room > 0 && crates > 0 ? take : null;
            }
        }
    }

    /// <summary>The open back of a truck or tractor, or the boot of a car: only there when a crate can go in or out, so it never hides the car itself.</summary>
    public sealed class CargoBack : Interactable
    {
        private VehicleNet net;
        private BoxCollider box;

        public void Set(VehicleNet owner, Vector3 centre, Vector3 size)
        {
            net = owner;
            box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = centre;
            box.size = size;
            box.enabled = false;
        }

        /// <summary>Every frame, from the vehicle.</summary>
        public void Refresh()
        {
            bool on = (net.HasBoot && !CargoPrompts.Carries || net.CrateRoom > 0 && (net.Crates > 0 || CargoPrompts.Carries)) && !net.HasLocalPlayer;
            if (box.enabled != on)
            {
                box.enabled = on;
            }
        }

        public override string Prompt => net == null || !net.IsSpawned || net.OffWheels ? null : net.CargoText;

        public override void Interact(bool repeat)
        {
            if (!repeat && net != null && net.IsSpawned)
            {
                net.RequestCargo();
            }
        }
    }
}
