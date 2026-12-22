using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>
    /// Petrol pumps and chargers of the town. While it flows nothing is stored: at the end the litres that were really taken are paid by card and go into the
    /// car, in one go. So nobody pays for petrol they did not get, or gets petrol they did not pay, also when the connection or the server is gone.
    /// </summary>
    public sealed partial class CarWorld
    {
        /// <summary>How near somebody has to stand, and how near the car.</summary>
        public const float PumpReach = 4.5f;
        public const float HoseReach = 6f;
        private const float MayMove = 1f;

        public sealed class Filling
        {
            public LifePlayer player;
            public VehicleEntry car;
            public FillingStation station;
            public int post;
            public bool charger;

            /// <summary>Stops here; long.MaxValue for a full tank.</summary>
            public long most;
            public float amount;
            public Vector3 carAt;
        }

        private readonly List<Filling> fillings = new List<Filling>();

        private void AddPumpMenus()
        {
            life.AddMenu("pump", AtPump, PumpPage, PumpAct);
        }

        private static bool PumpOf(string arg, out FillingStation station, out int post)
        {
            station = null;
            string[] parts = arg.Split('.');
            if (parts.Length == 2 && int.TryParse(parts[0], out int id) && int.TryParse(parts[1], out post))
            {
                station = Array.Find(IslandData.Current.stations, s => s.id == id);
                return station != null && post >= 0 && post < station.Posts;
            }
            post = -1;
            return false;
        }

        private string AtPump(LifePlayer player, string arg)
        {
            if (!PumpOf(arg, out FillingStation station, out int post) || Cars() == null)
            {
                return "Not now.";
            }
            Vector3? at = life.Where(player.client);
            return !at.HasValue || Flat(at.Value, station.PostAt(post)) > PumpReach ? (station.IsCharger(post) ? "Stand at the charger." : "Stand at the pump.") : life.Blocked(player.client);
        }

        private float PriceOf(bool charger)
        {
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            return charger ? prices.charge_cents_per_kwh : prices.fuel_cents_per_litre;
        }

        private static string Amount(float amount, bool charger)
        {
            return amount.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (charger ? " kWh" : " L");
        }

        /// <summary>The nearest car that can use this pump. Without one, the nearest car at all, to say why not.</summary>
        private VehicleEntry CarAtPump(Vector3 post, bool charger)
        {
            VehicleEntry best = null;
            float near = float.MaxValue;
            foreach (VehicleEntry car in Cars().Entries)
            {
                float d = Flat(CarAt(car), post);
                bool fits = charger ? ModelOf(car).UsesBattery : ModelOf(car).UsesFuel;
                if (d <= HoseReach && (d + (fits ? 0f : 100f)) < near)
                {
                    near = d + (fits ? 0f : 100f);
                    best = car;
                }
            }
            return best;
        }

        private MenuPage PumpPage(LifePlayer player, string arg)
        {
            PumpOf(arg, out FillingStation station, out int post);
            bool charger = station.IsCharger(post);
            MenuPage page = new MenuPage { title = charger ? "Charger" : "Petrol pump " + (post + 1), text = Money.Format((long)PriceOf(charger)) + (charger ? " per kWh" : " per litre") + ". You pay by card for what you take." };
            Filling mine = fillings.Find(f => f.player == player);
            if (mine != null)
            {
                return page.Line(mine.car.saved.plate + ": " + Amount(mine.amount, mine.charger) + ", " + Money.Format(CostOf(mine)) + " so far.").Button("Stop and pay", "stop");
            }
            VehicleEntry car = CarAtPump(station.PostAt(post), charger);
            if (car == null)
            {
                return page.Line(charger ? "Park the car next to the charger." : "Park the car next to the pump.");
            }
            page.Line("Car: " + About(car));
            if (charger ? !ModelOf(car).UsesBattery : !ModelOf(car).UsesFuel)
            {
                return page.Line(charger ? "This car cannot be charged. It needs petrol." : "This car is electric. Use a charger.");
            }
            float room = VehicleService.Room(car, charger);
            float full = charger ? ModelOf(car).battery_kwh : ModelOf(car).fuel_litres;
            page.Line((charger ? "Battery: " : "Tank: ") + Amount(full - room, charger) + " of " + Amount(full, charger));
            if (room < 0.05f)
            {
                return page.Line("It is full.");
            }
            page.Button((charger ? "Charge it full" : "Fill it up") + "   " + Money.Format(Cost(room, PriceOf(charger))), "take 0");
            foreach (int euros in new[] { 5, 10, 20, 50 })
            {
                if (euros * 100 < Cost(room, PriceOf(charger)))
                {
                    page.Button("For " + Money.Format(euros * 100), "take " + euros * 100);
                }
            }
            return page;
        }

        private string PumpAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "stop")
            {
                life.GoTo(string.Empty);
                return StopFilling(player.client);
            }
            if (!act.StartsWith("take ", StringComparison.Ordinal) || !NumberOf(act.Substring(5), out long most) || !PumpOf(arg, out FillingStation station, out int post))
            {
                return null;
            }
            string no = StartFilling(player, station, post, most == 0 ? long.MaxValue : most);
            if (no == null)
            {
                life.GoTo(string.Empty);
            }
            return no ?? (station.IsCharger(post) ? "Charging. Stay here; walk away to stop." : "Filling up. Stay here; walk away to stop.");
        }

        private static long Cost(float amount, float price)
        {
            return (long)Math.Ceiling(Math.Round(amount * (double)price, 3));
        }

        private long CostOf(Filling f)
        {
            return Cost(f.amount, PriceOf(f.charger));
        }

        public string StartFilling(LifePlayer player, FillingStation station, int post, long most)
        {
            bool charger = station.IsCharger(post);
            VehicleEntry car = CarAtPump(station.PostAt(post), charger);
            if (car == null || (charger ? !ModelOf(car).UsesBattery : !ModelOf(car).UsesFuel))
            {
                return charger ? "There is no car here that can be charged." : "There is no car here that needs petrol.";
            }
            if (fillings.Exists(f => f.player == player || f.car == car || f.station == station && f.post == post))
            {
                return "It is in use.";
            }
            if (car.net != null && car.net.Authority != null && car.net.Authority.State.SpeedKmh > 2f)
            {
                return "The car has to stand still.";
            }
            if (VehicleService.Room(car, charger) < 0.05f)
            {
                return "It is full.";
            }
            if (Wallets.Service.GetBank(life.WalletOf(player.client)) < PriceOf(charger))
            {
                return "Your card was refused: there is not enough on your bank account.";
            }
            fillings.Add(new Filling { player = player, car = car, station = station, post = post, charger = charger, most = most, carAt = CarAt(car) });
            life.Notify(player.owner, LifeView.Task);
            return null;
        }

        private void PumpSecond()
        {
            for (int i = fillings.Count - 1; i >= 0; i--)
            {
                Filling f = fillings[i];
                Vector3? at = life.Where(f.player.client);
                bool stay = at.HasValue && Flat(at.Value, f.station.PostAt(f.post)) <= PumpReach + 1f && life.Blocked(f.player.client) == null && Flat(CarAt(f.car), f.carAt) <= MayMove
                    && Cars()?.FindId(f.car.saved.id) == f.car;
                if (!stay)
                {
                    Settle(f);
                    continue;
                }
                float price = PriceOf(f.charger);
                float room = VehicleService.Room(f.car, f.charger);
                float next = f.amount + (f.charger ? Rules.charger_kwh_per_second : Rules.pump_litres_per_second);
                long money = Math.Min(f.most, Wallets.Service.GetBank(life.WalletOf(f.player.client)));
                float forMoney = price > 0f ? money / price : float.MaxValue;
                float most = Mathf.Min(room, forMoney);
                f.amount = Mathf.Max(0f, Mathf.Min(next, most));
                if (next >= most)
                {
                    Settle(f);
                    continue;
                }
                life.Notify(f.player.owner, LifeView.Task);
            }
        }

        /// <summary>Ends it for somebody who leaves or wants to stop. Null when nothing was flowing.</summary>
        public string StopFilling(ulong client)
        {
            Filling f = fillings.Find(x => x.player.client == client);
            return f != null ? Settle(f) : null;
        }

        /// <summary>Money and petrol at the same moment, for as much as the car can still take and the account can pay.</summary>
        private string Settle(Filling f)
        {
            fillings.Remove(f);
            life.Notify(f.player.owner, LifeView.Task);
            VehicleService cars = Cars();
            if (cars == null || cars.FindId(f.car.saved.id) != f.car)
            {
                return "The car is gone.";
            }
            string account = life.WalletOf(f.player.client);
            float price = PriceOf(f.charger);
            float amount = Mathf.Min(f.amount, VehicleService.Room(f.car, f.charger));
            long money = Math.Min(f.most, Wallets.Service.GetBank(account));
            if (Cost(amount, price) > money)
            {
                amount = money / price;
            }
            if (amount < 0.01f)
            {
                return null;
            }
            long cents = Math.Min(Cost(amount, price), money);
            LifeChange change = new LifeChange();
            CompanyReady(WalletAccounts.Government);
            string what = (f.charger ? "Charging " : "Petrol ") + f.car.saved.plate + ", " + Amount(amount, f.charger);
            if (!Move(account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, cents, what, change))
            {
                return "Your card was refused.";
            }
            life.Companies.BookTown(change, "energy", cents, 0, what);
            StationBooks books = BooksOf(f.station.id);
            books.litres += f.charger ? 0d : amount;
            books.kwh += f.charger ? amount : 0d;
            books.earned += cents;
            change.Write(LifeTables.Stations, f.station.id, books.owner == 0 ? null : (object)books.owner, Math.Round(books.litres, 3), Math.Round(books.kwh, 3), books.earned);
            cars.Fill(f.car, f.charger, amount);
            life.Store(change);
            string answer = (f.charger ? "Charged " : "You took ") + Amount(amount, f.charger) + " for " + Money.Format(cents) + ".";
            life.Tell(f.player.client, answer);
            return null;
        }

        private StationBooks BooksOf(int station)
        {
            if (!stations.TryGetValue(station, out StationBooks books))
            {
                books = new StationBooks();
                stations.Add(station, books);
            }
            return books;
        }

        private void PumpTask(LifePlayer player, TaskView view)
        {
            Filling f = fillings.Find(x => x.player == player);
            if (f != null)
            {
                AddText(view, (f.charger ? "Charging: " : "Filling up: ") + Amount(f.amount, f.charger) + ", " + Money.Format(CostOf(f)) + ". Walk away to stop.");
            }
        }
    }
}
