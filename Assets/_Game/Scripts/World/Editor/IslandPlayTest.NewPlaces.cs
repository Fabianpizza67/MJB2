using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Settings;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>With ISLAND_SPOTS=new in the environment: only the frame time in a filled shop of a company, at a petrol station and at the car dealer, next to the old city.</summary>
    public static partial class IslandPlayTest
    {
        private const int FilledShop = 290;

        private static bool OnlyNewPlaces => Environment.GetEnvironmentVariable("ISLAND_SPOTS") == "new";

        private static async Task MeasureNewPlaces()
        {
            await FillShop();
            FillingStation s = Array.Find(IslandData.Current.stations, x => x.id == 1);
            IslandBuilding dealer = CityPlaces.Named(CityPlaces.Dealer);
            IslandBuilding shop = ShopFloor.Of(FilledShop);
            List<Spot> spots = new List<Spot>
            {
                new Spot { name = "old city spawn", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f },
                new Spot { name = "in a filled shop", place = shop.World(new Vector3(shop.door, 0.2f, -1.2f)), yaw = shop.yaw + 180f },
                new Spot { name = "in front of that shop", place = shop.World(new Vector3(shop.door, 0.2f, 6f)), yaw = shop.yaw + 180f },
                new Spot { name = "petrol station", place = new Vector3(s.x - 9f, 0.3f, s.z + 12f), yaw = 145f },
                new Spot { name = "in the car dealer", place = dealer.World(new Vector3(0f, 0.2f, -1.6f)), yaw = dealer.yaw + 180f },
                new Spot { name = "old city, again", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f }
            };
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.High })
            {
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
                await Go(spots[0].place, spots[0].yaw);
                await WarmUp();
                foreach (Spot spot in spots)
                {
                    await Go(spot.place, spot.yaw);
                    await Task.Delay(1200);
                    await One(preset + " " + spot.name);
                    await Picture(preset + "-" + spot.name.Replace(' ', '-').Replace(",", string.Empty));
                }
            }
        }

        /// <summary>A shop with four shelves full of goods.</summary>
        private static async Task FillShop()
        {
            await Until(() => LifeWorld.Current != null && LifeWorld.Current.Player(Me) != null, "the daily life of the player");
            LifeWorld life = LifeWorld.Current;
            LifePlayer me = life.Player(Me);
            CompanyWorld all = life.Companies;
            Wallets.Service.TryTransfer(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(me.client), MoneyKind.Bank, 500000, "play test");
            all.Found(me, "Meetwinkel", out Company c);
            all.PutIn(me, c, 200000);
            string no = all.Rent(me, c, FilledShop);
            if (no != null)
            {
                Failures.Add("the shop to measure: " + no);
                return;
            }
            IslandBuilding b = ShopFloor.Of(FilledShop);
            life.Place(me.client, b.World(new Vector3(b.door, 0.2f, -2f)), 0f);
            await Task.Delay(1500);
            string[] goods = { "apple", "milk", "sandwich", "cheese", "bread_roll", "water" };
            for (int i = 0; i < 3; i++)
            {
                all.BuyFitting(me, c, FittingKind.Shelf);
            }
            foreach (Fitting f in c.fittings)
            {
                for (int x = -4; f.kind == FittingKind.Shelf && !f.placed && x <= 4; x++)
                {
                    for (int z = 3; !f.placed && z < 9; z++)
                    {
                        all.Place(me.client, f.id, x, -z, 0);
                    }
                }
                if (f.kind == FittingKind.Shelf && f.placed)
                {
                    life.Place(me.client, ShopFloor.World(b, f, 1f), 0f);
                    for (int i = 0; i < goods.Length; i++)
                    {
                        LifeChange change = new LifeChange();
                        life.Items.Give(me.owner, goods[i], 6, change);
                        life.Items.Done(me.owner, change);
                        all.PutGoods(me, c, f, i, goods[i], 6);
                    }
                }
            }
            all.SetOpen(me, c, true);
            Debug.Log("The shop to measure has " + c.fittings.FindAll(f => f.kind == FittingKind.Shelf && f.placed).Count + " shelves.");
        }
    }
}
