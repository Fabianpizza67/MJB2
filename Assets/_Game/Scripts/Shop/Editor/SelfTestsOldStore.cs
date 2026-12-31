using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Core.EditorTools;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Shop.EditorTools
{
    /// <summary>The first supermarket (Noordergracht 35) is a shop for rent like the others, and the town keeps a supermarket that nobody can rent.</summary>
    public static class SelfTestsOldStore
    {
        private const string Address = "Noordergracht 35";

        public static void Run()
        {
            SelfTests.Check(Object.FindAnyObjectByType<ShopController>(FindObjectsInactive.Include) == null && GameObject.Find("Supermarket_Interior") == null, "old store: the shop with the sign to claim it is out of the scene");
            IslandBuilding[] all = IslandData.Current.buildings;
            List<int> here = new List<int>();
            List<int> markets = new List<int>();
            for (int i = 0; i < all.Length; i++)
            {
                if (ShopFloor.Address(i) == Address)
                {
                    here.Add(i);
                }
                if (all[i].kind == "market")
                {
                    markets.Add(i);
                }
            }
            SelfTests.Check(here.Count == 1 && here[0] == all.Length - 1, "old store: one building has that address, behind all others in the list, so rented buildings keep their number");
            IslandBuilding b = all[here.Count > 0 ? here[0] : 0];
            SelfTests.Check(b.x == 14f && b.z == 21f && b.width == 16f && b.depth == 14f, "old store: it stands where it stood");
            SelfTests.Check(ShopFloor.CanRent(here[0]) && ShopFloor.TypeOf(here[0]) == "Shop" && b.CanEnter, "old store: a company can rent it");
            List<Fitting> kit = new List<Fitting>();
            foreach (FittingKind kind in new[] { FittingKind.Shelf, FittingKind.Register, FittingKind.Crate })
            {
                Fitting f = new Fitting { id = kit.Count + 1, kind = kind };
                f.placed = ShopFloor.Start(b, kit, kind, out f.x, out f.z, out f.turn);
                kit.Add(f);
            }
            SelfTests.Check(kit.TrueForAll(f => f.placed), "old store: the first shelf, the register and the crate have a place");
            bool plate = false;
            foreach (NumberPlate p in IslandData.Current.plates)
            {
                plate |= p.street == b.street && p.number == b.number;
            }
            SelfTests.Check(!plate, "old store: one number plate, that of the new building");

            SelfTests.Check(markets.Count == 1 && !ShopFloor.CanRent(markets[0]), "old store: the town keeps its own supermarket, and nobody can rent that one");
            List<DeskSpec> desks = new List<DeskSpec>();
            WorkRooms.Build(new CityMesh(), all[markets[0]], desks);
            SelfTests.Check(desks.Exists(d => d.kind == DeskKind.MarketTill) && desks.Exists(d => d.kind == DeskKind.MarketShelf), "old store: that supermarket has shelves and tills");
        }
    }
}
