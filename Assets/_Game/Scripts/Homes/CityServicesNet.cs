using System;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Homes
{
    /// <summary>What a player can ask at a door, a desk or with a key in the hand.</summary>
    public enum HomeRequest : byte
    {
        ToggleLock = 0,
        Ring = 1,
        Knock = 2,
        BuyCopy = 3,
        ReplaceLost = 4,
        Give = 5,
        Drop = 6
    }

    /// <summary>
    /// The bank machines, keys and door bells over the network, on the same object as the other world services. Clients only ask. On the server it
    /// also makes sure that everybody who is in the world has an apartment and knows their own keys.
    /// </summary>
    public sealed class CityServicesNet : NetworkBehaviour, IDoorLocks
    {
        private const float CheckSeconds = 0.5f;
        private const float BellSeconds = 1f;
        private const float BellMetres = 40f;

        private readonly NetworkVariable<DoorBits> locked = new NetworkVariable<DoorBits>();
        private readonly System.Collections.Generic.HashSet<ulong> told = new System.Collections.Generic.HashSet<ulong>();
        private readonly System.Collections.Generic.Dictionary<ulong, float> rang = new System.Collections.Generic.Dictionary<ulong, float>();
        private HomeService homes;
        private UnityEngine.InputSystem.InputAction keysAction;
        private float nextCheck;
        private uint nextRequest = 1;

        public static CityServicesNet Instance { get; private set; }

        /// <summary>This player: the answer to the last request (done, or the reason why not).</summary>
        public static event Action<bool, string> Answered;

        /// <summary>Somebody rang (false) or knocked (true) at an apartment.</summary>
        public static event Action<DoorSpec, bool> Rang;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Answered = null;
            Rang = null;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            locked.OnValueChanged += OnLocks;
            if (IsServer)
            {
                homes = HomeService.Current;
                homes.LocksChanged += RefreshLocks;
                homes.KeysChanged += OnKeys;
                CityDoorsNet.Locks = this;
                NetworkManager.OnClientDisconnectCallback += OnGone;
                RefreshLocks();
            }
            HomeClient.SetLocks(locked.Value);
        }

        public override void OnNetworkDespawn()
        {
            locked.OnValueChanged -= OnLocks;
            if (homes != null)
            {
                homes.LocksChanged -= RefreshLocks;
                homes.KeysChanged -= OnKeys;
                homes = null;
                CityDoorsNet.Locks = null;
                NetworkManager.OnClientDisconnectCallback -= OnGone;
                if (IsHost)
                {
                    HomeService.End();
                }
            }
            if (Instance == this)
            {
                Instance = null;
                HomeClient.Clear();
            }
        }

        private static void OnLocks(DoorBits before, DoorBits now)
        {
            HomeClient.SetLocks(now);
        }

        // ---------------------------------------------------------------- server: state

        private void RefreshLocks()
        {
            locked.Value = homes.Locks();
        }

        public string WhyShut(ulong clientId, DoorSpec door)
        {
            return homes.WhyShut(clientId, door.flat);
        }

        private void OnGone(ulong clientId)
        {
            told.Remove(clientId);
            rang.Remove(clientId);
            CashMachines.Forget(clientId);
        }

        private void OnKeys(long owner)
        {
            foreach (ulong clientId in told)
            {
                if (homes.OwnerOf(clientId) == owner)
                {
                    SendState(clientId, owner);
                }
            }
        }

        private void SendState(ulong clientId, long owner)
        {
            StateRpc(homes.HomeOf(owner), homes.KeysOf(owner), RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        /// <summary>The keys button: at an apartment door it shows the lock and the bell, anywhere else the keys you carry. On a controller it also locks the car next to you.</summary>
        private void UseKeysButton()
        {
            if (keysAction == null)
            {
                keysAction = VehicleControlsWindow.Controls?.FindAction("Player/HomeKeys", true);
                keysAction?.Enable();
            }
            if (keysAction == null || !keysAction.WasPressedThisFrame() || Core.UiFocus.IsOpen || Core.PhoneFocus.Active || Housing.UI.BuildMode.Active || VehicleNet.LocalVehicle != null
                || Health.PlayerHealth.LocalCollapsed)
            {
                return;
            }
            DoorLeaf aimed = PlayerInteractor.Local != null ? PlayerInteractor.Local.Target as DoorLeaf : null;
            int flat = aimed != null ? aimed.View.Door.flat : 0;
            if (flat == 0 && keysAction.activeControl != null && keysAction.activeControl.device is UnityEngine.InputSystem.Gamepad && VehicleLocalControls.LockBeside())
            {
                return;
            }
            UI.CityWindow.Open(flat != 0 ? UI.CityPage.FlatDoor : UI.CityPage.Keys, flat);
        }

        private void Update()
        {
            if (IsClient)
            {
                UseKeysButton();
            }
            if (homes == null || Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                ulong id = clients[i].ClientId;
                CharacterEntry character = told.Contains(id) || clients[i].PlayerObject == null || !CharacterService.Exists ? null : CharacterService.Current.Find(id);
                if (character == null || !character.inWorld)
                {
                    continue;
                }
                told.Add(id);
                long owner = homes.OwnerOf(id);
                bool had = homes.OfOwner(owner) != null;
                SavedApartment home = homes.Ensure(owner, character.username);
                SendState(id, owner);
                if (home != null && (!had || (DateTime.UtcNow - home.assignedAt).TotalMinutes < 1d))
                {
                    PlayerMessages.Send(id, "You got an apartment: " + HomeService.Address(home.number) + ". The key is in your pocket.");
                }
            }
        }

        // ---------------------------------------------------------------- client: ask

        public void Ask(HomeRequest what, int number)
        {
            HomeRpc((byte)what, (short)number);
        }

        public void MoveMoney(bool deposit, long cents)
        {
            MoneyRpc(deposit, cents, nextRequest++);
        }

        [Rpc(SendTo.Server)]
        private void MoneyRpc(bool deposit, long cents, uint request, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !MayAct(sender))
            {
                return;
            }
            bool ok = CashMachines.Move(sender, deposit, cents, request, out string answer);
            AnswerRpc(ok, answer, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        private static bool MayAct(ulong clientId)
        {
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            return character != null && character.inWorld && !Health.PlayerHealth.IsCollapsed(clientId);
        }

        [Rpc(SendTo.Server)]
        private void HomeRpc(byte what, short number, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !MayAct(sender))
            {
                return;
            }
            string answer;
            switch ((HomeRequest)what)
            {
                case HomeRequest.ToggleLock: answer = homes.ToggleLock(sender, number); break;
                case HomeRequest.Ring:
                case HomeRequest.Knock: answer = Bell(sender, number, what == (byte)HomeRequest.Knock); break;
                case HomeRequest.BuyCopy: answer = homes.BuyCopy(sender, number); break;
                case HomeRequest.ReplaceLost: answer = homes.ReplaceLost(sender); break;
                case HomeRequest.Give: answer = homes.Give(sender, number); break;
                case HomeRequest.Drop: answer = homes.Drop(sender, number); break;
                default:
                    RpcGuard.Invalid(sender, "home request");
                    return;
            }
            AnswerRpc(true, answer, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        private string Bell(ulong sender, int number, bool knock)
        {
            DoorSpec door = DoorPlan.Flat(number);
            if (door == null || !homes.AtDoor(sender, number))
            {
                return "Stand at the door first.";
            }
            float now = Time.unscaledTime;
            if (rang.TryGetValue(sender, out float last) && now - last < BellSeconds)
            {
                return "Give them a moment.";
            }
            rang[sender] = now;
            // Only people in and around the building hear it.
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i].PlayerObject != null && (clients[i].PlayerObject.transform.position - door.World).sqrMagnitude < BellMetres * BellMetres)
                {
                    BellRpc((short)number, knock, RpcTarget.Single(clients[i].ClientId, RpcTargetUse.Temp));
                }
            }
            return knock ? "You knock on the door." : "You ring the bell.";
        }

        // ---------------------------------------------------------------- client: hear

        [Rpc(SendTo.SpecifiedInParams)]
        private void AnswerRpc(bool ok, string text, RpcParams rpcParams)
        {
            if (Answered != null)
            {
                Answered(ok, text);
            }
            else
            {
                Core.GameMessages.Show(text);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void StateRpc(int own, int[] keys, RpcParams rpcParams)
        {
            HomeClient.Set(own, keys);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BellRpc(short number, bool knock, RpcParams rpcParams)
        {
            DoorSpec door = DoorPlan.Flat(number);
            if (door != null)
            {
                Rang?.Invoke(door, knock);
            }
        }
    }
}
