using CityGame.Core;
using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Player
{
    /// <summary>Lets the server show a short message on one player's screen.</summary>
    public class PlayerMessages : NetworkBehaviour
    {
        /// <summary>Server only: shows text on the given client's HUD.</summary>
        public static void Send(ulong clientId, string text)
        {
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return;
            }
            PlayerMessages messages = player.GetComponent<PlayerMessages>();
            if (messages != null)
            {
                messages.ShowRpc(text);
            }
        }

        [Rpc(SendTo.Owner)]
        private void ShowRpc(string text)
        {
            GameMessages.Show(text);
        }
    }
}
