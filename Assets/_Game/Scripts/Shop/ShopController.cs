using CityGame.Core;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Shop
{
    /// <summary>
    /// The supermarket's rules and state. Lives on the interior's in-scene NetworkObject.
    /// The server owns every decision (ownership, stock, prices, baskets, payments); clients only send
    /// requests through RPCs and read the synced state. Split over several files by topic:
    /// this one holds ownership and the request plumbing.
    /// </summary>
    public partial class ShopController : NetworkBehaviour
    {
        /// <summary>"Nobody" for owner, cashier and checkout customer.</summary>
        public const ulong NoClient = ulong.MaxValue;

        [SerializeField] private string shopId = "supermarket";
        [SerializeField] private ItemCatalog catalog;
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private ShopDoors doors;
        [SerializeField, Tooltip("Every interaction target; the index is sent over the network.")]
        private ShopInteractable[] targets = new ShopInteractable[0];
        [SerializeField, Tooltip("Shop area in this object's local space (baskets are returned if a customer stays outside).")]
        private Bounds zone = new Bounds(new Vector3(0f, 2f, 7f), new Vector3(16.6f, 6f, 15f));

        private readonly NetworkVariable<ulong> owner = new NetworkVariable<ulong>(NoClient);
        private readonly NetworkVariable<long> funds = new NetworkVariable<long>();

        private InputAction resetAction;
        private string account;
        private int version;

        /// <summary>Server: somebody wants to see the books of the shop. The online part of the game shows the page.</summary>
        public static System.Action<ulong> Books { get; set; }

        /// <summary>The shop in the scene (null until it spawns).</summary>
        public static ShopController Instance { get; private set; }

        public ItemCatalog Catalog => catalog;
        public ulong OwnerId => owner.Value;
        public long Funds => funds.Value;
        public string Account => account;
        public ShopDoors Doors => doors;

        /// <summary>Increases on every synced change; clients rebuild cached texts when it moves.</summary>
        public int Version => version;

        public bool LocalIsOwner => IsSpawned && owner.Value != NoClient && owner.Value == NetworkManager.LocalClientId;

        private void Awake()
        {
            account = Wallets.ShopAccount(shopId);
            CreateParts();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            owner.OnValueChanged += OnOwnerChanged;
            funds.OnValueChanged += OnFundsChanged;

            if (IsServer)
            {
                Wallets.Service.Open(account, 0, 0);
                Wallets.Service.Changed += OnWalletChanged;
                funds.Value = Wallets.Service.GetBank(account);
                doors.StaffAccess = IsStaff;
                NetworkManager.OnClientDisconnectCallback += OnClientLeft;
            }

            if (IsClient)
            {
                StaffDoorInteractable.LocalIsStaff = () => LocalIsOwner;
                HudSources.Register(this);
                if (Debug.isDebugBuild && controls != null)
                {
                    resetAction = controls.FindAction("System/DebugResetShop", false);
                    resetAction?.Enable();
                }
            }
            SpawnParts();
        }

        public override void OnNetworkDespawn()
        {
            owner.OnValueChanged -= OnOwnerChanged;
            funds.OnValueChanged -= OnFundsChanged;
            if (IsServer)
            {
                if (Wallets.Current != null)
                {
                    Wallets.Current.Changed -= OnWalletChanged;
                }
                doors.StaffAccess = null;
                if (NetworkManager != null)
                {
                    NetworkManager.OnClientDisconnectCallback -= OnClientLeft;
                }
            }
            if (IsClient)
            {
                StaffDoorInteractable.LocalIsStaff = null;
                HudSources.Unregister(this);
            }
            DespawnParts();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (resetAction != null && resetAction.WasPressedThisFrame())
            {
                ResetOwnershipRpc();
            }
            if (IsServer)
            {
                UpdateServer(Time.deltaTime);
            }
        }

        // ---------------------------------------------------------------- ownership

        /// <summary>Server: the owner is staff (employees can be added here later).</summary>
        public bool IsStaff(ulong clientId)
        {
            return owner.Value != NoClient && owner.Value == clientId;
        }

        /// <summary>Server: the first player to claim becomes the owner (temporary test rule).</summary>
        public bool ServerClaim(ulong clientId)
        {
            if (owner.Value == clientId)
            {
                Tell(clientId, "You already own this shop.");
                return false;
            }
            if (IsOwned)
            {
                Tell(clientId, "This shop is already owned by " + OwnerName + ".");
                return false;
            }
            SetOwner(clientId);
            Tell(clientId, "You now own this shop. Order goods in the storage room.");
            return true;
        }

        /// <summary>Server: nobody owns the shop any more. Stock, prices and funds stay with the shop.</summary>
        public void ServerResetOwnership()
        {
            SetOwner(NoClient);
            ResetOwnerParts();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResetOwnershipRpc(RpcParams rpcParams = default)
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }
            ServerResetOwnership();
            Tell(rpcParams.Receive.SenderClientId, "Debug: shop ownership reset.");
        }

        private void OnClientLeft(ulong clientId)
        {
            if (owner.Value == clientId && ownerAccountId == 0)
            {
                ServerResetOwnership();
            }
            else if (owner.Value == clientId)
            {
                // A registered owner keeps the shop (and the box they carried) while offline.
                owner.Value = NoClient;
            }
            ClientLeftParts(clientId);
        }

        // ---------------------------------------------------------------- requests

        /// <summary>Client: the local player pressed E on a target. Menus open locally; everything else asks the server.</summary>
        public void ClientInteract(ShopInteractable target, bool repeat)
        {
            if (!IsSpawned)
            {
                return;
            }
            if (OpenLocalMenu(target))
            {
                return;
            }
            InteractRpc((byte)target.Id, repeat);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void InteractRpc(byte targetId, bool repeat, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            if (targetId >= targets.Length || targets[targetId] == null)
            {
                RpcGuard.Invalid(sender, "target");
                return;
            }
            ShopInteractable target = targets[targetId];
            if (!ServerChecks.CanReach(sender, target.Collider))
            {
                return;
            }
            ServerInteract(sender, target, repeat);
        }

        /// <summary>Server: one validated interaction from a player who is close enough.</summary>
        private void ServerInteract(ulong sender, ShopInteractable target, bool repeat)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.ClaimSign:
                    if (!repeat && IsOwned && Books != null)
                    {
                        Books(sender);
                    }
                    else if (!repeat)
                    {
                        ServerClaim(sender);
                    }
                    break;
                default:
                    ServerInteractParts(sender, target, repeat);
                    break;
            }
        }

        /// <summary>Server: shows a message to a player (NPC customers have no screen).</summary>
        private static void Tell(ulong clientId, string text)
        {
            if (!ShopRules.IsNpc(clientId))
            {
                PlayerMessages.Send(clientId, text);
            }
        }

        public ShopInteractable FindTarget(ShopTargetKind kind, int slot = -1)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null && targets[i].Kind == kind && (slot < 0 || targets[i].Slot == slot))
                {
                    return targets[i];
                }
            }
            return null;
        }

        /// <summary>True when the world position is inside the shop (including the doorway).</summary>
        public bool IsInsideShop(Vector3 worldPosition)
        {
            return zone.Contains(transform.InverseTransformPoint(worldPosition));
        }

        // ---------------------------------------------------------------- sync bookkeeping

        private void OnWalletChanged(string changedAccount)
        {
            if (changedAccount == account)
            {
                funds.Value = Wallets.Service.GetBank(account);
            }
        }

        private void OnOwnerChanged(ulong previous, ulong current)
        {
            Bump();
        }

        private void OnFundsChanged(long previous, long current)
        {
            Bump();
        }

        private void Bump()
        {
            version++;
            hudText = null;
        }
    }
}
