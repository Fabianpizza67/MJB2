using CityGame.Health;
using CityGame.Network;
using CityGame.Phones;
using CityGame.Player;
using CityGame.Player.Deck;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// People in the back of a van, decided on the server: who fits, the doors, and what braking, crashes and an open door do to somebody who is not
    /// strapped in.
    /// </summary>
    public sealed partial class VehicleService
    {
        private const float StandKmh = 4f;
        private const float WindowSeconds = 0.3f;
        private const float JoltWait = 1.2f;
        private const float DamagePerJolt = 5f;
        private const float MetresPerJolt = 0.55f;

        /// <summary>A crash is worse than in a seat with a belt.</summary>
        private const float CargoCrash = 1.6f;

        /// <summary>The van somebody rides in the back of, and their place there, or -1.</summary>
        public int CargoOf(ulong clientId, out VehicleEntry entry)
        {
            foreach (VehicleEntry e in byNetwork.Values)
            {
                int place = e.net != null && e.net.IsSpawned && e.net.HasCargoSpace ? e.net.Cargo.SeatOf(clientId) : -1;
                if (place >= 0)
                {
                    entry = e;
                    return place;
                }
            }
            entry = null;
            return -1;
        }

        /// <summary>Out of the back of any van, whatever happens (hospital, arrest, an admin).</summary>
        public void LeaveCargo(ulong clientId)
        {
            if (CargoOf(clientId, out VehicleEntry entry) >= 0)
            {
                LeaveCargo(entry.net, clientId, true);
            }
        }

        private static string Word(VehicleNet net)
        {
            return CargoRoom.Of(net.Model).word;
        }

        private static bool Behind(VehicleNet net, NetworkObject player)
        {
            Vector3 p = net.transform.InverseTransformPoint(player.transform.position);
            float rear = VanCargo.Rear(net.Model);
            return p.z < rear + 0.6f && p.z > rear - 3f && Mathf.Abs(p.x) < 2.2f && Mathf.Abs(p.y) < 2.5f;
        }

        public string BackDoors(VehicleNet net, ulong clientId)
        {
            VehicleEntry entry = Find(net);
            if (entry == null || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player) || PlayerHealth.IsCollapsed(clientId))
            {
                return null;
            }
            bool inside = net.Cargo.SeatOf(clientId) >= 0;
            if (inside ? net.MountPlace(clientId).z > VanCargo.Rear(net.Model) + 2f : player.GetComponent<PlayerController>().Mount != null || !Behind(net, player))
            {
                return "The doors are too far away.";
            }
            if (VehicleLooseParts.Has(net.MissingParts, VehicleLooseParts.Boot))
            {
                return "The back doors are gone.";
            }
            if (!inside && !net.RearOpen && net.Locked)
            {
                if (!HasKey(OwnerIdOf(clientId), entry.saved.id))
                {
                    return "The " + Word(net) + " is locked.";
                }
                SetLocked(entry, false);
            }
            net.ServerSetRear(!net.RearOpen);
            return null;
        }

        public string ClimbIn(VehicleNet net, ulong clientId)
        {
            VehicleEntry entry = Find(net);
            if (entry == null || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player) || PlayerHealth.IsCollapsed(clientId)
                || player.GetComponent<PlayerController>().Mount != null || net.Cargo.SeatOf(clientId) >= 0)
            {
                return null;
            }
            string hands = HandsRule?.Invoke(clientId);
            if (hands != null)
            {
                return hands;
            }
            if (!net.RearOpen)
            {
                return "Open the back doors first.";
            }
            if (!Behind(net, player))
            {
                return "Stand behind the " + Word(net) + ".";
            }
            if (net.Authority.State.tumbling || net.Authority.State.SpeedKmh > StandKmh)
            {
                return "Wait until the " + Word(net) + " stands still.";
            }
            if (TestCar != null && TestCar(entry))
            {
                return "This car is used for a driving test.";
            }
            int room = VanCargo.Room(net.Model, net.Crates, net.Pallets);
            if (net.Cargo.Count >= room)
            {
                return room < VanCargo.MostPeople ? "The cargo leaves no room for somebody else." : "The back is full.";
            }
            player.GetComponent<Characters.PlayerPose>()?.ServerStand();
            VehicleSeats cargo = net.Cargo;
            int place = 0;
            while (cargo[place] != VehicleSeats.Empty)
            {
                place++;
            }
            cargo[place] = clientId;
            net.ServerSetCargo(cargo);
            return "You ride in the back. Nothing holds you, and the police fine it when they see it.";
        }

        /// <summary>Somebody who cannot climb in is laid on the floor in the back. The one who does it stands beside the van.</summary>
        public string LayInBack(VehicleEntry entry, ulong clientId)
        {
            VehicleNet net = entry.net;
            if (net == null || !net.IsSpawned || !net.HasCargoSpace || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return "Not now.";
            }
            if (net.Authority.State.tumbling || net.Authority.State.SpeedKmh > StandKmh)
            {
                return "Wait until the " + Word(net) + " stands still.";
            }
            if (net.Cargo.Count >= VanCargo.Room(net.Model, net.Crates, net.Pallets))
            {
                return "There is no room in the back.";
            }
            player.GetComponent<Characters.PlayerPose>()?.ServerStand();
            VehicleSeats cargo = net.Cargo;
            int place = 0;
            while (cargo[place] != VehicleSeats.Empty)
            {
                place++;
            }
            cargo[place] = clientId;
            net.ServerSetCargo(cargo);
            return null;
        }

        public string LeaveCargo(VehicleNet net, ulong clientId, bool force)
        {
            int place = net.Cargo.SeatOf(clientId);
            if (place < 0)
            {
                return null;
            }
            if (!force && !net.RearOpen)
            {
                return "Open the back doors first.";
            }
            if (!force && net.MountPlace(clientId).z > VanCargo.Rear(net.Model) + 1.4f)
            {
                return "Walk to the doors first.";
            }
            return OutOfCargo(net, clientId, place, force);
        }

        /// <summary>Walked, fell or was thrown out of the open doors.</summary>
        public string FallOut(VehicleNet net, ulong clientId)
        {
            int place = net.Cargo.SeatOf(clientId);
            return place >= 0 ? OutOfCargo(net, clientId, place, false) : null;
        }

        private string OutOfCargo(VehicleNet net, ulong clientId, int place, bool force)
        {
            float kmh = net.Authority.State.SpeedKmh;
            Vector2 velocity = net.Authority.State.velocity;
            Vector3 origin = Footprint(net, out Quaternion heading);
            float side = net.MountPlace(clientId).x;
            Vector3 behind = origin + heading * new Vector3(side, 0f, VanCargo.Rear(net.Model) - 0.75f);
            if (!SwimSpot(behind, out Vector3 spot) && !Free(behind, out spot))
            {
                FindExitSpot(net, 1, out spot);
            }
            if (ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                player.GetComponent<PlayerController>().ServerTeleport(spot, player.transform.eulerAngles.y);
            }
            VehicleSeats cargo = net.Cargo;
            cargo[place] = VehicleSeats.Empty;
            net.ServerSetCargo(cargo);
            return !force && kmh > CabinRules.NormalExitKmh ? JumpOut(clientId, kmh, velocity)?.Replace("the car", "the " + Word(net)) : null;
        }

        private void EjectCargo(VehicleNet net)
        {
            VehicleSeats cargo = net.Cargo;
            for (int i = 0; net.HasCargoSpace && i < VanCargo.MostPeople; i++)
            {
                if (cargo[i] != VehicleSeats.Empty)
                {
                    OutOfCargo(net, cargo[i], i, true);
                }
            }
        }

        /// <summary>A crash: everybody in the back flies against the wall in front of them.</summary>
        private static void HurtCargo(VehicleNet net, float kmh, float damage)
        {
            VehicleSeats cargo = net.Cargo;
            for (int i = 0; net.HasCargoSpace && i < VanCargo.MostPeople; i++)
            {
                if (cargo[i] != VehicleSeats.Empty)
                {
                    Throw(cargo[i], new Vector3(0f, 0f, 2.5f));
                    PlayerHealth.Hurt(cargo[i], damage * CargoCrash, "a crash in the back of a " + Word(net) + " at " + kmh.ToString("0") + " km/h");
                }
            }
        }

        private static void Throw(ulong clientId, Vector3 by)
        {
            if (ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                player.GetComponent<PlayerController>().ServerJolt(by);
            }
        }

        /// <summary>Every server frame per car: hard braking and hard pulling away throw people around.</summary>
        private void WatchCargo(VehicleEntry entry, float dt)
        {
            VehicleNet net = entry.net;
            if (!net.HasCargoSpace || net.Cargo.Count == 0)
            {
                entry.cargoSpeed = float.NaN;
                return;
            }
            if (net.Authority.State.tumbling)
            {
                VehicleSeats all = net.Cargo;
                float kmh = net.Authority.State.SpeedKmh;
                for (int i = 0; i < VanCargo.MostPeople; i++)
                {
                    if (all[i] != VehicleSeats.Empty)
                    {
                        PlayerMessages.Send(all[i], OutOfCargo(net, all[i], i, false) ?? "The " + Word(net) + " rolled over and you were thrown out.");
                        PlayerHealth.Hurt(all[i], 15f + kmh * 0.3f, "a " + Word(net) + " that rolled over");
                    }
                }
                return;
            }
            float speed = net.Authority.State.ForwardSpeed;
            if (float.IsNaN(entry.cargoSpeed))
            {
                entry.cargoSpeed = speed;
            }
            // What the speed was about a moment ago; the difference is how hard it brakes now.
            entry.cargoSpeed = Mathf.Lerp(entry.cargoSpeed, speed, 1f - Mathf.Exp(-dt / WindowSeconds));
            entry.cargoWait -= dt;
            float change = entry.cargoSpeed - speed;
            float jolt = VanCargo.Jolt(change);
            // In an ambulance everybody is strapped to the stretcher or holds on to a rail.
            if (jolt <= 0f || entry.cargoWait > 0f || net.Model.IsAmbulance)
            {
                return;
            }
            entry.cargoWait = JoltWait;
            VehicleSeats cargo = net.Cargo;
            for (int i = 0; i < VanCargo.MostPeople; i++)
            {
                if (cargo[i] != VehicleSeats.Empty)
                {
                    Throw(cargo[i], new Vector3(0f, 0f, Mathf.Sign(change) * (0.5f + jolt * MetresPerJolt)));
                    PlayerHealth.Hurt(cargo[i], 1f + jolt * DamagePerJolt, change > 0f ? "hard braking in the back of a " + Word(net) : "falling over in the back of a " + Word(net));
                }
            }
        }
    }
}
