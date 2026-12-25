using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Freight;
using CityGame.Freight.Scene;
using CityGame.Life.Scene;
using CityGame.Life.UI;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A restaurant kitchen with a guest at the table, a stall on the market, and crates in the arms, on the ground and in the vehicles of a company.</summary>
    public static partial class LifePlayTest
    {
        private static Company NewCompany(string name, string type)
        {
            Life.Companies.Found(Mine, name, out Company c, type);
            Check(c != null, "a company: " + name);
            Life.Admin("Test", "givecompany", new List<string> { c.id.ToString(), "20000" });
            return c;
        }

        private static Vector3 At(Company c, Fitting f, float ahead)
        {
            return ShopFloor.World(ShopFloor.Of(c.premises.building), f, ahead) + Vector3.up * 0.1f;
        }

        /// <summary>The player stands before a fitting and looks at it.</summary>
        private static Task GoTo(Company c, Fitting f, float ahead)
        {
            return GoTo(At(c, f, ahead), ShopFloor.Of(c.premises.building).yaw + f.turn + 180f);
        }

        private static async Task Act(string act)
        {
            await Until(() => !LifeClient.Waiting, "no request under way");
            int serial = LifeWindow.Page.serial;
            LifeNet.Instance.Choose(false, LifeWindow.Page, act, string.Empty);
            await Until(() => LifeWindow.Page == null || LifeWindow.Page.serial != serial, "the answer to " + act);
        }

        private static async Task Kitchen()
        {
            CompanyWorld all = Life.Companies;
            Life.config.company.most_per_player = 0;
            DayNightCycle.Instance.ServerSetHours(12f);
            Company c = NewCompany("Eethuis Zon", "restaurant");
            Check(all.Rent(Mine, c, TestShop) == null, "kitchen: a building");
            IslandBuilding b = ShopFloor.Of(TestShop);
            await GoTo(b.World(new Vector3(b.door, 0f, -1.4f)) + Vector3.up * 0.1f, b.yaw + 180f);
            foreach (FittingKind kind in new[] { FittingKind.Worktop, FittingKind.Oven, FittingKind.Stove, FittingKind.Fridge, FittingKind.Table, FittingKind.Table })
            {
                all.BuyFitting(Mine, c, kind);
                Fitting f = c.fittings.FindLast(o => o.kind == kind);
                float x = kind == FittingKind.Table ? -1f : 2.5f;
                float z = kind == FittingKind.Table ? -4f : -9f;
                Check(ShopFloor.Find(b, c.fittings, kind, ref x, ref z, 0) && all.Place(Me, f.id, x, z, 0) == null, "kitchen: a place for a " + kind);
            }
            await Task.Delay(900);
            await Picture("kitchen-room");

            // One bread, as the cook sees it.
            Give("flour", 4);
            Give("butter", 4);
            Fitting worktop = c.fittings.Find(f => f.kind == FittingKind.Worktop);
            await GoTo(c, worktop, 1f);
            await Open("station:" + c.id + "." + worktop.id);
            await Picture("kitchen-worktop");
            await Act("make bread");
            await Act("go");
            await Task.Delay((int)(Life.config.kitchen.mix_seconds * 1000f) - 350);
            await Picture("kitchen-bar");
            await Act("stop " + all.JobOf(Me).bar);
            Check(all.JobOf(Me) != null && all.JobOf(Me).step == 1, "kitchen: the dough is mixed: " + LifeWindow.Page?.answer);
            await Act("drop");
            LifeWindow.Close();

            // A guest walks in, gets a plate, eats and leaves.
            Fitting shelf = c.fittings.Find(f => f.kind == FittingKind.Shelf && f.placed);
            Fitting table = c.fittings.Find(f => f.kind == FittingKind.Table && f.placed);
            Give("tomato_soup", 5);
            all.PutGoods(Mine, c, shelf, 0, "tomato_soup", 5);
            all.Hour = () => 12f;
            all.Watched = at => false;
            all.SetOpen(Mine, c, true);
            GuestOrder g = all.GuestComes(c, table);
            Check(g != null, "kitchen: a guest");
            await Until(() => ShopPeople.SitterCount == 1, "a figure for the guest");
            await GoTo(c, table, 2.2f);
            await Picture("kitchen-guest-comes");
            await Until(() => ShopPeople.Sits(table.id), "the guest sits down", 25f);
            await Task.Delay(1200);
            await Picture("kitchen-guest-sits");
            Fitting till = c.fittings.Find(f => f.kind == FittingKind.Register && f.placed);
            await GoTo(c, till, 1f);
            await Open("till:" + c.id + "." + till.id);
            await Picture("kitchen-till");
            await Act("guest " + g.id);
            LifeWindow.Close();
            Check(all.PlateOf(Me) == "tomato_soup", "kitchen: the plate in the hands");
            await GoTo(c, table, 1.7f);
            await Picture("kitchen-plate");
            await Open("table:" + c.id + "." + table.id);
            await Act("serve");
            LifeWindow.Close();
            Check(table.served && all.Guests.Count == 0, "kitchen: served and paid");
            all.HireWorkers(Mine, c, true);
            await Task.Delay(1200);
            await GoTo(b.World(new Vector3(b.door, 0f, -1.4f)) + Vector3.up * 0.1f, b.yaw + 180f);
            await Picture("kitchen-served");
            await GoTo(c, table, 1.7f);
            await Picture("kitchen-eats");
            await Until(() => ShopPeople.WorkerCount == 1, "a town worker behind the register");
            await GoTo(c, till, 2.4f);
            await Picture("kitchen-worker");
            await Until(() => ShopPeople.SitterCount == 0, "the guest leaves", 45f);
            all.SetOpen(Mine, c, false);
            await Until(() => ShopPeople.WorkerCount == 0, "the worker goes home");
            all.GiveUp(c, "play test");
        }

        private static async Task Market()
        {
            CompanyWorld all = Life.Companies;
            Life.config.company.most_per_player = 0;
            Company c = NewCompany("Kraam Zon", "shop");
            c.colour = 4;
            c.icon = 4;
            all.Hour = () => 12f;
            DayNightCycle.Instance.ServerSetHours(12f);
            await GoTo(new Vector3(603f, 0.4f, -128f), 210f);
            await Task.Delay(800);
            await Picture("market-square");
            await GoTo(MarketPlan.Front(1, 1.2f) + Vector3.up * 0.1f, MarketPlan.Yaw(1) + 180f);
            await Open("stall:1");
            await Picture("market-rent");
            await Choose("Rent it for " + c.name);
            Check(all.Stall(1)?.company == c, "market: a stall: " + LifeWindow.Page?.answer);
            MarketStall s = all.Stall(1);
            string[] goods = { "apple", "pear", "bread", "cheese", "egg", "milk", "carrot", "apple_pie" };
            for (int i = 0; i < goods.Length; i++)
            {
                Give(goods[i], 4 + i);
                all.PutGoods(Mine, c, s.table, i, goods[i], 20);
            }
            await Open("stall:1");
            await Picture("market-window");
            LifeWindow.Close();
            await Until(() => MarketScene.LookOf(1).rented && MarketScene.LookOf(1).amounts[0] > 0, "everybody sees the goods");
            await Task.Delay(700);
            await GoTo(MarketPlan.Front(1, 1.6f, 0.4f) + Vector3.up * 0.1f, MarketPlan.Yaw(1) + 190f);
            await Picture("market-stall");

            // Town people walk up while the player stands behind it.
            await GoTo(MarketPlan.Front(1, -0.95f, -0.3f) + Vector3.up * 0.1f, MarketPlan.Yaw(1));
            await Picture("market-behind");
            all.Watched = at => true;
            all.DemandStep(86400f);
            Check(all.Visits.Count == 1, "market: a customer");
            await Until(() => MarketScene.GuestCount == 1, "a figure for the customer");
            Vector3 front = MarketPlan.Front(1, 0.6f);
            await Until(() => System.Array.Exists(Object.FindObjectsByType<TownPerson>(FindObjectsSortMode.None), p => (p.transform.position - front).sqrMagnitude < 1f), "the customer walks up to the stall", 40f);
            await Task.Delay(600);
            await Picture("market-customer");
            all.Watched = at => false;
            await Until(() => all.Visits.Count == 0, "the customer pays", 30f);
            all.HireWorkers(Mine, c, true);
            await GoTo(MarketPlan.Front(1, 3.2f, 0.8f) + Vector3.up * 0.1f, MarketPlan.Yaw(1) + 185f);
            await Until(() => MarketScene.LookOf(1).helped, "a town worker at the stall");
            await Task.Delay(1500);
            await Picture("market-worker");
            await GoTo(MarketPlan.Front(1, 1.2f) + Vector3.up * 0.1f, MarketPlan.Yaw(1) + 180f);
            await Open("stall:1");
            await Choose("Give the stall back");
            await Until(() => all.Stall(1) == null && !MarketScene.LookOf(1).rented, "the stall is free again");
        }

        private static async Task Crates()
        {
            CompanyWorld all = Life.Companies;
            FreightWorld freight = Life.Freight;
            Life.config.company.most_per_player = 0;
            Company c = NewCompany("Vervoer Zon", "delivery");
            Check(all.Rent(Mine, c, TestShop) == null, "crates: a building");
            DayNightCycle.Instance.ServerSetHours(12f);
            IslandBuilding b = ShopFloor.Of(TestShop);
            await GoTo(b.World(new Vector3(b.door, 0f, -1.4f)) + Vector3.up * 0.1f, b.yaw + 180f);
            all.BuyFitting(Mine, c, FittingKind.Crate);
            Fitting crate = c.fittings.Find(f => f.kind == FittingKind.Crate);
            float x = 0f;
            float z = -4f;
            Check(ShopFloor.Find(b, c.fittings, FittingKind.Crate, ref x, ref z, 0) && all.Place(Me, crate.id, x, z, 0) == null, "crates: a place for the storage crate");
            LifeChange change = new LifeChange();
            all.PutInCrates(change, c, "flour", 80, 0);
            Life.Store(change);
            await GoTo(c, crate, 1.2f);
            await Open("freight");
            await Picture("crates-page");
            await Act("pack");
            await Picture("crates-pack");
            LifeWindow.Close();
            freight.Pack(Mine, new PremisesStore(all, c), "flour", 40);
            Check(freight.CarriedBy(Mine.owner) != null, "crates: one in the arms");
            await Task.Delay(500);
            await Picture("crates-carry");
            freight.PutDown(Mine);
            await Until(() => CrateScene.Count == 1, "a crate on the ground");
            foreach (Crate own in freight.Crates)
            {
                // From the side: nearer than this, the camera looks over it, and towards the door there is a wall in between.
                await GoTo(own.at + Quaternion.Euler(0f, b.yaw, 0f) * new Vector3(-2.6f, 0.1f, 0.3f), b.yaw + 90f);
                break;
            }
            await Task.Delay(300);
            await Picture("crates-ground");

            // The three work vehicles, with a crate in the van.
            Life.Admin("play test", "givelicence", new List<string> { Life.Person(Mine.owner).username });
            foreach (string model in new[] { "lindro_vrachter", "astrel_kolos", "akkra_tractor" })
            {
                WorkVehiclePrice price = System.Array.Find(Life.config.company.vehicles, v => v.model == model);
                string answer = all.TakeVehicle(Mine, c, model, true, price.rent_cents, out VehicleEntry car);
                Check(car != null, "crates: a " + model + ": " + answer);
                if (car == null)
                {
                    continue;
                }
                await Until(() => car.net != null, "the " + model + " on the street");
                Transform t = car.net.transform;
                float half = VehicleConfigStore.Current.Model(car.modelIndex).length * 0.5f;
                await GoTo(t.position + t.forward * (half + 3f) + t.right * 3.4f + Vector3.up * 0.2f, t.eulerAngles.y + 222f);
                await Task.Delay(900);
                await Picture("crates-" + model);
                await GoTo(t.position - t.forward * (half + 0.9f) + Vector3.up * 0.2f, t.eulerAngles.y);
                if (model == "lindro_vrachter")
                {
                    foreach (Crate own in freight.Crates)
                    {
                        if (own.place == CratePlace.Ground)
                        {
                            Life.Place(Me, own.at, 0f);
                            await Task.Delay(300);
                            freight.PickUp(Mine, own.id);
                            break;
                        }
                    }
                    await GoTo(t.position - t.forward * (half + 0.9f) + Vector3.up * 0.2f, t.eulerAngles.y);
                    await Open("freight");
                    await Picture("crates-van-back");
                    await Act("load");
                    Check(freight.InVehicle(car.saved.id) == 1, "crates: in the van: " + LifeWindow.Page?.answer);
                    LifeWindow.Close();
                }
                await Picture("crates-back-" + model);
                await GoTo(t.TransformPoint(car.net.Layout.exit[0]) + Vector3.up * 0.2f, t.eulerAngles.y + 90f);
                string into = VehicleService.Current.TryEnter(car.net, Me, 1);
                await Until(() => VehicleService.Current.SeatOf(Me, out _) == 0, "behind the wheel of the " + model + ": " + into);
                await Task.Delay(1800);
                await Picture("crates-inside-" + model);
                VehicleService.Current.TryExit(car.net, Me, true);
                await Until(() => VehicleService.Current.SeatOf(Me, out _) < 0, "out of the " + model);
            }
        }
    }
}
