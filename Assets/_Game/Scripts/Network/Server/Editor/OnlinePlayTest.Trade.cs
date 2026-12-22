using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.CarTrade;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Net;
using CityGame.Server;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>What a real client program sees of a shop of a company and of a driving test: that is made on every computer from what the server tells.</summary>
    public static partial class OnlinePlayTest
    {
        private static async Task TradePlayThrough(ServerConfig settings, IGameStore store)
        {
            const int building = 290;
            string name = "Tr_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string log = Path.GetFullPath("Logs/online-trade.log");
            ServerHost host = await StartServer(settings, store);
            Process client = StartClient("register " + name + " password1;login " + name + " password1;untilshop " + building + ";page carmarket;untilexaminer;untillicence;wait 2;quit", log);
            try
            {
                LifeWorld life = LifeWorld.Current;
                await Until(() => Entry(host, name) != null && Entry(host, name).inWorld && life.Player(host.Sessions.FindName(name).clientId) != null, "client in the world");
                LifePlayer me = life.Player(host.Sessions.FindName(name).clientId);
                Wallets.Service.TryTransfer(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(me.client), MoneyKind.Bank, 500000, "play test");
                string no = life.Companies.Found(me, "Online Shop", out Company c);
                Check(no == null, "trade: a company: " + no);
                life.Companies.PutIn(me, c, 100000);
                no = life.Companies.Rent(me, c, building);
                Check(no == null, "trade: a shop: " + no);
                life.Companies.SetHours(me, c, "0-24");
                IslandBuilding b = ShopFloor.Of(building);
                Put(host, name, b.World(new Vector3(b.door, 0.2f, -2f)), 180f);
                await Task.Delay(500);
                no = life.Companies.SetOpen(me, c, true);
                Check(life.Companies.IsOpen(c), "trade: open: " + no);

                // Bought, and still there with its papers in the store.
                string bought = life.Cars.BuyNew(me, "zeppa_uno", 3, life.config.cars.PriceOf("zeppa_uno"), out VehicleEntry car);
                Check(car != null && car.net != null && car.net.IsSpawned && life.Cars.IsBought(car), "trade: a car from the dealer: " + bought);
                LifeChange change = new LifeChange();
                life.Cars.TakeCourse(me);
                life.Cars.StartTheory(me);
                TheoryExam exam = life.Cars.ExamOf(me.owner);
                for (int i = 0; i < exam.Count; i++)
                {
                    life.Cars.AnswerTheory(me, i, exam.RightAnswer);
                }
                await Until(() => Seen(log).Contains("page carmarket"), "the client saw the shop and the used cars", 40f);
                string test = life.Cars.StartTest(me);
                Check(life.Cars.Tests.Count == 1, "trade: a driving test: " + test);
                Put(host, name, VehicleService.PlaceOf(life.Cars.Tests[0].car) + new Vector3(3f, 0.2f, 0f), 270f);
                await Until(() => Seen(log).Contains("untilexaminer"), "the client looked at the school car", 40f);
                life.Cars.GiveLicence(me.owner, change);
                life.Store(change);
                await Exited(client);
                client = null;
                string seen = Seen(log);
                Check(seen.Contains("untilshop Online Shop open True fittings 2"), "client: the board and the fittings of the shop");
                Check(seen.Contains("page carmarket: Used cars"), "client: a page of the used cars");
                Check(seen.Contains("untilexaminer True"), "client: an examiner is in the school car");
                Check(seen.Contains("untillicence True"), "client: the licence is on the card");
                await Until(() => life.Cars.Tests.Count == 0, "the test ends when the client leaves", 40f);

                // The next server reads everything back.
                long id = car.saved.id;
                long owner = me.owner;
                await StopServer(host);
                host = await StartServer(settings, store);
                life = LifeWorld.Current;
                await Until(() => VehicleService.Exists && VehicleService.Current.FindId(id) != null, "the cars after a restart");
                Check(life.Cars.HasLicence(owner) && life.Cars.IsBought(VehicleService.Current.FindId(id)) && life.Companies.At(building) != null, "restart: licence, papers and shop are still there");
            }
            finally
            {
                Stop(client);
            }
            await StopServer(host);
        }

        private static string Seen(string log)
        {
            if (!File.Exists(log))
            {
                return string.Empty;
            }
            using (FileStream file = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(file))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
