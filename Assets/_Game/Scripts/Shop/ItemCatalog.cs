using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>All goods the game knows. Network messages refer to goods by their index in this list.</summary>
    [CreateAssetMenu(menuName = "City/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        /// <summary>Index value meaning "no item" (indexes are sent as one byte).</summary>
        public const byte None = 255;

        [SerializeField] private ItemDefinition[] items = new ItemDefinition[0];

        public int Count => items.Length;

        public ItemDefinition Get(int index)
        {
            return index >= 0 && index < items.Length ? items[index] : null;
        }

        public bool IsValid(int index)
        {
            return index >= 0 && index < items.Length && items[index] != null;
        }

        public int IndexOf(string id)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && items[i].Id == id)
                {
                    return i;
                }
            }
            return -1;
        }

        public void SetItems(ItemDefinition[] definitions)
        {
            items = definitions;
        }
    }
}
