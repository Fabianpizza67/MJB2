using CityGame.Characters;
using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>Somebody in handcuffs is put in a car by an officer.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>In the back when there is a back, else beside the driver; never behind the wheel. Null when it worked.</summary>
        public string SeatPrisoner(VehicleEntry entry, ulong clientId)
        {
            VehicleNet net = entry.net;
            if (net == null || !net.IsSpawned || net.Authority.State.tumbling || net.Authority.State.SpeedKmh > 3f || SeatOf(clientId, out _) >= 0
                || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return "Not now.";
            }
            VehicleSeats seats = net.Seats;
            for (int seat = net.Layout.seats - 1; seat >= 1; seat--)
            {
                if (seats[seat] == VehicleSeats.Empty)
                {
                    player.GetComponent<PlayerPose>()?.ServerStand();
                    seats[seat] = clientId;
                    net.ServerSetSeats(seats);
                    return null;
                }
            }
            return "There is no free seat.";
        }
    }
}
