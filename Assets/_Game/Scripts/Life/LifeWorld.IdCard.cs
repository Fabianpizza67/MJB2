using System;
using CityGame.Characters;

namespace CityGame.Life
{
    /// <summary>
    /// The ID card is a thing in a pocket or the backpack. The town hall knows whether somebody has a valid one; this keeps the pockets the same as that, so
    /// everybody who had a card before there was a thing for it gets it by itself. With every place full the card stays in the wallet: it can still be shown
    /// from the menu for people, and it goes to the first place that comes free. Nobody else can take it, and it does not go in a box, a car or a shop.
    /// </summary>
    public sealed partial class LifeWorld
    {
        // Replaceable for the self-tests.
        /// <summary>A valid card? Null when nobody knows (without the town hall).</summary>
        public Func<ulong, bool?> HasCard = DefaultHasCard;
        public Action<ulong, bool> CardInHand = DefaultCardInHand;
        public Func<ulong, string> ShowCard = PlayerCharacter.ServerShow;

        private static bool? DefaultHasCard(ulong client)
        {
            CharacterEntry entry = CharacterService.Current?.Find(client);
            return entry != null && entry.inWorld ? entry.record.HasValidCard : (bool?)null;
        }

        private static void DefaultCardInHand(ulong client, bool on)
        {
            CharacterService.Current?.Hold(client, on);
        }

        /// <summary>Why nobody puts this away or gives it to somebody, or null.</summary>
        private string WhyKeep(ulong client, ItemDef def)
        {
            if (def == null)
            {
                return null;
            }
            if (def.id == Life.Items.IdCard)
            {
                return "Keep your ID card with you. Hold it and look at somebody to show it.";
            }
            return def.police && Player(client)?.duty == Jobs.Police ? "That belongs to the police. Hand it in at the lockers." : null;
        }

        /// <summary>Somebody has a valid card, but no place for it.</summary>
        public bool CardInWallet(LifePlayer player)
        {
            return HasCard(player.client) == true && Items.PackOf(player.owner).Count(Life.Items.IdCard) == 0;
        }

        /// <summary>One card in the pockets of who has a valid one, and none in those of the others.</summary>
        public void CheckCard(LifePlayer player)
        {
            bool? has = HasCard(player.client);
            if (!has.HasValue)
            {
                return;
            }
            Pack pack = Items.PackOf(player.owner);
            int there = pack.Count(Life.Items.IdCard);
            int right = has.Value ? 1 : 0;
            if (there == right)
            {
                return;
            }
            LifeChange change = new LifeChange();
            ItemDef card = Life.Items.Find(Life.Items.IdCard);
            if (there > right)
            {
                pack.Take(card.id, there - right, change);
            }
            else if (!pack.Put(card, 1, change))
            {
                if (!player.toldCard)
                {
                    player.toldCard = true;
                    Tell(player.client, "Your pockets are full, so your ID card is in your wallet. It goes to the first place that comes free.");
                }
                return;
            }
            Items.Done(player.owner, change);
        }

        private void ShowCardRow(LifePlayer player, LifePlayer near, MenuPage page)
        {
            if (near != null && CardInWallet(player))
            {
                page.Button("Show your ID card", "showcard");
            }
        }
    }
}
