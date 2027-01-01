using System;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>What a shop loads straight into the vehicle of a customer that is parked outside.</summary>
    public sealed partial class FreightWorld
    {
        /// <summary>So far from the front door a vehicle still counts as parked outside.</summary>
        public const float ParkedMetres = 45f;

        /// <summary>The vehicle of somebody near a place with room for one more crate. Replaceable for the self-tests.</summary>
        public Func<LifePlayer, Vector3, CargoSpace?> ParkedNear;

        /// <summary>The closest one that they have a key of, that stands still and has room. When only full ones stand there, the closest of those.</summary>
        private CargoSpace? DefaultParked(LifePlayer player, Vector3 door)
        {
            VehicleEntry best = null;
            float nearest = float.MaxValue;
            bool found = false;
            if (!VehicleService.Exists)
            {
                return null;
            }
            foreach (VehicleEntry e in VehicleService.Current.Entries)
            {
                float d = e.net != null ? (e.net.transform.position - door).sqrMagnitude : float.MaxValue;
                if (d > ParkedMetres * ParkedMetres || e.net.Authority != null && Mathf.Abs(e.net.Authority.State.SpeedKmh) > StillKmh || !KeyOf(player.owner, e.saved.id))
                {
                    continue;
                }
                int most = RoomOf(e);
                bool room = most > InVehicle(e.saved.id);
                if (most > 0 && (room && !found || room == found && d < nearest))
                {
                    found = room;
                    nearest = d;
                    best = e;
                }
            }
            return best != null ? SpaceOf(player, best) : (CargoSpace?)null;
        }

        /// <summary>"Terra Vrachter AB-12 (3 of 10 crates)".</summary>
        public string SpaceText(CargoSpace space)
        {
            return space.name + " (" + InVehicle(space.vehicle) + " of " + space.room + " crates)";
        }

        public bool Fits(CargoSpace space)
        {
            return InVehicle(space.vehicle) < space.room;
        }

        /// <summary>A new crate of a person goes straight into a vehicle, as part of the change that pays for it. The caller asked <see cref="Fits"/>.</summary>
        internal void LoadNew(LifeChange change, LifePlayer player, CargoSpace space, string item)
        {
            Crate c = Make(change, item, 1, 0, 0, -player.owner, CratePlace.Vehicle, space.vehicle, Vector3.zero);
            health[space.vehicle] = VehicleHealth(space.vehicle);
            CrateChanged?.Invoke(c.id, c);
        }
    }
}
