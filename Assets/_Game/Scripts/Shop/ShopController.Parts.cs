using System.Text;

namespace CityGame.Shop
{
    /// <summary>
    /// Where the topic files (stocking, prices, checkout) plug into the controller's lifecycle,
    /// requests, HUD and prompts.
    /// </summary>
    public partial class ShopController
    {
        private void SpawnParts()
        {
        }

        private void DespawnParts()
        {
        }

        private void UpdateServer(float deltaTime)
        {
        }

        private void ResetOwnerParts()
        {
        }

        private void ClientLeftParts(ulong clientId)
        {
        }

        /// <summary>Client: opens a local menu instead of asking the server. True when a menu handled the press.</summary>
        private bool OpenLocalMenu(ShopInteractable target)
        {
            return false;
        }

        private void ServerInteractParts(ulong sender, ShopInteractable target, bool repeat)
        {
        }

        /// <summary>Client: true when holding E should repeat on this target.</summary>
        public bool Repeats(ShopInteractable target)
        {
            return false;
        }

        private void AppendOwnerHud(StringBuilder text)
        {
        }

        private void AppendCustomerHud(StringBuilder text)
        {
        }

        private string BuildPartPrompt(ShopInteractable target)
        {
            return null;
        }
    }
}
