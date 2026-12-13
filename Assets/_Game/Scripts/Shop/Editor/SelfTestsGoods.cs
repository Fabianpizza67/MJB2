using System.Collections.Generic;
using CityGame.Core.EditorTools;
using UnityEditor;

namespace CityGame.Shop.EditorTools
{
    /// <summary>Checks the 8 goods: unique ids, sane prices, visuals with instanced materials.</summary>
    public static class SelfTestsGoods
    {
        private static readonly string[] ExpectedNames = { "Bread", "Milk", "Water", "Soda", "Chips", "Apples", "Canned soup", "Cookies" };

        public static void Run()
        {
            ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(GoodsBuilder.CatalogPath);
            SelfTests.Check(catalog != null, "item catalog exists (City/Create Shop Goods)");
            if (catalog == null)
            {
                return;
            }
            SelfTests.Check(catalog.Count == ExpectedNames.Length, "catalog has 8 goods");

            HashSet<string> ids = new HashSet<string>();
            bool sane = true;
            bool visuals = true;
            for (int i = 0; i < catalog.Count; i++)
            {
                ItemDefinition item = catalog.Get(i);
                if (item == null)
                {
                    sane = false;
                    continue;
                }
                SelfTests.Check(i < ExpectedNames.Length && item.DisplayName == ExpectedNames[i], "good " + i + " is " + (i < ExpectedNames.Length ? ExpectedNames[i] : "?"));
                ids.Add(item.Id);
                sane &= item.ImportCostCents > 0 && item.DefaultPriceCents > item.ImportCostCents;
                visuals &= item.Mesh != null && item.Material != null && item.Material.enableInstancing
                           && item.Size.x > 0f && item.Size.y > 0f && item.Size.z > 0f;
            }
            SelfTests.Check(ids.Count == catalog.Count, "goods have unique ids");
            SelfTests.Check(sane, "every good costs more than nothing and sells above its import cost by default");
            SelfTests.Check(visuals, "every good has a primitive mesh and an instanced shared material");
            SelfTests.Check(catalog.Count < ItemCatalog.None, "goods fit in one byte index");
        }
    }
}
