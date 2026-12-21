using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The buttons inside a car on the server: engine and key, windows, wipers, belts and cruise control.</summary>
    public sealed partial class VehicleService
    {
        private const float UnbeltedKmh = 20f;
        private const float UnbeltedSeconds = 10f;

        /// <summary>
        /// Hook for the law step (connection, car id, seat, km/h): somebody rides without a belt. Raised about every 10 seconds per person while
        /// the car drives faster than 20 km/h. Nothing listens yet, there are no fines.
        /// </summary>
        public static event Action<ulong, long, int, float> UnbeltedRide;

        /// <summary>Null when it worked (or only needed no words), otherwise what to tell the player.</summary>
        public string TryCabin(VehicleNet net, ulong clientId, CabinAction action, int value)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return null;
            }
            int seat = net.Seats.SeatOf(clientId);
            VehicleCabin cabin = net.Cabin;
            string refused = CabinRules.Apply(ref cabin, action, value, seat, FactsOf(entry, clientId));
            if (refused != null)
            {
                return refused;
            }
            switch (action)
            {
                case CabinAction.Hazards:
                    net.ServerSetLamps((ushort)(net.Lamps ^ VehicleLamps.Hazards));
                    return null;
                case CabinAction.Heating:
                    SetHeating(entry, value != 0);
                    break;
                case CabinAction.Find:
                    return TryFind(entry) ? null : "Wait a moment before you try again.";
                case CabinAction.Handbrake:
                    // The handbrake travels with the driver's commands, so the car and the switch can never disagree.
                    return "Use the handbrake key.";
                case CabinAction.AutoUnlock:
                    SetAutoUnlock(entry, value != 0);
                    break;
            }
            net.ServerSetCabin(cabin);
            return null;
        }

        private static CabinFacts FactsOf(VehicleEntry entry, ulong clientId)
        {
            VehicleNet net = entry.net;
            VehicleModelConfig model = net.Model;
            VehicleState s = net.Authority.State;
            long person = OwnerIdOf(clientId);
            return new CabinFacts
            {
                speedKmh = s.SpeedKmh, forwardGear = s.gear > 0 && Vector3.Dot(s.velocity, s.Rotation * Vector3.forward) >= 0f,
                hasKey = current.CanStart(person, entry), isOwner = person == entry.saved.ownerAccountId, hasEnergy = HasEnergy(model, entry.saved),
                hasApp = VehicleEquipment.AppOf(VehicleConfigStore.Current, model) != null,
                engineWorks = !entry.saved.engineBroken && (entry.saved.damage == null || entry.saved.damage[VehicleParts.Engine] > 0), onWheels = !s.tumbling,
                 windows = VehicleStyle.For(model, net.Layout).rearDoors ? 4 : 2,
                topSpeedKmh = model.top_speed_kmh
            };
        }

        /// <summary>The key item starts a car. Cars that never had a key (placed by an admin, test cars) start for anybody.</summary>
        public bool CanStart(long person, VehicleEntry entry)
        {
            return HasKey(person, entry.saved.id) || KeyCount(entry.saved.id) == 0;
        }

        /// <summary>After somebody got out or lost the connection.</summary>
        private static void LeftSeat(VehicleNet net, int seat)
        {
            VehicleCabin cabin = net.Cabin;
            VehicleSeats seats = net.Seats;
            CabinRules.LeftSeat(ref cabin, seat, seats[0] == VehicleSeats.Empty && seats[1] == VehicleSeats.Empty);
            net.ServerSetCabin(cabin);
            if (seats.Count == 0)
            {
                // The next person starts with a screen of their own.
                net.ServerResetScreen();
            }
        }

        /// <summary>Every frame per car: the cruise control lets go when it must, a dead engine stops, and the flags the app can change follow.</summary>
        private void WatchCabin(VehicleEntry entry, float dt)
        {
            VehicleNet net = entry.net;
            VehicleCabin cabin = net.Cabin;
            VehicleState s = net.Authority.State;
            VehicleCommand last = net.Authority.Last;
            if (cabin.CruiseOn && CabinRules.CruiseMustStop(cabin, s.SpeedKmh, s.gear > 0, last.Brake > 0.05f || last.Clutch > GearRules.ClutchDown, last.Handbrake))
            {
                cabin.CruiseOn = false;
            }
            if (cabin.EngineOn && (net.Status.power == 0 || s.stalled || s.tumbling))
            {
                // Out of energy, broken, stalled with the clutch, or rolled over.
                CabinRules.EngineOff(ref cabin);
            }
            if (net.Driver != VehicleSeats.Empty)
            {
                // The driver's switch decides (the first command of a new driver carries the state they found).
                cabin.Handbrake = net.Authority.HasDriverCommand ? net.Authority.DriverHandbrake : cabin.Handbrake;
            }
            else
            {
                cabin.Handbrake = entry.saved.handbrake;
            }
            if (entry.saved.handbrake != cabin.Handbrake)
            {
                entry.saved.handbrake = cabin.Handbrake;
                entry.dirty = true;
            }
            cabin.Heating = IsHeating(entry);
            cabin.AutoUnlock = entry.saved.autoUnlock;
            cabin.ownerSeats = OwnerSeats(entry);
            net.ServerSetCabin(cabin);
            WatchBelts(entry, cabin, s.SpeedKmh, dt);
        }

        private static byte OwnerSeats(VehicleEntry entry)
        {
            VehicleSeats seats = entry.net.Seats;
            int found = 0;
            for (int i = 0; i < VehicleSeats.Max && entry.saved.ownerAccountId != 0; i++)
            {
                if (seats[i] != VehicleSeats.Empty && OwnerIdOf(seats[i]) == entry.saved.ownerAccountId)
                {
                    found |= 1 << i;
                }
            }
            return (byte)found;
        }

        private static void WatchBelts(VehicleEntry entry, in VehicleCabin cabin, float kmh, float dt)
        {
            if (kmh < UnbeltedKmh)
            {
                return;
            }
            entry.beltSeconds += dt;
            if (entry.beltSeconds < UnbeltedSeconds)
            {
                return;
            }
            entry.beltSeconds = 0f;
            VehicleSeats seats = entry.net.Seats;
            for (int i = 0; i < VehicleSeats.Max; i++)
            {
                if (seats[i] != VehicleSeats.Empty && !cabin.Belted(i))
                {
                    UnbeltedRide?.Invoke(seats[i], entry.saved.id, i, kmh);
                }
            }
        }
    }
}
