using CityGame.Network;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Player
{
    /// <summary>On the player prefab: the name everyone may see and, for the owner only, whether they are an admin or an inviter.</summary>
    public class PlayerIdentity : NetworkBehaviour
    {
        private readonly NetworkVariable<FixedString64Bytes> displayName = new NetworkVariable<FixedString64Bytes>();
        private readonly NetworkVariable<bool> admin = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> inviter = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        /// <summary>The local player's identity (null until spawned).</summary>
        public static PlayerIdentity Local { get; private set; }

        public string DisplayName => displayName.Value.ToString();

        /// <summary>Only decides whether the admin panel is offered; the server checks every admin request itself.</summary>
        public bool IsAdmin => admin.Value;

        /// <summary>Only decides whether F10 offers the invites; the server checks every request itself.</summary>
        public bool IsInviter => inviter.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                displayName.Value = new FixedString64Bytes(PlayerAccounts.DisplayName(OwnerClientId));
                bool known = PlayerAccounts.TryGet(OwnerClientId, out PlayerAccounts.Entry entry);
                admin.Value = known && entry.isAdmin;
                inviter.Value = known && entry.isInviter;
            }
            if (IsOwner)
            {
                Local = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        /// <summary>Server: the account's admin flag changed while the player is online.</summary>
        public void ServerSetAdmin(bool value)
        {
            if (IsServer)
            {
                admin.Value = value;
            }
        }

        /// <summary>Server: the account became or stopped being an inviter while the player is online.</summary>
        public void ServerSetInviter(bool value)
        {
            if (IsServer)
            {
                inviter.Value = value;
            }
        }
    }
}
