using CityGame.Core;
using CityGame.Economy;
using System.Text;

namespace CityGame.Shop
{
    /// <summary>Client side texts: HUD panel and interaction prompts, rebuilt only when the shop state changes.</summary>
    public partial class ShopController : IHudSource
    {
        private readonly StringBuilder textBuilder = new StringBuilder(256);
        private string hudText;
        private ShopInteractable promptTarget;
        private int promptVersion = -1;
        private string promptText;

        public string HudText
        {
            get
            {
                if (hudText == null)
                {
                    hudText = BuildHudText();
                }
                return hudText.Length > 0 ? hudText : null;
            }
        }

        /// <summary>Prompt for a target, cached until the target or the shop state changes.</summary>
        public string GetPrompt(ShopInteractable target)
        {
            if (!IsSpawned)
            {
                return null;
            }
            if (target != promptTarget || version != promptVersion)
            {
                promptTarget = target;
                promptVersion = version;
                promptText = BuildPrompt(target);
            }
            return promptText;
        }

        private string BuildHudText()
        {
            textBuilder.Clear();
            if (LocalIsOwner)
            {
                textBuilder.Append("Your shop\nFunds  ").Append(Money.Format(funds.Value));
                AppendOwnerHud(textBuilder);
            }
            AppendCustomerHud(textBuilder);
            return textBuilder.ToString();
        }

        private string BuildPrompt(ShopInteractable target)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.ClaimSign:
                    if (owner.Value == NoClient)
                    {
                        return "[E] Claim this shop (test)";
                    }
                    return LocalIsOwner ? "You own this shop" : "Owned by Player " + owner.Value;
                default:
                    return BuildPartPrompt(target);
            }
        }
    }
}
