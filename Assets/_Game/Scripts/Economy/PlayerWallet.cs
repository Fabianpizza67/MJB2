using CityGame.Core;
using Unity.Netcode;

namespace CityGame.Economy
{
    /// <summary>
    /// On the player prefab. The server copies the player's balances from the wallet service into two
    /// owner-only network variables; the owner shows them on the HUD. Clients can never change them.
    /// </summary>
    public class PlayerWallet : NetworkBehaviour, IHudSource
    {
        private readonly NetworkVariable<long> cash = new NetworkVariable<long>(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<long> bank = new NetworkVariable<long>(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        private string account;
        private string hudText;

        public long Cash => cash.Value;
        public long Bank => bank.Value;

        /// <summary>Server: this player's account id.</summary>
        public string Account => account;

        public string HudText
        {
            get
            {
                if (hudText == null)
                {
                    hudText = "Cash   " + Money.Format(cash.Value) + "\nBank   " + Money.Format(bank.Value);
                }
                return hudText;
            }
        }

        public override void OnNetworkSpawn()
        {
            account = Wallets.PlayerAccount(OwnerClientId);
            if (IsServer)
            {
                Wallets.OpenPlayer(OwnerClientId);
                Wallets.Service.Changed += OnAccountChanged;
                Refresh();
            }
            if (IsOwner)
            {
                cash.OnValueChanged += OnValueChanged;
                bank.OnValueChanged += OnValueChanged;
                HudSources.Register(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && Wallets.Current != null)
            {
                Wallets.Current.Changed -= OnAccountChanged;
            }
            if (IsOwner)
            {
                cash.OnValueChanged -= OnValueChanged;
                bank.OnValueChanged -= OnValueChanged;
                HudSources.Unregister(this);
            }
        }

        private void OnAccountChanged(string changed)
        {
            if (changed == account)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            IWalletService service = Wallets.Service;
            cash.Value = service.GetCash(account);
            bank.Value = service.GetBank(account);
        }

        private void OnValueChanged(long previous, long current)
        {
            hudText = null;
        }
    }
}
