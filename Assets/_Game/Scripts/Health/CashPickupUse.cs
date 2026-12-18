using CityGame.Core;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>Lets the local player aim at dropped cash and take it with the Interact button.</summary>
    [RequireComponent(typeof(CashPickup))]
    public sealed class CashPickupUse : Interactable
    {
        private CashPickup pickup;

        public override string Prompt => pickup.Prompt;

        private void Awake()
        {
            pickup = GetComponent<CashPickup>();
        }

        public override void Interact(bool repeat)
        {
            pickup.Ask();
        }
    }
}
