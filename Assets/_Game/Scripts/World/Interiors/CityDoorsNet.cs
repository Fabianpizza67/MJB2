using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What the server asks before it opens a door with a lock. Set by the apartments.</summary>
    public interface IDoorLocks
    {
        /// <summary>Null when this player may open the door now, else what to tell them.</summary>
        string WhyShut(ulong clientId, DoorSpec door);
    }

    /// <summary>
    /// The doors over the network, on the same object as the other world services. Clients only ask; the server checks the reach, the lock and
    /// whether somebody stands in the doorway, and everybody gets the result.
    /// </summary>
    public sealed class CityDoorsNet : NetworkBehaviour
    {
        public const float Reach = 3.2f;

        /// <summary>Doors close again when nobody is this near; an apartment door closes behind you.</summary>
        public const float NobodyNear = 25f;
        public const float FlatDoorSeconds = 12f;

        /// <summary>Time to drive in or out.</summary>
        private const float GarageSeconds = 45f;
        private const float CheckSeconds = 1f;

        private readonly NetworkVariable<DoorBits> open = new NetworkVariable<DoorBits>();
        private readonly float[] openedAt = new float[DoorPlan.MaxDoors];
        private float nextCheck;
        private HospitalLifts lifts;

        private HospitalLifts LiftsNow => lifts ?? (lifts = new HospitalLifts(this));

        /// <summary>Server: sends a lift of the hospital to a storey.</summary>
        public bool SendLift(int lift, int floor)
        {
            return LiftsNow.Send(lift, floor);
        }

        public static CityDoorsNet Instance { get; private set; }

        public static IDoorLocks Locks { get; set; }

        /// <summary>A door that was broken open: it stays open until it is repaired.</summary>
        public static System.Func<int, bool> BrokenDoor { get; set; }

        /// <summary>The same question for the cells and staff doors of the police and the prison. Without it they stay shut.</summary>
        public static IDoorLocks LawLocks { get; set; }

        /// <summary>The same question for the front door of a building that a company rents. Other front doors have no lock.</summary>
        public static IDoorLocks ShopLocks { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Locks = null;
            BrokenDoor = null;
            LawLocks = null;
            ShopLocks = null;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            open.OnValueChanged += OnChanged;
            CityDoors.Set(open.Value, true);
            DoorView.RefreshAll(true);
        }

        public override void OnNetworkDespawn()
        {
            open.OnValueChanged -= OnChanged;
            if (Instance == this)
            {
                Instance = null;
                CityDoors.Set(default, true);
                DoorView.RefreshAll(true);
            }
        }

        private static void OnChanged(DoorBits before, DoorBits now)
        {
            CityDoors.Set(now, false);
            DoorView.RefreshAll(false);
        }

        public void Request(DoorSpec door)
        {
            ToggleRpc((ushort)door.index);
        }

        [Rpc(SendTo.Server)]
        private void ToggleRpc(ushort index, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            string answer = ServerToggle(sender, index);
            if (answer != null)
            {
                PlayerMessages.Send(sender, answer);
            }
        }

        /// <summary>Server: opens or closes a door for a player. Returns what to tell them, or null.</summary>
        public string ServerToggle(ulong clientId, int index)
        {
            if (index >= DoorPlan.All.Count || !CanReach(clientId, DoorPlan.All[index], Reach) || Health.PlayerHealth.IsCollapsed(clientId))
            {
                return null;
            }
            DoorSpec door = DoorPlan.All[index];
            if (door.kind == DoorKind.Lift)
            {
                return open.Value.Get(index) ? null : LiftsNow.Call(door);
            }
            if (BrokenDoor != null && BrokenDoor(index))
            {
                if (!open.Value.Get(index))
                {
                    ServerOpen(door);
                }
                return "This door is broken. It does not shut any more.";
            }
            if (open.Value.Get(index))
            {
                return Close(door) ? null : "Somebody is standing in the doorway.";
            }
            if (door.flat != 0)
            {
                string shut = Locks != null ? Locks.WhyShut(clientId, door) : "This door is locked.";
                if (shut != null)
                {
                    return shut;
                }
            }
            if (door.kind == DoorKind.Cell || door.kind == DoorKind.Staff)
            {
                string shut = LawLocks != null ? LawLocks.WhyShut(clientId, door) : "This door is locked.";
                if (shut != null)
                {
                    return shut;
                }
            }
            if (door.kind == DoorKind.Entrance && ShopLocks != null)
            {
                string shut = ShopLocks.WhyShut(clientId, door);
                if (shut != null)
                {
                    return shut;
                }
            }
            ServerOpen(door);
            return null;
        }

        public void ServerOpen(DoorSpec door)
        {
            openedAt[door.index] = Time.unscaledTime;
            open.Value = open.Value.With(door.index, true);
        }

        /// <summary>Server: shuts a door if nobody stands in it.</summary>
        public bool Close(DoorSpec door)
        {
            if (Blocked(door))
            {
                return false;
            }
            open.Value = open.Value.With(door.index, false);
            return true;
        }

        /// <summary>Server: the player's eye is close to the door, on the same storey.</summary>
        public static bool CanReach(ulong clientId, DoorSpec door, float reach)
        {
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return false;
            }
            Vector3 away = door.World - player.transform.position;
            return Mathf.Abs(away.y) < 1.6f && new Vector2(away.x, away.z).sqrMagnitude <= reach * reach;
        }

        private static bool Blocked(DoorSpec door)
        {
            for (int i = 0; i < NetworkManager.Singleton.ConnectedClientsList.Count; i++)
            {
                NetworkObject player = NetworkManager.Singleton.ConnectedClientsList[i].PlayerObject;
                if (player != null && InDoorway(door, player.transform.position))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Feet in the opening, so a closing door would go through the body.</summary>
        public static bool InDoorway(DoorSpec door, Vector3 feet)
        {
            Vector3 p = Quaternion.Euler(0f, -door.Yaw, 0f) * (feet - door.World);
            return Mathf.Abs(p.x) < door.width * 0.5f + 0.1f && Mathf.Abs(p.z) < 0.42f && Mathf.Abs(p.y) < 1.5f;
        }

        private void Update()
        {
            if (!IsServer)
            {
                return;
            }
            LiftsNow.Tick();
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            DoorBits now = open.Value;
            if (now.Equals(default))
            {
                return;
            }
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                if (!now.Get(i))
                {
                    continue;
                }
                DoorSpec door = DoorPlan.All[i];
                if (door.kind == DoorKind.Lift || BrokenDoor != null && BrokenDoor(i))
                {
                    continue;
                }
                bool behindYou = (door.flat != 0 || door.kind == DoorKind.Cell || door.kind == DoorKind.Staff) && Time.unscaledTime - openedAt[i] > (door.IsGarage ? GarageSeconds : FlatDoorSeconds);
                if (behindYou || !AnyoneNear(door.World, NobodyNear))
                {
                    Close(door);
                }
            }
        }

        public static bool AnyoneNear(Vector3 place, float metres)
        {
            var clients = NetworkManager.Singleton.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject player = clients[i].PlayerObject;
                if (player != null && (player.transform.position - place).sqrMagnitude < metres * metres)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
