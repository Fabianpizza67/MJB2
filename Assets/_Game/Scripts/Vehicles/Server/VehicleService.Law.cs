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

        /// <summary>Why somebody may not sit behind a wheel now, or null: hurt too badly.</summary>
        public static System.Func<ulong, string> DriverRule { get; set; }

        /// <summary>A driver who can no longer drive slides to another seat, or lies beside the car when there is none. The car rolls on by itself.</summary>
        public void OffTheWheel(ulong clientId)
        {
            if (SeatOf(clientId, out VehicleEntry entry) != 0 || entry.net == null)
            {
                return;
            }
            VehicleNet net = entry.net;
            VehicleSeats seats = net.Seats;
            for (int seat = 1; seat < net.Layout.seats; seat++)
            {
                if (seats[seat] == VehicleSeats.Empty)
                {
                    seats[0] = VehicleSeats.Empty;
                    seats[seat] = clientId;
                    net.ServerSetSeats(seats);
                    net.ServerSetLamps((ushort)(net.Lamps & ~VehicleLamps.Horn));
                    LeftSeat(net, 0);
                    return;
                }
            }
            TryExit(net, clientId, true);
        }
    }
}
