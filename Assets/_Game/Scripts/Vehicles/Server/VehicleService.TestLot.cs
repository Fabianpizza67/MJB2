using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The test lot: every model free, any colour, at most max_cars_per_account cars per player (2), no licence. A new car stands in
    /// the first free spot, unlocked, with its key in the player's pocket. "Return my cars" takes back the player's empty cars.
    /// </summary>
    public sealed partial class VehicleService
    {
        public string TryTakeTestCar(ulong clientId, int model, int paint)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            if (model < 0 || model >= config.models.Length)
            {
                return "That model does not exist.";
            }
            if (paint < 0 || paint >= VehiclePaints.Count)
            {
                return "That colour does not exist.";
            }
            long ownerId = OwnerIdOf(clientId);
            int limit = config.economy.max_cars_per_account;
            if (CountLent(ownerId) >= limit)
            {
                return "You already have " + limit + " cars. Return one at the kiosk first.";
            }
            if (!FreeSpot(out Vector3 position, out float yaw))
            {
                return "The lot is full. Try again in a moment.";
            }
            VehicleEntry entry = Create(ownerId, CitizenOf(clientId), model, paint, position, yaw, false);
            int spot = SpotIndex(position);
            Log(NameOf(clientId) + " took test car " + entry.saved.plate + " (" + config.models[model].id + ").");
            return "Your " + config.models[model].brand + " " + config.models[model].name + " (" + entry.saved.plate + ") is in spot " + (spot + 1)
                + ". You have the key: K locks it.";
        }

        public string ReturnTestCars(ulong clientId)
        {
            long ownerId = OwnerIdOf(clientId);
            System.Collections.Generic.List<VehicleEntry> mine = new System.Collections.Generic.List<VehicleEntry>();
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.saved.ownerAccountId == ownerId && !IsBought(entry))
                {
                    mine.Add(entry);
                }
            }
            int returned = 0;
            int busy = 0;
            for (int i = 0; i < mine.Count; i++)
            {
                if (mine[i].net != null && mine[i].net.Seats.Count > 0)
                {
                    busy++;
                    continue;
                }
                Remove(mine[i]);
                returned++;
            }
            if (returned == 0)
            {
                return busy > 0 ? "Your cars are in use: get everybody out first." : "You have no cars of the test lot. A car you bought stays yours: sell it to the dealer or to somebody else.";
            }
            Log(NameOf(clientId) + " returned " + returned + " test car(s).");
            return "Returned " + returned + " car(s)." + (busy > 0 ? " " + busy + " in use stayed." : string.Empty);
        }

        /// <summary>The first lot spot with no car near it.</summary>
        private bool FreeSpot(out Vector3 position, out float yaw)
        {
            for (int i = 0; i < L.SpotCount; i++)
            {
                L.Spot(i, out position, out yaw);
                bool taken = false;
                foreach (VehicleEntry entry in byNetwork.Values)
                {
                    if (entry.net != null && entry.net.IsSpawned && (entry.net.transform.position - position).sqrMagnitude < 3.2f * 3.2f)
                    {
                        taken = true;
                        break;
                    }
                }
                if (!taken)
                {
                    return true;
                }
            }
            position = Vector3.zero;
            yaw = 0f;
            return false;
        }

        private static int SpotIndex(Vector3 position)
        {
            for (int i = 0; i < L.SpotCount; i++)
            {
                L.Spot(i, out Vector3 spot, out _);
                if ((spot - position).sqrMagnitude < 0.01f)
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
