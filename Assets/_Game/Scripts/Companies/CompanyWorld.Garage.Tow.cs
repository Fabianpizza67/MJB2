using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A car that has to be brought to a garage.</summary>
    public sealed class CarTow
    {
        public long id;

        /// <summary>The garage that fetches it with its own truck, 0 = the tow service of the town.</summary>
        public long by;

        /// <summary>The garage it goes to, 0 = that of the town.</summary>
        public long to;
        public long car;
        public long customer;
        public long price;

        /// <summary>The town is there at this moment, or takes over from the garage.</summary>
        public DateTime due;

        /// <summary>Only while the server runs: the account of the mechanic who fetches it, and whether it hangs on the truck.</summary>
        public long driver;
        public bool hooked;
        public string shown = string.Empty;
    }

    /// <summary>
    /// Towing. A garage with a mechanic at work and a van or truck fetches the car itself: hook it on, drive, take it off. When none can, or nobody comes in
    /// time, the tow service of the town does it. The money waits apart until the car is there.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        public const int TowSpot = 910;
        private const float HookReach = 14f;
        private const float SpotReach = 3.6f;

        private readonly Dictionary<long, CarTow> tows = new Dictionary<long, CarTow>();
        private readonly List<CarTow> towList = new List<CarTow>();
        private long nextTow = 1;

        private void LoadTows(LifeData data)
        {
            foreach (LifeRow r in data.Rows(RoadTables.Tows))
            {
                nextTow = Math.Max(nextTow, r.Long(0) + 1);
                tows[r.Long(0)] = new CarTow { id = r.Long(0), by = r.Long(1), to = r.Long(2), car = r.Long(3), customer = r.Long(4), price = r.Long(5), due = r.Time(6) ?? DateTime.UtcNow };
            }
        }

        private void AddTowMenus()
        {
            life.AddMenu("towcar", (p, a) => life.Blocked(p.client) ?? (life.IsDetained(p.owner) ? "Not from a cell." : null), TowCarPage, TowCarAct);
        }

        private static void Write(LifeChange change, CarTow t)
        {
            change.Write(RoadTables.Tows, t.id, t.by, t.to, t.car, t.customer, t.price, t.due);
        }

        private CarTow TowOf(long car)
        {
            foreach (CarTow t in tows.Values)
            {
                if (t.car == car)
                {
                    return t;
                }
            }
            return null;
        }

        public IEnumerable<CarTow> AllTows => tows.Values;

        private static bool IsTowed(VehicleEntry car)
        {
            return car.net != null && car.net.IsTowed;
        }

        private static bool CanPull(VehicleEntry car)
        {
            string kind = ModelOf(car).kind;
            return kind == "van" || kind == "truck";
        }

        /// <summary>A garage fetches cars itself while a mechanic is at work and it has a van or a truck.</summary>
        public bool CanFetch(Company c)
        {
            if (!GarageWorks(c))
            {
                return false;
            }
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                VehicleEntry car = CarService?.FindId(v.car);
                if (car != null && CanPull(car))
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- the customer, on the phone

        private MenuPage TowCarPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Tow a car to a garage" };
            VehicleEntry car = IdOf(arg, out long id) ? CarService?.FindId(id) : null;
            if (car == null)
            {
                page.text = "For a car that does not drive. Choose the car.";
                if (CarService != null)
                {
                    foreach (VehicleEntry own in CarService.Entries)
                    {
                        if (CarService.HasKey(player.owner, own.saved.id) && !life.Cars.Theft.IsAway(own.saved.id) && !life.Cars.IsTestCar(own))
                        {
                            page.Button(About(own) + ", " + LifeWorld.PlaceName(life.Cars.CarAt(own)) + (TowOf(own.saved.id) != null ? "   being fetched" : string.Empty), "car " + own.saved.id);
                        }
                    }
                }
                if (page.rows.Count == 0)
                {
                    page.Line("You have no car.");
                }
                return page.Button("Back", "back");
            }
            page.title = "Tow " + car.saved.plate;
            CarTow open = TowOf(id);
            if (open != null)
            {
                page.text = open.by == 0 ? "The tow service brings it to " + GarageName(open.to) + " in about " + Mathf.Max(1, Mathf.CeilToInt((float)(open.due - life.Now()).TotalSeconds)) + " seconds."
                    : open.driver != 0 ? "Somebody of " + GarageName(open.by) + " fetches it." : GarageName(open.by) + " knows it. If nobody comes, the tow service of the town brings it for the same money.";
                if (open.customer == player.owner && !open.hooked)
                {
                    page.Button("Cancel, and get " + Money.Format(open.price) + " back", "cancel", true);
                }
                return page.Button("Back", "back");
            }
            page.text = "Where to? You pay now. When it does not come, you have the money back.";
            foreach (Company c in companies.Values)
            {
                if (GarageWorks(c))
                {
                    bool own = CanFetch(c);
                    long price = own ? PricesOf(c).tow : Workshop.town_tow_cents;
                    page.Button(c.name + ", " + ShopFloor.Address(c.premises.building) + "   " + Money.Format(price) + (own ? "\nThey fetch it themselves" : "\nThe tow service of the town brings it"), "go " + (own ? c.id : 0) + " " + c.id + " " + price, true);
                }
            }
            if (TownGarageWorks)
            {
                page.Button("Garage of the town   " + Money.Format(Workshop.town_tow_cents) + "\nThe tow service of the town brings it, about " + Mathf.CeilToInt(Workshop.town_tow_seconds) + " seconds", "go 0 0 " + Workshop.town_tow_cents, true);
            }
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "paywith");
            return page.Button("Back", "back");
        }

        private string GarageName(long id)
        {
            Company c = id != 0 ? Find(id) : null;
            return c != null ? c.name : "the garage of the town";
        }

        private string TowCarAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            if (parts[0] == "car" && parts.Length == 2)
            {
                life.GoTo("towcar:" + parts[1]);
                return null;
            }
            VehicleEntry car = IdOf(arg, out long id) ? CarService?.FindId(id) : null;
            if (parts[0] == "paywith")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (parts[0] == "cancel" && car != null)
            {
                CarTow t = TowOf(id);
                return t == null || t.customer != player.owner ? "That is over already." : t.hooked ? "It is on its way already." : PayBack(t, null) ? "Cancelled. The money is back in your bank account." : "Not now.";
            }
            if (parts[0] == "go" && parts.Length == 4 && car != null && long.TryParse(parts[1], out long by) && long.TryParse(parts[2], out long to) && long.TryParse(parts[3], out long seen))
            {
                return OrderTow(player, car, by, to, seen);
            }
            life.GoTo(car != null ? "towcar" : "tow");
            return null;
        }

        public string OrderTow(LifePlayer player, VehicleEntry car, long by, long to, long seen)
        {
            Company garage = to != 0 ? Find(to) : null;
            if (!CarService.HasKey(player.owner, car.saved.id) || life.Cars.Theft.IsAway(car.saved.id) || life.Cars.IsTestCar(car))
            {
                return "That is not your car.";
            }
            if (to != 0 ? !GarageWorks(garage) : !TownGarageWorks)
            {
                return to != 0 ? "That garage is not working now." : WhyNoTownGarage();
            }
            if (by != 0 && (by != to || !CanFetch(garage)))
            {
                return "They cannot fetch it now. Have another look.";
            }
            if (TowOf(car.saved.id) != null || IsTowed(car))
            {
                return "It is being fetched already.";
            }
            if (AtGarage(garage, car))
            {
                return "It stands there already.";
            }
            if (life.Cars.InUse(car))
            {
                return "Somebody sits in it.";
            }
            long price = by != 0 ? PricesOf(garage).tow : Workshop.town_tow_cents;
            if (price != seen)
            {
                return "The price has changed. Have another look.";
            }
            CarTow t = new CarTow { id = nextTow++, by = by, to = to, car = car.saved.id, customer = player.owner, price = price, due = by != 0 ? life.Now().AddMinutes(Workshop.tow_wait_minutes) : life.Now().AddSeconds(Workshop.town_tow_seconds) };
            LifeChange change = new LifeChange();
            string no = PlayerPays(player, price, player.payCash, Escrow, "Towing " + car.saved.plate, change, out _);
            if (no != null)
            {
                return no;
            }
            tows.Add(t.id, t);
            Write(change, t);
            life.Store(change);
            if (by == 0)
            {
                return "The tow service is on its way. The car is at " + GarageName(to) + " in about " + Mathf.CeilToInt(Workshop.town_tow_seconds) + " seconds.";
            }
            TellMechanics(garage, "Fetch " + About(car) + " in " + LifeWorld.PlaceName(life.Cars.CarAt(car)) + " for " + Money.Format(price) + ". Take the job in the Company app, Garage.");
            return garage.name + " knows it. They fetch the car.";
        }

        private bool PayBack(CarTow t, string why)
        {
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (!Move(Escrow, MoneyKind.Bank, life.OpenAccount(t.customer), MoneyKind.Bank, t.price, "Towing: money back", change))
            {
                LifeWorld.Log("WARNING: the money of tow " + t.id + " (" + t.price + " cents) could not go back. The order stays.");
                return false;
            }
            Forget(t, change);
            life.Store(change);
            if (why != null)
            {
                life.TellOwner(t.customer, "Towing: " + why + ". You have " + Money.Format(t.price) + " back.");
            }
            return true;
        }

        private void Forget(CarTow t, LifeChange change)
        {
            tows.Remove(t.id);
            change.Delete(RoadTables.Tows, t.id);
            if (t.driver != 0)
            {
                life.Notify(t.driver, LifeView.Task);
            }
            VehicleEntry car = CarService?.FindId(t.car);
            if (car != null)
            {
                CarService.TakeOff(car);
            }
        }

        private void TowsGone(long car)
        {
            CarTow t = TowOf(car);
            if (t != null)
            {
                PayBack(t, "the car is gone");
            }
        }

        /// <summary>The garage stops: the town takes over what it had to fetch.</summary>
        private void EndTows(Company c)
        {
            towList.Clear();
            towList.AddRange(tows.Values);
            for (int i = 0; i < towList.Count; i++)
            {
                if (towList[i].by == c.id || towList[i].to == c.id)
                {
                    towList[i].to = 0;
                    ToTown(towList[i]);
                }
            }
        }

        private void ToTown(CarTow t)
        {
            if (t.driver != 0)
            {
                life.Notify(t.driver, LifeView.Task);
            }
            VehicleEntry car = CarService?.FindId(t.car);
            if (car != null)
            {
                CarService.TakeOff(car);
            }
            t.by = 0;
            t.driver = 0;
            t.hooked = false;
            t.due = life.Now().AddSeconds(Workshop.town_tow_seconds);
            LifeChange change = new LifeChange();
            Write(change, t);
            life.Store(change);
            life.TellOwner(t.customer, "The tow service of the town brings your car to " + GarageName(t.to) + " now.");
        }

        // ---------------------------------------------------------------- every second

        private void TowSecond()
        {
            if (tows.Count == 0 || CarService == null)
            {
                return;
            }
            towList.Clear();
            towList.AddRange(tows.Values);
            for (int i = 0; i < towList.Count; i++)
            {
                CarTow t = towList[i];
                VehicleEntry car = CarService.FindId(t.car);
                if (car == null || life.Cars.Theft.IsAway(t.car))
                {
                    PayBack(t, "the car is gone");
                }
                else if (t.by != 0)
                {
                    WatchTow(t, car);
                }
                else if (life.Now() >= t.due)
                {
                    TownBrings(t, car);
                }
            }
        }

        private void WatchTow(CarTow t, VehicleEntry car)
        {
            Company c = Find(t.by);
            LifePlayer driver = t.driver != 0 ? life.Player(life.ClientOf(t.driver)) : null;
            if (t.driver != 0 && (driver == null || c == null || !IsMechanic(driver, c)))
            {
                t.driver = 0;
                driver = null;
            }
            t.hooked &= IsTowed(car);
            if (c == null || c.closed || c.premises == null || !t.hooked && life.Now() >= t.due)
            {
                ToTown(t);
                return;
            }
            string now = driver != null ? StepText(t, car, c, out Vector3 place, out string prompt) + prompt + place.ToString("F0") : string.Empty;
            if (now != t.shown)
            {
                t.shown = now;
                if (driver != null)
                {
                    life.Notify(driver.owner, LifeView.Task);
                }
            }
        }

        /// <summary>The town puts it near the garage, on its wheels.</summary>
        private void TownBrings(CarTow t, VehicleEntry car)
        {
            Company garage = t.to != 0 ? Find(t.to) : null;
            IslandBuilding b = GarageOf(garage);
            if (b == null)
            {
                t.to = 0;
                garage = null;
                b = TownGarage;
            }
            if (b == null || life.Cars.InUse(car) || !PlaceNear(b, Workshop.reach_metres, car, out Vector3 at, out float yaw))
            {
                t.due = life.Now().AddSeconds(10d);
                return;
            }
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (!Move(Escrow, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, t.price, "Tow service: " + car.saved.plate, change))
            {
                t.due = life.Now().AddMinutes(1d);
                return;
            }
            Forget(t, change);
            life.Store(change);
            CarService.BringTo(car, at, yaw);
            life.TellOwner(t.customer, car.saved.plate + " is at " + GarageName(t.to) + ".");
        }

        /// <summary>A free place for a car near a building: a parking place, or else the pavement in front of it.</summary>
        internal bool PlaceNear(IslandBuilding b, float reach, VehicleEntry car, out Vector3 at, out float yaw)
        {
            bool Taken(Vector3 p)
            {
                if (ShopFloor.Away(b, p) > reach - 2f)
                {
                    return true;
                }
                foreach (VehicleEntry other in CarService.Entries)
                {
                    Vector3 o = life.Cars.CarAt(other);
                    if (other != car && !life.Cars.Theft.IsAway(other.saved.id) && new Vector2(o.x - p.x, o.z - p.z).sqrMagnitude < 12f)
                    {
                        return true;
                    }
                }
                return false;
            }
            Vector3 door = b.World(new Vector3(b.door, 0f, 3f));
            if (SafeSpots.ForCar(door, Taken, out at, out yaw))
            {
                at.y += 0.05f;
                return true;
            }
            for (float z = 5f; z <= Mathf.Min(reach - 3f, 17f); z += 4f)
            {
                for (float x = -b.width * 0.5f; x <= b.width * 0.5f + 0.1f; x += 3.2f)
                {
                    at = b.World(new Vector3(x, 0f, z));
                    yaw = b.yaw;
                    if (!Taken(at) && !SafeSpots.Buried(at, yaw))
                    {
                        at.y += 0.05f;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
