using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Player;
using CityGame.Player.Movement;
using CityGame.World;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Cars that drove into the water: the engine stops, people get out into the water, and the tow service brings the car back for a fee.</summary>
    public sealed partial class VehicleService
    {
        private static float DepthOf(VehicleEntry entry)
        {
            return VehicleSimulator.Depth(PlaceOf(entry).y, MapLayout.WaterLevel);
        }

        /// <summary>Too deep to drive: no engine until it is out of the water.</summary>
        public static bool Drowned(VehicleEntry entry)
        {
            return DepthOf(entry) > VehicleSimulator.EngineDepth;
        }

        private void WatchWater(VehicleEntry entry)
        {
            bool drowned = Drowned(entry);
            if (drowned && !entry.drowned)
            {
                VehicleSeats seats = entry.net.Seats;
                for (int i = 0; i < VehicleSeats.Max; i++)
                {
                    if (seats[i] != VehicleSeats.Empty)
                    {
                        PlayerMessages.Send(seats[i], "The car is sinking! Unbuckle and get out. The tow service on your phone can bring it back.");
                    }
                }
            }
            entry.drowned = drowned;
        }

        private static string StreetName(Vector3 spot)
        {
            World.Island.StreetLine street = World.Island.IslandData.Current.StreetAt(spot.x, spot.z, 40f);
            return street != null ? ". It is parked near " + street.name + "." : ". Your key fob app and the map show where it is.";
        }

        /// <summary>Beside a car in the water nobody stands: they swim there.</summary>
        private static bool SwimSpot(Vector3 point, out Vector3 spot)
        {
            spot = point;
            if (VehicleSimulator.Depth(point.y, MapLayout.WaterLevel) < 0.5f)
            {
                return false;
            }
            spot.y = Mathf.Max(point.y + 0.1f, MapLayout.WaterLevel - SwimRules.FloatDepth);
            return !Physics.CheckCapsule(spot + Vector3.up * 0.45f, spot + Vector3.up * 1.45f, 0.33f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Cars of this person that lie in the water.</summary>
        public List<VehicleEntry> InWaterOf(long owner)
        {
            List<VehicleEntry> found = new List<VehicleEntry>();
            foreach (VehicleEntry entry in byId.Values)
            {
                if (owner != 0 && entry.saved.ownerAccountId == owner && World.Coast.SafeSpots.InWater(PlaceOf(entry)))
                {
                    found.Add(entry);
                }
            }
            return found;
        }

        /// <summary>Brings a car from the water to the nearest free parking place. Paid and moved in one go, or nothing happens.</summary>
        public string TryTow(ulong clientId, long id, long cents)
        {
            VehicleEntry entry = FindId(id);
            if (entry == null || entry.saved.ownerAccountId != OwnerIdOf(clientId))
            {
                return "That is not your car.";
            }
            Vector3 at = PlaceOf(entry);
            if (!World.Coast.SafeSpots.InWater(at))
            {
                return entry.saved.plate + " is not in the water.";
            }
            if (entry.net != null && entry.net.Seats.Count > 0)
            {
                return "Somebody is still in the car.";
            }
            if (!World.Coast.SafeSpots.ForCar(at, p => PlaceTaken(p, entry), out Vector3 spot, out float yaw))
            {
                return "There is no free parking place now. Try again later.";
            }
            if (!Pay(clientId, cents, "tow service " + entry.saved.plate, out MoneyMove move))
            {
                return "Not enough money: the tow service costs " + Money(cents) + ".";
            }
            spot.y += 0.05f;
            entry.saved.x = spot.x;
            entry.saved.y = spot.y;
            entry.saved.z = spot.z;
            entry.saved.yaw = yaw;
            if (entry.net != null && entry.net.IsSpawned)
            {
                entry.net.ServerPlace(spot, yaw);
            }
            Save(entry, move);
            Log(NameOf(clientId) + " paid " + Money(cents) + " to have " + entry.saved.plate + " towed out of the water.");
            return entry.saved.plate + " is out of the water, for " + Money(cents) + StreetName(spot);
        }
    }
}
