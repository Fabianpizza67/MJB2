using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The papers of a bought car. A car without papers is lent by the test lot, or belongs to the town.</summary>
    public sealed class CarPapers
    {
        public long newCents;
        public DateTime bought;
    }

    public sealed class CarAdvert
    {
        public long car;
        public long seller;
        public long cents;
        public DateTime since;
    }

    public sealed class CarSale
    {
        public long id;
        public DateTime at;
        public string kind;
        public string plate;
        public string model;
        public long seller;
        public long buyer;
        public long cents;
        public long fee;
    }

    public sealed class StationBooks
    {
        /// <summary>Nobody yet: the stations are of the town. Kept for stations of players.</summary>
        public long owner;
        public double litres;
        public double kwh;
        public long earned;
    }

    /// <summary>
    /// Server only: the car dealer, used cars, pumps, the garage and the driving school. Cars themselves are in the car service; this knows what they are
    /// worth, who sells what, and who may drive. Money and rows are one stored change, in the same frame as the car. This file: loading, value and books.
    /// </summary>
    public sealed partial class CarWorld
    {
        private const int SalesKept = 200;

        private readonly LifeWorld life;
        private readonly Dictionary<long, CarPapers> papers = new Dictionary<long, CarPapers>();
        private readonly Dictionary<long, CarAdvert> adverts = new Dictionary<long, CarAdvert>();
        private readonly List<CarSale> sales = new List<CarSale>();
        private readonly Dictionary<int, StationBooks> stations = new Dictionary<int, StationBooks>();
        private long nextSale = 1;

        // Replaceable for the self-tests.
        public Func<VehicleService> Cars = () => VehicleService.Exists ? VehicleService.Current : null;
        public Func<VehicleEntry, Vector3> CarAt = VehicleService.PlaceOf;
        /// <summary>What stands in the way of selling a truck or trailer ("there is a load in it"), or null. Set by the haulage part.</summary>
        public Func<long, string> LoadOf = car => null;
        public Func<VehicleEntry, bool> InUse = car => car.net != null && car.net.Seats.Count > 0;

        public CarWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(LifeTables.CarPapers))
            {
                papers[r.Long(0)] = new CarPapers { newCents = r.Long(1), bought = r.Time(2) ?? DateTime.UtcNow };
            }
            foreach (LifeRow r in data.Rows(LifeTables.CarAdverts))
            {
                adverts[r.Long(0)] = new CarAdvert { car = r.Long(0), seller = r.Long(1), cents = r.Long(2), since = r.Time(3) ?? DateTime.UtcNow };
            }
            foreach (LifeRow r in data.Rows(LifeTables.CarSales))
            {
                nextSale = Math.Max(nextSale, r.Long(0) + 1);
                sales.Add(new CarSale
                {
                    id = r.Long(0), at = r.Time(1) ?? DateTime.UtcNow, kind = r.Text(2), plate = r.Text(3), model = r.Text(4), seller = r.Long(5), buyer = r.Long(6), cents = r.Long(7), fee = r.Long(8)
                });
            }
            sales.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (LifeRow r in data.Rows(LifeTables.Stations))
            {
                stations[r.Int(0)] = new StationBooks { owner = r.Long(1), litres = r.Double(2), kwh = r.Double(3), earned = r.Long(4) };
            }
            LoadLicences(data);
            AddDealerMenus();
            AddMarketMenus();
            AddPumpMenus();
            AddGarageMenus();
            AddSchoolMenus();
            Theft = new CarTheft(life, data);
        }

        private CarTradeRules Rules => life.config.cars;

        public void Second()
        {
            PumpSecond();
            TestSecond();
            Theft.Second();
        }

        public void Leave(LifePlayer player)
        {
            StopFilling(player.client);
            exams.Remove(player.owner);
            EndTestOf(player.owner, "You left during the test.");
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            PumpTask(player, view);
            TestTask(player, view);
        }

        private static void AddText(TaskView view, string line)
        {
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + line;
        }

        // ---------------------------------------------------------------- cars and what they are worth

        public bool IsBought(VehicleEntry car)
        {
            return papers.ContainsKey(car.saved.id);
        }

        private static VehicleModelConfig ModelOf(VehicleEntry car)
        {
            return VehicleConfigStore.Current.Model(car.modelIndex);
        }

        /// <summary>A bought car loses value with every real day, and by what a repair would cost. 0 for a car that is not bought.</summary>
        public long ValueOf(VehicleEntry car)
        {
            if (!papers.TryGetValue(car.saved.id, out CarPapers p))
            {
                return 0;
            }
            double days = Math.Max(0d, (life.Now() - p.bought).TotalDays);
            double part = Math.Max(Rules.least_value_percent, 100d - days * Rules.value_loss_percent_per_day) / 100d;
            long whole = (long)Math.Floor(p.newCents * part);
            long repair = Cars()?.RepairCost(car) ?? 0;
            return Math.Max(whole / 10, whole - repair);
        }

        /// <summary>The bought cars of somebody.</summary>
        public List<VehicleEntry> BoughtBy(long owner)
        {
            List<VehicleEntry> mine = new List<VehicleEntry>();
            VehicleService cars = Cars();
            if (cars != null)
            {
                foreach (VehicleEntry car in cars.Entries)
                {
                    if (car.saved.ownerAccountId == owner && IsBought(car))
                    {
                        mine.Add(car);
                    }
                }
            }
            return mine;
        }

        /// <summary>A car that does not exist any more has no papers and no advert.</summary>
        public void CarGone(long car)
        {
            Theft.CarGone(car);
            life.Companies.CarGone(car);
            LifeChange change = new LifeChange();
            if (papers.Remove(car))
            {
                change.Delete(LifeTables.CarPapers, car);
            }
            if (adverts.Remove(car))
            {
                change.Delete(LifeTables.CarAdverts, car);
            }
            life.Store(change);
        }

        // ---------------------------------------------------------------- money and books

        private static bool Move(string from, MoneyKind fromKind, string to, MoneyKind toKind, long cents, string reason, LifeChange change)
        {
            return CompanyWorld.Move(from, fromKind, to, toKind, cents, reason, change);
        }

        /// <summary>Somebody pays the town. Null when paid.</summary>
        internal string PayTown(LifePlayer player, long cents, string kind, string reason, LifeChange change)
        {
            string no = life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.Government, reason, change, out _);
            if (no == null)
            {
                life.Companies.BookTown(change, kind, cents, 0, reason);
            }
            return no;
        }

        private void Book(LifeChange change, string kind, VehicleEntry car, long seller, long buyer, long cents, long fee)
        {
            CarSale s = new CarSale
            {
                id = nextSale++, at = life.Now(), kind = kind, plate = car.saved.plate, model = car.saved.model, seller = seller, buyer = buyer, cents = cents, fee = fee
            };
            sales.Add(s);
            if (sales.Count > SalesKept)
            {
                sales.RemoveAt(0);
            }
            change.Write(LifeTables.CarSales, s.id, s.at, s.kind, s.plate, s.model, s.seller, s.buyer, s.cents, s.fee);
        }

        private static bool NumberOf(string text, out long number)
        {
            return long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out number);
        }

        private static string PayWith(LifePlayer player)
        {
            return "Pay with: " + (player.payCash ? "cash" : "bank card");
        }

        /// <summary>The place in front of a building with this name.</summary>
        private static Vector3 Front(string building)
        {
            IslandBuilding b = CityPlaces.Named(building);
            return b != null ? b.World(new Vector3(b.door, 0f, 3f)) : Vector3.zero;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }
    }
}
