using CityGame.Companies;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Loading and unloading with one key at the back of a vehicle: a van, a truck, a tractor or the boot of a car. The client only says which vehicle; what
    /// happens, and which crate comes out, is decided here.
    /// </summary>
    public sealed partial class FreightWorld
    {
        /// <summary>How far from the back somebody may be when they press the key: a little more than arms, because their place is known a moment late.</summary>
        private const float UseReach = 3.6f;
        private const float StillKmh = 4f;

        /// <summary>Somebody who stands this close to a storage is there to unload for it.</summary>
        private const float AtPlace = 45f;

        /// <summary>How many crates fit in a vehicle now, 0 when none ever do.</summary>
        public int RoomOf(VehicleEntry e)
        {
            VehicleModelConfig model = VehicleConfigStore.Current.Model(e.modelIndex);
            if (e.net != null && e.net.Haul.look != LoadLook.None && model.IsTrailer)
            {
                // The load of a job takes the whole trailer.
                return 0;
            }
            return model.crates > 0 ? Mathf.Max(0, model.crates - (e.net != null ? e.net.Cargo.Count * VanCargo.CratesPerPerson : 0)) : Mathf.FloorToInt(Mathf.Max(0f, model.boot_litres - life.Boot.LitresUsed(e.saved.id)) / Rules.car_litres_per_crate);
        }

        private bool DefaultKey(long owner, long vehicle)
        {
            VehicleEntry e = VehicleService.Exists ? VehicleService.Current.FindId(vehicle) : null;
            return e != null && (VehicleService.Current.HasKey(owner, vehicle) || life.HasCarKey(owner, e) == true);
        }

        /// <summary>The place just behind a vehicle.</summary>
        private static Vector3 BackOf(VehicleEntry e)
        {
            return e.net.transform.position - e.net.transform.forward * (VehicleConfigStore.Current.Model(e.modelIndex).length * 0.5f + 0.5f);
        }

        private CargoSpace SpaceOf(LifePlayer player, VehicleEntry e)
        {
            bool key = KeyOf(player.owner, e.saved.id);
            return new CargoSpace
            {
                vehicle = e.saved.id, name = VehicleConfigStore.Current.Model(e.modelIndex).FullName + " " + e.saved.plate, open = key || !e.saved.locked, hasKey = key, room = RoomOf(e)
            };
        }

        /// <summary>The vehicle that somebody stands behind. One where nothing fits never hides one next to it.</summary>
        private CargoSpace? DefaultSpace(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            VehicleEntry best = null;
            float nearest = BackReach * BackReach;
            if (here.HasValue && VehicleService.Exists)
            {
                foreach (VehicleEntry e in VehicleService.Current.Entries)
                {
                    float d = e.net != null && RoomOf(e) > 0 ? (BackOf(e) - here.Value).sqrMagnitude : float.MaxValue;
                    if (d < nearest)
                    {
                        nearest = d;
                        best = e;
                    }
                }
            }
            return best != null ? SpaceOf(player, best) : (CargoSpace?)null;
        }

        private static VehicleEntry VehicleOf(ulong network)
        {
            foreach (VehicleEntry e in VehicleService.Current.Entries)
            {
                if (e.net != null && e.net.IsSpawned && e.net.NetworkObjectId == network)
                {
                    return e;
                }
            }
            return null;
        }

        /// <summary>
        /// E at the back of a vehicle, or between the crates inside a van. With a crate in the arms it goes in, else one comes out. <paramref name="page"/> is a
        /// page to show instead: when only crates of others are inside, somebody has to choose that themselves.
        /// </summary>
        public string UseCargo(ulong client, ulong network, out string page)
        {
            page = null;
            LifePlayer player = life.Player(client);
            string no = life.Blocked(client);
            VehicleEntry e = no == null && player != null && VehicleService.Exists ? VehicleOf(network) : null;
            Vector3? here = life.Where(client);
            if (e == null || !here.HasValue)
            {
                return no;
            }
            VehicleNet net = e.net;
            if (player.pallet || life.Haul.JobWith(e.saved.id) is Haulage.HaulJob job && job.owner == player.owner && CarriedBy(player.owner) == null && InVehicle(e.saved.id) == 0)
            {
                return life.Haul.UseSpot(player);
            }
            bool rides = net.HasCargoSpace && net.Cargo.SeatOf(client) >= 0;
            if (!rides && (BackOf(e) - here.Value).sqrMagnitude > UseReach * UseReach)
            {
                return "Walk to the back of it first.";
            }
            if (net.Authority != null && Mathf.Abs(net.Authority.State.SpeedKmh) > StillKmh)
            {
                return "Wait until it stands still.";
            }
            CargoSpace space = SpaceOf(player, e);
            if (!space.open)
            {
                return "It is locked.";
            }
            if (net.HasCargoSpace && !net.RearOpen)
            {
                string shut = VehicleService.Current.BackDoors(net, client);
                if (shut != null)
                {
                    return shut;
                }
            }
            if (rides)
            {
                // Out through the doors with the crate in the arms: nobody walks around in there with one.
                VehicleService.Current.LeaveCargo(net, client, true);
                space = SpaceOf(player, e);
            }
            if (CarriedBy(player.owner) == null && BootWorld.HasBoot(VehicleConfigStore.Current.Model(e.modelIndex)))
            {
                page = "boot:" + e.saved.id;
                return null;
            }
            return CarriedBy(player.owner) != null ? LoadAll(player, space) : TakeOut(player, space, out page);
        }

        /// <summary>Why somebody cannot reach into the boot of a car now, or null.</summary>
        public string WhyBootShut(LifePlayer player, long car)
        {
            VehicleEntry e = VehicleService.Exists ? VehicleService.Current.FindId(car) : null;
            Vector3? here = life.Where(player.client);
            if (e == null || e.net == null || !here.HasValue || (BackOf(e) - here.Value).sqrMagnitude > UseReach * UseReach)
            {
                return "Walk to the back of the car first.";
            }
            return e.net.Authority != null && Mathf.Abs(e.net.Authority.State.SpeedKmh) > StillKmh ? "Wait until it stands still." : !SpaceOf(player, e).open ? "It is locked." : life.Blocked(player.client);
        }

        /// <summary>A crate out of the boot, from the page of the boot.</summary>
        public string CrateFromBoot(LifePlayer player, VehicleEntry e, out string page)
        {
            page = null;
            return CarriedBy(player.owner) != null ? "You carry a crate already." : TakeOut(player, SpaceOf(player, e), out page);
        }

        /// <summary>True when lifting this crate would be theft.</summary>
        private bool Taking(LifePlayer player, Crate c)
        {
            return ClaimOf(player, c) >= CrateClaim.Theft;
        }

        /// <summary>E at a crate on the ground: up it goes, or the page that asks first when it is of somebody else.</summary>
        public string UseCrate(ulong client, long id, out string page)
        {
            LifePlayer player = life.Player(client);
            Crate c = Find(id);
            bool ask = player != null && c != null && c.place == CratePlace.Ground && Taking(player, c);
            page = ask ? "crate:" + id : null;
            return player == null || ask ? null : PickUp(player, id);
        }

        /// <summary>The crate that belongs here comes out first. Goods of others never come out by one press of a key.</summary>
        public string TakeOut(LifePlayer player, CargoSpace space, out string page, bool more = false)
        {
            page = null;
            Vector3? here = life.Where(player.client);
            IGoodsStore at = here.HasValue ? Companies.StoreNear(here.Value, AtPlace) : null;
            Crate best = null;
            int rank = 2;
            int others = 0;
            foreach (Crate c in Of(inCar, space.vehicle))
            {
                FreightOrder f = Order(c.freight);
                if (Taking(player, c))
                {
                    others++;
                    continue;
                }
                int now = at != null && (f != null ? f.buyer : c.company) == at.Company.id ? 0 : 1;
                if (now < rank || now == rank && c.id < best.id)
                {
                    rank = now;
                    best = c;
                }
            }
            if (best == null)
            {
                page = others > 0 ? "cargo" : null;
                return others > 0 ? null : "It is empty.";
            }
            string answer = UnloadFrom(player, best.id, space);
            if (!more && CarriedBy(player.owner) == best && MostInHands(player) > 1)
            {
                // The cart is filled at once.
                for (int i = MostInHands(player) - 1; i > 0 && InVehicle(space.vehicle) > others; i--)
                {
                    answer = TakeOut(player, space, out page, true);
                }
                return answer;
            }
            int left = InVehicle(space.vehicle);
            return CarriedBy(player.owner) == best ? answer + " " + (left == 0 ? "That was the last one." : left + (left == 1 ? " crate" : " crates") + " left inside.") : answer;
        }
    }
}
