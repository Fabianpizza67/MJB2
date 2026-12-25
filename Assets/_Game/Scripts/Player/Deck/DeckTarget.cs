using CityGame.Core;
using UnityEngine;

namespace CityGame.Player.Deck
{
    /// <summary>What the local player aims at on board, as any other thing to use.</summary>
    public sealed class DeckTarget : Interactable
    {
        private IDeck deck;
        private DeckUse use;

        public override string Prompt => use?.prompt();

        /// <summary>This target, or null when nothing on board is looked at.</summary>
        public Interactable Look(DeckMount mount, Transform eye)
        {
            deck = mount.Deck;
            Transform root = deck.DeckRoot;
            use = DeckMount.Aim(deck, root.InverseTransformPoint(eye.position), root.InverseTransformDirection(eye.forward), PlayerInteractor.Reach);
            return use != null ? this : null;
        }

        public override void Interact(bool repeat)
        {
            if (!repeat && use != null)
            {
                deck.LocalUse(use.id);
            }
        }
    }
}
