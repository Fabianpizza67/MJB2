using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>The bunk of a truck on the server: who lies in it, and waking up there after logging out.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>The truck in whose bunk somebody lies now, or null.</summary>
        public VehicleEntry BunkOf(ulong clientId)
        {
            int seat = SeatOf(clientId, out VehicleEntry entry);
            return seat >= 0 && entry.net.Cabin.Resting(seat) ? entry : null;
        }

        /// <summary>Somebody who slept in this truck comes back into the world: into the cab, in bed. False when that cannot be now.</summary>
        public bool WakeInBunk(VehicleEntry entry, ulong clientId)
        {
            VehicleNet net = entry?.net;
            if (net == null || !net.IsSpawned || !net.Model.IsSemi || net.IsTowed || net.Authority.State.tumbling || net.Authority.State.SpeedKmh > 1f || SeatOf(clientId, out _) >= 0
                || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player) || player.GetComponent<PlayerController>().Mount != null)
            {
                return false;
            }
            VehicleSeats seats = net.Seats;
            int seat = seats[0] == VehicleSeats.Empty ? 0 : seats[1] == VehicleSeats.Empty ? 1 : -1;
            if (seat < 0 || net.Cabin.Resting(1 - seat))
            {
                return false;
            }
            seats[seat] = clientId;
            net.ServerSetSeats(seats);
            if (seat == 0)
            {
                SetDriverLevel(net, 0, false);
            }
            VehicleCabin cabin = net.Cabin;
            cabin.SetResting(seat, true);
            net.ServerSetCabin(cabin);
            return true;
        }
    }
}
