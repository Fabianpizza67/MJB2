using System;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Trucks and trailers on the server: coupling, letting go, and where they may stand. There is no list of who is coupled to whom in the database: both
    /// are stored with their place, at the same moment, and after a restart a trailer whose pin sits in the plate of a truck is coupled again. So nothing
    /// can be stored twice or point at something that is gone.
    /// </summary>
    public sealed partial class VehicleService
    {
        private const float CoupleKmh = 1.5f;
        /// <summary>After a restart: how exactly the pin has to sit in the plate.</summary>
        private const float SameSpot = 0.35f;

        /// <summary>May somebody take this trailer along without its key (a hired one, one for a job)? Set by the haulage rules. Null answer = the normal rule.</summary>
        public static Func<ulong, VehicleEntry, string> CoupleRule { get; set; }

        /// <summary>A trailer was coupled to or taken off a truck: truck, trailer, coupled, the driver (or none).</summary>
        public static event Action<VehicleEntry, VehicleEntry, bool, ulong> CouplingChanged;

        /// <summary>The key of the driver: couple the trailer behind the truck, or let it go. What they hear.</summary>
        public string Coupling(VehicleNet net, ulong clientId)
        {
            VehicleEntry truck = Find(net);
            if (truck == null || !net.Model.IsSemi)
            {
                return null;
            }
            VehicleState s = net.Authority.State;
            if (s.tumbling)
            {
                return "Not now.";
            }
            if (s.SpeedKmh > CoupleKmh)
            {
                return "Stand still first.";
            }
            if (net.Haul.partner != 0)
            {
                VehicleEntry off = Find(net.Trailer);
                Uncouple(truck, clientId);
                return off != null ? "Uncoupled " + off.saved.plate + ". It stands on its legs." : "Uncoupled.";
            }
            VehicleNet near = net.TrailerInReach();
            VehicleEntry trailer = Find(near);
            if (trailer == null)
            {
                return "No trailer here. Back up straight until the plate is under the front of a trailer.";
            }
            string no = CoupleRule?.Invoke(clientId, trailer);
            if (no != null)
            {
                return no;
            }
            if (near.Locked)
            {
                if (!HasKey(OwnerIdOf(clientId), trailer.saved.id))
                {
                    return "There is a lock on the pin of this trailer. You need its key.";
                }
                SetLocked(trailer, false);
            }
            Couple(truck, trailer, clientId);
            return "Coupled " + trailer.saved.plate + (near.RearOpen ? ". Its back doors are still open." : ".");
        }

        public void Couple(VehicleEntry truck, VehicleEntry trailer, ulong clientId)
        {
            truck.net.ServerCouple(trailer.net);
            Save(truck);
            Log(truck.saved.plate + " pulls " + trailer.saved.plate + " now.");
            CouplingChanged?.Invoke(truck, trailer, true, clientId);
        }

        /// <summary>Lets go of whatever this truck pulls, or takes this trailer off its truck. Nothing happens when it is loose.</summary>
        public void Uncouple(VehicleEntry entry, ulong clientId = VehicleSeats.Empty)
        {
            VehicleNet net = entry?.net;
            if (net == null || !net.IsSpawned || net.Haul.partner == 0)
            {
                return;
            }
            VehicleNet front = net.Model.IsTrailer ? net.Truck : net;
            VehicleEntry truck = Find(front);
            VehicleEntry trailer = Find(net.Model.IsTrailer ? net : net.Trailer);
            if (truck == null)
            {
                return;
            }
            front.ServerUncouple();
            Save(truck);
            if (trailer != null)
            {
                Save(trailer);
                Log(truck.saved.plate + " let go of " + trailer.saved.plate + ".");
                CouplingChanged?.Invoke(truck, trailer, false, clientId);
            }
        }

        /// <summary>After everything is back in the world: who was coupled is coupled again.</summary>
        private void CoupleAgain()
        {
            foreach (VehicleEntry truck in byId.Values)
            {
                if (truck.net == null || !truck.net.Model.IsSemi || truck.net.Haul.partner != 0)
                {
                    continue;
                }
                foreach (VehicleEntry trailer in byId.Values)
                {
                    if (trailer.net != null && trailer.net.Model.IsTrailer && trailer.net.Haul.partner == 0 && PinInPlate(truck, trailer))
                    {
                        truck.net.ServerCouple(trailer.net);
                        break;
                    }
                }
            }
        }

        private static bool PinInPlate(VehicleEntry truck, VehicleEntry trailer)
        {
            SavedVehicle a = truck.saved;
            SavedVehicle b = trailer.saved;
            Vector3 plate = new Vector3(a.x, 0f, a.z) + Quaternion.Euler(0f, a.yaw, 0f) * Vector3.forward * TrailerShape.Plate(truck.net.Model.wheelbase);
            Vector3 pin = new Vector3(b.x, 0f, b.z) + Quaternion.Euler(0f, b.yaw, 0f) * Vector3.forward * TrailerShape.Pin(trailer.net.Model.length);
            return (plate - pin).sqrMagnitude < SameSpot * SameSpot && Mathf.Abs(a.y - b.y) < 2f && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) <= TrailerShape.MostDegrees + 2f;
        }

        // ---------------------------------------------------------------- places

        /// <summary>A free place for a vehicle near a point: a parking bay, or the truck yard for what does not fit in one.</summary>
        public bool PlaceFor(VehicleEntry entry, Vector3 near, out Vector3 spot, out float yaw)
        {
            VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
            return model.IsBig ? FreeInYard(model.IsTrailer, entry, out spot, out yaw) : World.Coast.SafeSpots.ForCar(near, p => PlaceTaken(p, entry), out spot, out yaw);
        }

        /// <summary>A free place on the truck yard at the harbour.</summary>
        public bool FreeInYard(bool trailer, VehicleEntry except, out Vector3 spot, out float yaw)
        {
            return TruckYard.Free(trailer, p => YardTaken(p, except), out spot, out yaw);
        }

        private bool YardTaken(Vector3 at, VehicleEntry except)
        {
            foreach (VehicleEntry e in byId.Values)
            {
                if (e == except || AwayRule != null && AwayRule(e))
                {
                    continue;
                }
                Vector3 p = PlaceOf(e);
                if (Mathf.Abs(p.x - at.x) < 7f && Mathf.Abs(p.z - at.z) < 3.4f)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
