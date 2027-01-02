using System.Threading.Tasks;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Economy;
using CityGame.Life.UI;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A company from the desk in the town hall to a customer at the till, as the player sees it.</summary>
    public static partial class LifePlayTest
    {
        private const int TestShop = 290;

        private static async Task Company()
        {
            Wallets.Service.TryTransfer(WalletAccounts.External, MoneyKind.Bank, Life.WalletOf(Me), MoneyKind.Bank, 200000, "play test");
            CompanyWorld all = Life.Companies;
            await GoTo("hall", new Vector3(0f, 0f, -4.6f), 180f);
            await Open("companydesk");
            await Picture("company-desk");
            await Choose("Start a new company: shop");
            await Until(() => !LifeClient.Waiting, "no request under way");
            LifeNet.Instance.Choose(false, LifeWindow.Page, LifeWindow.Page.rows.Find(r => r.text.StartsWith("Start the")).act, "Winkel Zon");
            await Until(() => all.OwnedBy(Mine.owner).Count == 1, "a company");
            Company c = all.OwnedBy(Mine.owner)[0];
            c.colour = 4;
            c.colourB = 2;
            c.icon = 4;
            Check(all.PutIn(Mine, c, 100000).Contains("account"), "company: money in its account");
            Check(all.Rent(Mine, c, TestShop) == null, "company: a shop is rented");
            Check(ShopFronts.All.ContainsKey(TestShop) && RentedRooms.Has(ShopFloor.Of(TestShop)), "company: everybody knows it is rented");
            all.TestBuy(Mine, c, FittingKind.Crate);
            all.TestBuy(Mine, c, FittingKind.Shelf);
            all.BuyFitting(Mine, c, FittingKind.Sign);
            IslandBuilding b = ShopFloor.Of(TestShop);
            await GoTo(b.World(new Vector3(b.door, 0f, 7f)) + Vector3.up * 0.1f, b.yaw + 180f);
            await Picture("company-closed");
            DoorSpec door = null;
            foreach (DoorSpec d in DoorPlan.All)
            {
                door = d.building == b && d.kind == DoorKind.Entrance ? d : door;
            }
            await GoTo(b.World(new Vector3(b.door, 0f, -2f)) + Vector3.up * 0.1f, b.yaw + 180f);
            Fitting shelf = c.fittings.Find(f => f.kind == FittingKind.Shelf && f.placed);
            string[] goods = { "apple", "milk", "sandwich", "cheese", "bread_roll", "water", "soda" };
            for (int i = 0; i < goods.Length; i++)
            {
                if (Items.Find(goods[i]) != null)
                {
                    Give(goods[i], 6);
                    all.PutGoods(Mine, c, shelf, i, goods[i], 6);
                }
            }
            await GoTo(ShopFloor.World(b, shelf, 1.6f) + Vector3.up * 0.1f, b.yaw + shelf.turn + 180f);
            await Task.Delay(700);
            await Picture("company-shelf");
            await Open("shelf:" + c.id + "." + shelf.id);
            await Picture("company-shelf-window");
            LifeWindow.Close();

            // Build mode, with the server's own answer.
            await Open("fit:" + c.id);
            await Picture("company-fit");
            Fitting crate = c.fittings.Find(f => f.kind == FittingKind.Crate);
            await Until(() => !LifeClient.Waiting, "no request under way");
            LifeWindow.Close();
            LifeNet.Instance.Ask(LifeAsk.Build, 1);
            await Until(() => Housing.UI.BuildMode.Active, "build mode");
            await Frames(20);
            await Picture("company-placing");
            float x = 0f;
            float z = -5f;
            Check(ShopFloor.Find(b, c.fittings, FittingKind.Crate, ref x, ref z, 90), "company: room for a crate");
            await Until(() => !LifeClient.Waiting, "no request under way");
            Housing.HomeFloor.Pack(x, 0f, z, 90, out int packed, out int rest);
            LifeNet.Instance.Ask(LifeAsk.PlaceFitting, crate.id, packed, rest);
            await Until(() => crate.placed || LifeClient.Waiting == false, "an answer about the crate");
            Check(crate.placed && crate.turn == 90 && Mathf.Approximately(crate.x, x) && Mathf.Approximately(crate.z, z), "company: the crate stands where it was put");
            await Until(() => !LifeClient.Waiting, "no request under way");
            LifeNet.Instance.Ask(LifeAsk.Build, 0);
            await Until(() => !Housing.UI.BuildMode.Active, "build mode ends");

            // Customers.
            all.Hour = () => 12f;
            Check(all.SetOpen(Mine, c, true).Contains("open"), "company: the shop opens");
            await Until(() => ShopFronts.All[TestShop].open, "the sign turned");
            all.DemandStep(86400f);
            Check(all.Visits.Count == 1, "company: a customer comes");
            await Until(() => ShopVisitors.Count == 1, "a figure");
            await GoTo(b.World(new Vector3(-b.door, 0f, -9f)) + Vector3.up * 0.1f, b.yaw);
            await Until(() => CityDoors.IsOpen(door), "the door opens for the customer");
            await Task.Delay(3500);
            await Picture("company-customer");
            await Until(() => all.Visits.Count == 0, "the customer pays", 30f);
            Check(CompanyWorld.Funds(c) > 0 && all.DayOf(c.id, "x").npc == 0, "company: paid");
            all.SetOpen(Mine, c, false);
            await Until(() => ShopVisitors.Count == 0, "the customers left", 30f);
            all.SetOpen(Mine, c, true);
            await GoTo(b.World(new Vector3(b.door, 0f, 7f)) + Vector3.up * 0.1f, b.yaw + 180f);
            await Picture("company-open");
            await GoTo("harbour", new Vector3(6.4f, 0f, -7.6f), 180f);
            await Open("wholesale");
            await Picture("company-wholesale");
            await GoTo("keys", new Vector3(0f, 0f, -3.4f), 180f);
            await Open("hardware");
            await Picture("company-hardware");
            LifeWindow.Close();
            Check(all.EndRent(Mine, c).Length > 0 && !RentedRooms.Has(b) && !ShopFronts.All.ContainsKey(TestShop), "company: after the rent everything is as before");
        }
    }
}
