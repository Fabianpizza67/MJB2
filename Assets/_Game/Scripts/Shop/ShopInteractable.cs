using CityGame.Core;
using UnityEngine;

namespace CityGame.Shop
{
    public enum ShopTargetKind : byte
    {
        ClaimSign = 0,
        Slot = 1,
        PriceLabel = 2,
        Counter = 3,
        Terminal = 4,
        Register = 5,
        Crate = 6
    }

    /// <summary>
    /// A thing in the shop you can use with E. It only forwards to the ShopController, which shows the
    /// prompt, opens local menus and sends requests to the server. Its index in the controller's target
    /// list is what goes over the network.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ShopInteractable : Interactable
    {
        [SerializeField] private ShopController shop;
        [SerializeField] private ShopTargetKind kind;
        [SerializeField, Tooltip("Shelf slot index for Slot and PriceLabel targets.")]
        private int slot = -1;
        [SerializeField, Tooltip("Index in ShopController's target list (set by the builder).")]
        private int id;

        private Collider cachedCollider;

        public ShopTargetKind Kind => kind;
        public int Slot => slot;
        public int Id => id;
        public ShopController Shop => shop;

        public Collider Collider
        {
            get
            {
                if (cachedCollider == null)
                {
                    cachedCollider = GetComponent<Collider>();
                }
                return cachedCollider;
            }
        }

        public override string Prompt => shop.GetPrompt(this);

        public override bool Forgiving => kind == ShopTargetKind.Counter || kind == ShopTargetKind.Terminal || kind == ShopTargetKind.Register;

        public override bool Repeats => shop.Repeats(this);

        public override void Interact(bool repeat)
        {
            shop.ClientInteract(this, repeat);
        }

        public void Configure(ShopController shop, ShopTargetKind kind, int slot, int id)
        {
            this.shop = shop;
            this.kind = kind;
            this.slot = slot;
            this.id = id;
        }
    }
}
