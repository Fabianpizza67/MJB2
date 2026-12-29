using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The car services that are not one car: test cars from the kiosk, fuel and charging, the garage, repair kits, walking between the
    /// city and the test area, and the car gates. One spawned object; clients only ask, the server checks where the player stands.
    /// </summary>
    public sealed class VehicleWorldNet : NetworkBehaviour
    {
        public const string PrefabResource = "Vehicles/VehicleWorld";
        private const float GateCooldown = 3f;
        private const float GateMaxKmh = 60f;

        public static VehicleWorldNet Instance { get; private set; }

        private readonly System.Collections.Generic.Dictionary<ulong, float> gateUsed = new System.Collections.Generic.Dictionary<ulong, float>();

        private readonly VehicleVisibility visibility = new VehicleVisibility();

        public override void OnNetworkSpawn()
        {
            Instance = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        // ---------------------------------------------------------------- client requests

        public void RequestTravel(VehicleTravelPoint.Kind kind)
        {
            TravelRpc((byte)kind);
        }

        public void RequestRefill(bool charger)
        {
            RefillRpc(charger);
        }

        public void RequestTestCar(int model, int paint)
        {
            TestCarRpc((byte)Mathf.Clamp(model, 0, 255), (byte)Mathf.Clamp(paint, 0, 255));
        }

        public void RequestReturnCars()
        {
            ReturnCarsRpc();
        }

        public void RequestGarage(byte action)
        {
            GarageRpc(action);
        }

        // ---------------------------------------------------------------- server

        [Rpc(SendTo.Server)]
        private void TravelRpc(byte kind, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !ServerChecks.TryGetPlayer(sender, out NetworkObject player))
            {
                return;
            }
            PlayerController controller = player.GetComponent<PlayerController>();
            if (controller == null || controller.Mount != null)
            {
                return;
            }
            bool toTest = kind == (byte)VehicleTravelPoint.Kind.ToTestArea;
            Vector3 sign = toTest ? L.CitySign : L.World(L.ToCitySignLocal);
            if (!ServerChecks.IsNearFlat(sender, sign, L.DeskReach))
            {
                return;
            }
            if (toTest)
            {
                controller.ServerTeleport(L.World(L.ArrivalLocal), L.ArrivalYaw);
                PlayerMessages.Send(sender, "Car test area: choose a car at the kiosk. Drive through the blue gate to reach the city.");
            }
            else
            {
                controller.ServerTeleport(L.CityArrival, L.CityArrivalYaw);
            }
        }

        [Rpc(SendTo.Server)]
        private void RefillRpc(bool charger, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            Vector3 station = charger ? L.World(L.ChargerLocal) : NearestPump(sender);
            if (!ServerChecks.IsNearFlat(sender, station, L.PumpReach))
            {
                PlayerMessages.Send(sender, "Stand at the pump.");
                return;
            }
            VehicleEntry car = VehicleService.Current.NearestCar(sender, station, L.PumpReach);
            if (car == null)
            {
                PlayerMessages.Send(sender, "Park the car next to the " + (charger ? "charger." : "pump."));
                return;
            }
            PlayerMessages.Send(sender, VehicleService.Current.TryRefill(sender, car, charger));
        }

        private static Vector3 NearestPump(ulong clientId)
        {
            Vector3 a = L.World(L.PumpALocal);
            Vector3 b = L.World(L.PumpBLocal);
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return a;
            }
            Vector3 p = player.transform.position;
            return (p - a).sqrMagnitude <= (p - b).sqrMagnitude ? a : b;
        }

        [Rpc(SendTo.Server)]
        private void TestCarRpc(byte model, byte paint, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            if (!ServerChecks.IsNearFlat(sender, L.World(L.KioskLocal), L.DeskReach))
            {
                return;
            }
            PlayerMessages.Send(sender, VehicleService.Current.TryTakeTestCar(sender, model, paint));
        }

        [Rpc(SendTo.Server)]
        private void ReturnCarsRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            if (!ServerChecks.IsNearFlat(sender, L.World(L.KioskLocal), L.DeskReach))
            {
                return;
            }
            PlayerMessages.Send(sender, VehicleService.Current.ReturnTestCars(sender));
        }

        /// <summary>0 = repair the nearest car, 1 = buy a repair kit, 2 = use a repair kit on the nearest car.</summary>
        [Rpc(SendTo.Server)]
        private void GarageRpc(byte action, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists || action > 2)
            {
                return;
            }
            Vector3 counter = L.World(L.GarageCounterLocal);
            if (action != 2 && !ServerChecks.IsNearFlat(sender, counter, L.GarageReach))
            {
                return;
            }
            VehicleService service = VehicleService.Current;
            if (action == 0 && Life.LifeWorld.Exists)
            {
                PlayerMessages.Send(sender, "The garage in the town repairs cars now.");
                return;
            }
            if (action == 1)
            {
                PlayerMessages.Send(sender, service.TryBuyRepairKit(sender));
                return;
            }
            Vector3 from = action == 0 ? counter : PlayerSpot(sender);
            VehicleEntry car = action == 0 ? service.NearestCar(sender, from, L.GarageReach) : service.CarBeside(sender, from, 4f);
            if (action == 0 && (car == null || service.RepairCost(car) <= 0))
            {
                string mechanic = service.TryMechanic(sender);
                if (mechanic != null)
                {
                    PlayerMessages.Send(sender, mechanic);
                    return;
                }
            }
            if (car == null)
            {
                PlayerMessages.Send(sender, action == 0 ? "Drive the car into the garage first." : "Stand next to the car.");
                return;
            }
            PlayerMessages.Send(sender, action == 0 ? service.TryGarageRepair(sender, car) : service.TryUseRepairKit(sender, car));
        }

        private static Vector3 PlayerSpot(ulong clientId)
        {
            return ServerChecks.TryGetPlayer(clientId, out NetworkObject player) ? player.transform.position : new Vector3(0f, -10000f, 0f);
        }

        // ---------------------------------------------------------------- gates (server)

        private void Update()
        {
            if (!IsServer || !VehicleService.Exists)
            {
                return;
            }
            float now = Time.unscaledTime;
            visibility.Step(NetworkManager);
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                VehicleNet car = VehicleNet.All[i];
                if (car.Authority == null || car.Driver == VehicleSeats.Empty)
                {
                    continue;
                }
                Vector3 p = car.Authority.State.position;
                bool inPadGate = L.InBox(p, L.World(L.PadGateMinLocal), L.World(L.PadGateMaxLocal));
                bool inCityGate = !inPadGate && L.InBox(p, L.CityGateMin, L.CityGateMax);
                if (!inPadGate && !inCityGate)
                {
                    continue;
                }
                if (gateUsed.TryGetValue(car.NetworkObjectId, out float used) && now - used < GateCooldown)
                {
                    continue;
                }
                if (car.Authority.State.SpeedKmh > GateMaxKmh)
                {
                    continue;
                }
                gateUsed[car.NetworkObjectId] = now;
                if (inPadGate)
                {
                    car.ServerPlace(Ground(L.CityCarArrival), L.CityCarArrivalYaw);
                }
                else
                {
                    car.ServerPlace(Ground(L.World(L.PadCarArrivalLocal)), L.PadCarArrivalYaw);
                }
            }
        }

        /// <summary>The ground under a point (so a car arrives standing on the road, not floating or sunk).</summary>
        private static Vector3 Ground(Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }
            return point;
        }
    }
}
