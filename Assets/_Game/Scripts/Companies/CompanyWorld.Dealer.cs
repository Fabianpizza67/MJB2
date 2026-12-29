using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A car that a dealer company has. The car itself belongs to nobody; this row says which company has it, and how it is shown.</summary>
    public sealed class DealerCar
    {
        public long car;
        public long company;

        /// <summary>What a customer pays, 0 = not decided yet.</summary>
        public long price;

        /// <summary>What the company paid for it.</summary>
        public long cost;
        public bool testDrive;
        public bool shown;

        /// <summary>Bought from somebody, not new from the harbour.</summary>
        public bool used;

        /// <summary>Its own place outside the building.</summary>
        public Vector3 at;
        public float yaw;
        public DateTime since;

        /// <summary>Somebody of the company moved it: where they leave it is its new place.</summary>
        public bool moved;
    }

    /// <summary>A new car on its way from the harbour.</summary>
    public sealed class DealerOrder
    {
        public long id;
        public long company;
        public string model;
        public int paint;
        public long paid;
        public DateTime due;
    }

    /// <summary>
    /// Car dealers of players: new cars come from the harbour, used ones from people, and all of them stand outside the building where the dealer puts them.
    /// This file: which cars there are, ordering, places, and what happens to them when a company stops. A car always has one owner: a person, or the row here.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private readonly Dictionary<long, DealerCar> dealerCars = new Dictionary<long, DealerCar>();
        private readonly Dictionary<long, DealerOrder> dealerOrders = new Dictionary<long, DealerOrder>();
        private readonly List<DealerOrder> arriving = new List<DealerOrder>();
        private long nextDealerOrder = 1;
        private float dealerIn;

        /// <summary>Which way somebody looks. Replaceable for the self-tests.</summary>
        public Func<ulong, float> LooksTo = client => CityGame.Network.ServerChecks.TryGetPlayer(client, out Unity.Netcode.NetworkObject o) ? o.transform.eulerAngles.y : 0f;

        private DealerRules Dealing => life.config.dealers;

        private void AddDealer(LifeData data)
        {
            foreach (LifeRow r in data.Rows(RoadTables.DealerCars))
            {
                dealerCars[r.Long(0)] = new DealerCar
                {
                    car = r.Long(0), company = r.Long(1), price = r.Long(2), cost = r.Long(3), testDrive = r.Bool(4), shown = r.Bool(5), used = r.Bool(6), at = new Vector3(r.Float(7), r.Float(8), r.Float(9)), yaw = r.Float(10),
                    since = r.Time(11) ?? DateTime.UtcNow
                };
            }
            foreach (LifeRow r in data.Rows(RoadTables.DealerOrders))
            {
                nextDealerOrder = Math.Max(nextDealerOrder, r.Long(0) + 1);
                dealerOrders[r.Long(0)] = new DealerOrder { id = r.Long(0), company = r.Long(1), model = r.Text(2), paint = r.Int(3), paid = r.Long(4), due = r.Time(5) ?? DateTime.UtcNow };
            }
            LoadTestDrives(data);
            AddDealerMenus();
        }

        private static void Write(LifeChange change, DealerCar d)
        {
            change.Write(RoadTables.DealerCars, d.car, d.company, d.price, d.cost, d.testDrive, d.shown, d.used, d.at.x, d.at.y, d.at.z, d.yaw, d.since);
        }

        private void Keep(DealerCar d)
        {
            LifeChange change = new LifeChange();
            Write(change, d);
            life.Store(change);
        }

        // ---------------------------------------------------------------- asked by others

        public DealerCar DealerCarOf(long car)
        {
            return dealerCars.TryGetValue(car, out DealerCar d) ? d : null;
        }

        public List<DealerCar> StockOf(Company c)
        {
            List<DealerCar> list = new List<DealerCar>();
            foreach (DealerCar d in dealerCars.Values)
            {
                if (d.company == c.id)
                {
                    list.Add(d);
                }
            }
            list.Sort((a, b) => a.car.CompareTo(b.car));
            return list;
        }

        public List<DealerOrder> OrdersOf(Company c)
        {
            List<DealerOrder> list = new List<DealerOrder>();
            foreach (DealerOrder o in dealerOrders.Values)
            {
                if (o.company == c.id)
                {
                    list.Add(o);
                }
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list;
        }

        /// <summary>For the car service: the people who sell have the key of the cars of a dealer, and whoever makes a test drive now. Null for other cars.</summary>
        private bool? DealerKey(long person, VehicleEntry car)
        {
            DealerCar d = DealerCarOf(car.saved.id);
            Company c = d != null ? Find(d.company) : null;
            return c == null ? (bool?)null : person != 0 && (testDrives.TryGetValue(d.car, out TestDrive t) ? t.driver == person : c.May(person, Rights.SellCars));
        }

        private int CarsAndOrders(Company c)
        {
            return StockOf(c).Count + OrdersOf(c).Count;
        }

        // ---------------------------------------------------------------- new cars from the harbour

        /// <summary>What the harbour asks for a new car, or 0 when it does not have it.</summary>
        public long OrderPrice(string model)
        {
            // Trucks and trailers do not fit in a showroom: only the dealer of the town has them.
            int index = VehicleConfigStore.Current.ModelIndex(model);
            return index >= 0 && VehicleConfigStore.Current.Model(index).IsBig ? 0 : CompanyRules.Part(life.config.cars.PriceOf(model), Dealing.order_percent);
        }

        public string OrderCar(LifePlayer player, Company c, string model, int paint, long seen)
        {
            int index = VehicleConfigStore.Current.ModelIndex(model);
            long price = index >= 0 ? OrderPrice(model) : 0;
            string no = !c.Can(Ability.SellsCars) || !c.May(player.owner, Rights.SellCars) ? "You cannot order cars here." : c.closed ? ClosedText(c) : c.frozen ? "The town froze this company."
                : c.premises == null ? "Rent a building first: that is where the cars are brought." : price <= 0 || paint < 0 || paint >= VehiclePaints.Count ? "The harbour does not have that car."
                : price != seen ? "The price has changed. Have another look." : CarsAndOrders(c) >= Dealing.most_cars ? "A company can have " + Dealing.most_cars + " cars, with the ones that are on their way." : null;
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            string name = VehicleConfigStore.Current.Model(index).FullName;
            if (Funds(c) < price || !Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, price, "Harbour: " + name, change))
            {
                return NotEnough(c, price);
            }
            DealerOrder o = new DealerOrder { id = nextDealerOrder++, company = c.id, model = model, paint = paint, paid = price, due = life.Now().AddMinutes(Dealing.order_minutes) };
            dealerOrders[o.id] = o;
            change.Write(RoadTables.DealerOrders, o.id, o.company, o.model, o.paint, o.paid, o.due);
            Book(change, c, "cars", -price, 0, player.owner, "Ordered: " + name + ", " + VehiclePaints.Name(paint).ToLowerInvariant());
            life.Store(change);
            life.Notify(c.owner, LifeView.Phone);
            return "Ordered. It is brought to " + ShopFloor.Address(c.premises.building) + " in about " + Mathf.CeilToInt(Dealing.order_minutes) + " minutes.";
        }

        /// <summary>The car from the harbour is there: the car, its papers and the row of the company are stored together, and the order is gone.</summary>
        private bool Arrive(DealerOrder o)
        {
            Company c = Find(o.company);
            int index = VehicleConfigStore.Current.ModelIndex(o.model);
            if (c == null || c.closed || index < 0)
            {
                return BackFromHarbour(o);
            }
            if (c.premises == null || CarService == null || !PlaceNear(ShopFloor.Of(c.premises.building), Dealing.reach_metres, null, out Vector3 at, out float yaw))
            {
                o.due = life.Now().AddSeconds(30d);
                return false;
            }
            VehicleEntry car = CarService.Create(0, string.Empty, index, o.paint, at, yaw, true);
            DealerCar d = new DealerCar { car = car.saved.id, company = c.id, cost = o.paid, at = at, yaw = yaw, since = life.Now() };
            dealerCars[d.car] = d;
            dealerOrders.Remove(o.id);
            LifeChange change = new LifeChange();
            change.Delete(RoadTables.DealerOrders, o.id);
            Write(change, d);
            life.Cars.NewPapers(car, change);
            life.Store(change);
            life.TellOwner(c.owner, c.name + ": the " + About(car) + " from the harbour is there. Give it a price and a good place.");
            life.Notify(c.owner, LifeView.Phone);
            return true;
        }

        /// <summary>A car that never came is paid back.</summary>
        private bool BackFromHarbour(DealerOrder o)
        {
            LifeChange change = new LifeChange();
            Company c = Find(o.company);
            if (c != null)
            {
                Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, o.paid, "Harbour: car paid back", change);
                Book(change, c, "cars", o.paid, 0, 0, "Order cancelled: " + o.model);
            }
            dealerOrders.Remove(o.id);
            change.Delete(RoadTables.DealerOrders, o.id);
            life.Store(change);
            return true;
        }

        // ---------------------------------------------------------------- places

        /// <summary>Why a car cannot stand here, or null.</summary>
        public string WhyNotThere(Company c, VehicleEntry car, Vector3 at, float yaw)
        {
            IslandBuilding b = c.premises != null ? ShopFloor.Of(c.premises.building) : null;
            if (b == null)
            {
                return "Rent a building first.";
            }
            if (ShopFloor.Away(b, at) > Dealing.reach_metres)
            {
                return "That is too far from " + ShopFloor.Address(c.premises.building) + ".";
            }
            if (World.Coast.SafeSpots.InWater(at) || World.Coast.SafeSpots.Buried(at + Vector3.up * 0.05f, yaw))
            {
                return "There is no room for a car there.";
            }
            if (life.Town != null && life.Town.OnRoad(at))
            {
                return "Not on the road: other people have to drive there.";
            }
            foreach (VehicleEntry other in CarService.Entries)
            {
                if (other != car && !life.Cars.Theft.IsAway(other.saved.id) && Touch(at, yaw, life.Cars.CarAt(other), YawOf(other)))
                {
                    return "It would stand against another car.";
                }
            }
            return null;
        }

        /// <summary>Two parked cars of about two by four and a half metres overlap.</summary>
        internal static bool Touch(Vector3 a, float yawA, Vector3 b, float yawB)
        {
            Vector2 between = new Vector2(b.x - a.x, b.z - a.z);
            if (between.sqrMagnitude > 25f || Mathf.Abs(a.y - b.y) > 2.5f)
            {
                return false;
            }
            for (int i = 0; i < 4; i++)
            {
                float yaw = (i < 2 ? yawA : yawB) * Mathf.Deg2Rad;
                Vector2 axis = i % 2 == 0 ? new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) : new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
                if (Mathf.Abs(Vector2.Dot(between, axis)) > Half(yawA, axis) + Half(yawB, axis))
                {
                    return false;
                }
            }
            return true;
        }

        private static float Half(float yaw, Vector2 axis)
        {
            float r = yaw * Mathf.Deg2Rad;
            return 2.2f * Mathf.Abs(Mathf.Sin(r) * axis.x + Mathf.Cos(r) * axis.y) + 0.95f * Mathf.Abs(Mathf.Cos(r) * axis.x - Mathf.Sin(r) * axis.y);
        }

        /// <summary>Puts a car of the dealer exactly there.</summary>
        public string PlaceCar(Company c, DealerCar d, Vector3 at, float yaw)
        {
            VehicleEntry car = CarService?.FindId(d.car);
            string no = car == null ? "The car is gone." : life.Cars.InUse(car) || testDrives.ContainsKey(d.car) ? "Somebody is using it now." : WhyNotThere(c, car, at, yaw);
            if (no != null)
            {
                return no;
            }
            d.at = at;
            d.yaw = Mathf.Repeat(yaw, 360f);
            d.moved = false;
            CarService.BringTo(car, at + Vector3.up * 0.05f, d.yaw);
            Keep(d);
            return null;
        }

        // ---------------------------------------------------------------- every second

        private void DealerSecond()
        {
            TestDriveSecond();
            dealerIn -= 1f;
            if (dealerIn > 0f || CarService == null)
            {
                return;
            }
            dealerIn = 2f;
            DateTime now = life.Now();
            arriving.Clear();
            foreach (DealerOrder o in dealerOrders.Values)
            {
                if (o.due <= now)
                {
                    arriving.Add(o);
                }
            }
            for (int i = 0; i < arriving.Count; i++)
            {
                Arrive(arriving[i]);
            }
            foreach (DealerCar d in dealerCars.Values)
            {
                WatchCar(d);
            }
            TidyOffers(now);
        }

        /// <summary>A car that was pushed goes back to its place; one that somebody of the company moved stays where they left it, when that is near enough.</summary>
        private void WatchCar(DealerCar d)
        {
            VehicleEntry car = CarService.FindId(d.car);
            if (car == null || testDrives.ContainsKey(d.car) || life.Cars.Theft.IsAway(d.car) || life.Cars.Theft.IsTaken(d.car))
            {
                return;
            }
            if (life.Cars.InUse(car))
            {
                d.moved = true;
                return;
            }
            Vector3 at = life.Cars.CarAt(car);
            if (new Vector2(at.x - d.at.x, at.z - d.at.z).sqrMagnitude < 0.6f * 0.6f && Mathf.Abs(Mathf.DeltaAngle(YawOf(car), d.yaw)) < 8f)
            {
                d.moved = false;
                return;
            }
            Company c = Find(d.company);
            if (d.moved && c != null && c.premises != null && ShopFloor.Away(ShopFloor.Of(c.premises.building), at) <= Dealing.reach_metres)
            {
                d.moved = false;
                d.at = at;
                d.yaw = YawOf(car);
                Keep(d);
            }
            else if (!d.moved && d.shown)
            {
                CarService.BringTo(car, d.at + Vector3.up * 0.05f, d.yaw);
            }
        }

        // ---------------------------------------------------------------- the end

        /// <summary>The car does not exist any more.</summary>
        private void DealerCarGone(long car)
        {
            EndTestDrive(car, "the car is gone", false);
            offers.Remove(car);
            if (dealerCars.Remove(car))
            {
                LifeChange change = new LifeChange();
                change.Delete(RoadTables.DealerCars, car);
                life.Store(change);
            }
        }

        /// <summary>What the harbour gives for a car of a company that stops: a part of its worth, and never more than was paid.</summary>
        public long StopPrice(DealerCar d)
        {
            VehicleEntry car = CarService?.FindId(d.car);
            return car == null ? 0 : Math.Min(d.cost, CompanyRules.Part(Math.Min(life.Cars.ValueOf(car), Math.Max(life.config.cars.PriceOf(car.saved.model), life.config.cars.UsedPriceOf(car.saved.model))), Dealing.stop_percent));
        }

        /// <summary>A company that stops: orders are paid back, and the harbour takes the cars for a low price.</summary>
        private void EndDealer(Company c)
        {
            List<DealerOrder> open = OrdersOf(c);
            for (int i = 0; i < open.Count; i++)
            {
                BackFromHarbour(open[i]);
            }
            List<DealerCar> stock = StockOf(c);
            for (int i = 0; i < stock.Count; i++)
            {
                DealerCar d = stock[i];
                EndTestDrive(d.car, "the company has stopped", false);
                VehicleEntry car = CarService?.FindId(d.car);
                long cents = StopPrice(d);
                LifeChange change = new LifeChange();
                if (cents > 0 && Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, cents, "Harbour: car back", change))
                {
                    Book(change, c, "cars", cents, 0, 0, "The harbour took " + About(car));
                }
                dealerCars.Remove(d.car);
                change.Delete(RoadTables.DealerCars, d.car);
                life.Store(change);
                if (car != null)
                {
                    CarService.Remove(car);
                }
            }
            TidyOffersOf(c);
        }
    }
}
