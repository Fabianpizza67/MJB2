using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Server: a parked car far from a player is not sent to that player at all, and comes back when they get near. A car with somebody in it
    /// is always sent, so nobody ever sits in a car that another player does not have. Players themselves are always sent.
    /// </summary>
    public sealed class VehicleVisibility
    {
        public const float ShowMetres = 350f;
        public const float HideMetres = 420f;

        /// <summary>A few cars per step, all of them about once a second.</summary>
        private const int CarsPerStep = 8;

        private int next;

        /// <summary>Whether a player must have a car now. In between the two distances it stays as it is.</summary>
        public static bool ShouldSee(bool seesNow, bool occupied, float metres)
        {
            return occupied || metres < (seesNow ? HideMetres : ShowMetres);
        }

        public void Step(NetworkManager net)
        {
            IReadOnlyList<NetworkClient> clients = net.ConnectedClientsList;
            int count = Mathf.Min(CarsPerStep, VehicleNet.All.Count);
            for (int n = 0; n < count; n++)
            {
                next = (next + 1) % VehicleNet.All.Count;
                VehicleNet car = VehicleNet.All[next];
                if (!car.IsSpawned)
                {
                    continue;
                }
                // A trailer goes wherever its truck goes, also for who is far away: they must always have both.
                VehicleNet truck = car.Truck;
                bool occupied = car.Seats.Count > 0 || truck != null && truck.Seats.Count > 0;
                Vector3 place = car.Authority != null ? car.Authority.State.position : car.transform.position;
                for (int i = 0; i < clients.Count; i++)
                {
                    NetworkClient client = clients[i];
                    if (client.ClientId == NetworkManager.ServerClientId || client.PlayerObject == null)
                    {
                        continue;
                    }
                    bool sees = car.NetworkObject.IsNetworkVisibleTo(client.ClientId);
                    bool should = ShouldSee(sees, occupied, Vector3.Distance(client.PlayerObject.transform.position, place));
                    if (should && !sees)
                    {
                        car.NetworkObject.NetworkShow(client.ClientId);
                    }
                    else if (!should && sees)
                    {
                        car.NetworkObject.NetworkHide(client.ClientId);
                    }
                }
            }
        }
    }
}
