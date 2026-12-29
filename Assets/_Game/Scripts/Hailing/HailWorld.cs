using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Hailing
{
    /// <summary>One customer who wants to be driven, from asking to paying.</summary>
    public sealed class Ride
    {
        public long id;
        public long customer;

        /// <summary>Who comes, 0 = nobody yet.</summary>
        public long driver;
        public long car;
        public Vector3 from;

        /// <summary>Where to, when the customer said so.</summary>
        public Vector3? goal;
        public string goalName = string.Empty;
        public DateTime asked;

        /// <summary>They stand at the road and wave: only for drivers who are close.</summary>
        public bool wave;
        public bool riding;
        public double metres;

        /// <summary>With a goal, a detour is never paid beyond this.</summary>
        public double most = double.MaxValue;
        public Vector3 last;
        public double outFor;
        public bool there;
    }

    /// <summary>
    /// People who drive others in their own car. A driver switches it on; a customer orders on the phone or waves at the road. The meter runs on the server
    /// while both sit in the car, and the ride is paid from bank to bank when the customer gets out. There are no drivers of the town. This file: driving and
    /// money; the pages are in HailWorld.Pages.cs.
    /// </summary>
    public sealed partial class HailWorld
    {
        /// <summary>A shorter ride is free: somebody only got in and out again.</summary>
        public const double FreeMetres = 60d;

        /// <summary>Faster than this between two seconds is not driving (somebody was put elsewhere).</summary>
        private const float MostStep = 110f;

        private readonly LifeWorld life;
        private readonly HashSet<long> drivers = new HashSet<long>();
        private readonly List<Ride> rides = new List<Ride>();
        private readonly List<Ride> ending = new List<Ride>();
        private long nextRide = 1;

        /// <summary>Which seat of which car somebody is in, -1 for none. Replaceable for the self-tests.</summary>
        public Func<ulong, (int seat, VehicleEntry car)> Seat = client => VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry car) is int seat && seat >= 0 ? (seat, car) : (-1, null);

        public HailWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(RoadTables.Rides))
            {
                nextRide = Math.Max(nextRide, r.Long(0) + 1);
            }
            life.AddMenu("rides", null, RidesPage, RidesAct);
        }

        private RideRules Rules => life.config.rides;

        public int Drivers => drivers.Count;
        public IReadOnlyList<Ride> All => rides;

        public bool Drives(long owner) => drivers.Contains(owner);

        public Ride OfCustomer(long owner) => rides.Find(r => r.customer == owner);

        public Ride OfDriver(long owner) => rides.Find(r => r.driver == owner);

        public long PriceOf(double metres)
        {
            return metres < FreeMetres ? 0 : Math.Min(Rules.most_cents, Math.Max(Rules.least_cents, Rules.start_cents + (long)Math.Round(Rules.per_km_cents * metres / 1000d)));
        }

        /// <summary>What a ride costs now.</summary>
        public long PriceOf(Ride r)
        {
            return PriceOf(Math.Min(r.metres, r.most));
        }

        private LifePlayer PlayerOf(long owner)
        {
            for (int i = 0; owner != 0 && i < life.Players.Count; i++)
            {
                if (life.Players[i].owner == owner)
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        // ---------------------------------------------------------------- the driver

        private bool OwnsCar(long owner)
        {
            VehicleService cars = life.Cars.Cars();
            if (cars != null)
            {
                foreach (VehicleEntry car in cars.Entries)
                {
                    if (car.saved.ownerAccountId == owner && !life.Cars.Theft.IsAway(car.saved.id))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private string WhyNoDriver(LifePlayer player)
        {
            return !life.Cars.HasLicence(player.owner) ? "You need a driving licence." : !OwnsCar(player.owner) ? "You need a car of your own." : player.duty == Jobs.Police || CityGame.Medical.MedicalWorld.IsStaffJob(player.duty)
                ? "Not while you are at work." : player.cuffed ? "You are handcuffed." : null;
        }

        public string SwitchDriving(LifePlayer player, bool on)
        {
            if (!on)
            {
                Ride mine = OfDriver(player.owner);
                if (mine != null && mine.riding)
                {
                    return "Finish this ride first.";
                }
                if (mine != null)
                {
                    LetGo(mine);
                }
                drivers.Remove(player.owner);
                life.Notify(player.owner, LifeView.Task);
                return "You do not drive for others now.";
            }
            string no = WhyNoDriver(player);
            if (no != null)
            {
                return no;
            }
            drivers.Add(player.owner);
            life.Notify(player.owner, LifeView.Task);
            return "You drive for others now. You hear it when somebody wants a ride.";
        }

        public string Take(LifePlayer player, long id)
        {
            Ride r = rides.Find(x => x.id == id);
            string no = !Drives(player.owner) ? "Switch on driving first." : WhyNoDriver(player) ?? (r == null || r.riding ? "This customer is gone." : r.driver != 0 ? "Somebody else took it." : r.customer == player.owner ? "That is you." : OfDriver(player.owner) != null ? "You have a customer already." : null);
            if (no != null)
            {
                return no;
            }
            r.driver = player.owner;
            life.TellOwner(r.customer, life.NameOf(player.owner) + " comes to pick you up.");
            Changed(r);
            return "Drive to " + life.NameOf(r.customer) + ". The meter starts when they get in.";
        }

        /// <summary>The driver does not come after all: the order is open for others again.</summary>
        private void LetGo(Ride r)
        {
            long was = r.driver;
            r.driver = 0;
            r.asked = life.Now();
            life.TellOwner(r.customer, life.NameOf(was) + " cannot come. Others see your order again.");
            Changed(r);
            life.Notify(was, LifeView.Task);
            CallDrivers(r, was);
        }

        // ---------------------------------------------------------------- the customer

        /// <summary>Orders a ride from where the customer is.</summary>
        public string Order(LifePlayer player, Vector3? goal, string name, bool wave)
        {
            Vector3? at = life.Where(player.client);
            string no = !at.HasValue ? "Not now." : OfCustomer(player.owner) != null ? "You asked for a ride already." : Drives(player.owner) ? "You drive others now. Switch that off first." : life.Blocked(player.client);
            if (no != null)
            {
                return no;
            }
            double straight = goal.HasValue ? Flat(goal.Value, at.Value) : 0d;
            if (goal.HasValue && straight < 150d)
            {
                return "That is so close that you can walk.";
            }
            long need = Math.Max(Rules.least_cents, PriceOf(straight * 1.3d));
            if (Wallets.Service.GetBank(life.WalletOf(player.client)) < need)
            {
                return "You need " + Money.Format(need) + " on your bank account.";
            }
            Ride r = new Ride { id = nextRide++, customer = player.owner, from = at.Value, goal = goal, goalName = name ?? string.Empty, asked = life.Now(), wave = wave, most = goal.HasValue ? straight * 1.8d + 500d : double.MaxValue };
            int heard = CallDrivers(r, 0);
            if (heard == 0)
            {
                return wave ? "No driver is close enough to see you. Order one in the Rides app." : "Nobody drives for others now. Try again later, or take the bus.";
            }
            rides.Add(r);
            life.Notify(player.owner, LifeView.Task);
            return wave ? "A driver close by sees you. Get in when they stop: the meter starts then." : "Ordered. " + heard + (heard == 1 ? " driver sees it now." : " drivers see it now.");
        }

        private int CallDrivers(Ride r, long except)
        {
            int heard = 0;
            foreach (LifePlayer p in life.Players)
            {
                Vector3? at = Drives(p.owner) && p.owner != except && p.owner != r.customer && OfDriver(p.owner) == null ? life.Where(p.client) : null;
                if (at.HasValue && Flat(at.Value, r.from) <= (r.wave ? Rules.wave_metres : Rules.search_metres))
                {
                    heard++;
                    life.TellOwner(p.owner, (r.wave ? "Somebody waves for a ride at " : "Somebody wants a ride at ") + LifeWorld.PlaceName(r.from) + (r.goalName.Length > 0 ? ", to " + r.goalName : string.Empty) + ". Take it in the Rides app.");
                    life.Notify(p.owner, LifeView.Phone);
                }
            }
            return heard;
        }

        /// <summary>Somebody waves with their hand: at the road that is asking for a ride, when a driver is close.</summary>
        public void Waved(ulong client)
        {
            LifePlayer player = life.Player(client);
            Vector3? at = player != null && drivers.Count > 0 ? life.Where(client) : null;
            if (!at.HasValue || OfCustomer(player.owner) != null || Drives(player.owner) || Seat(client).seat >= 0)
            {
                return;
            }
            foreach (LifePlayer p in life.Players)
            {
                // Only for a driver who sits in their car; else waving at a friend would order something.
                (int seat, VehicleEntry car) = Drives(p.owner) ? Seat(p.client) : (-1, null);
                if (seat == 0 && car.saved.ownerAccountId == p.owner && OfDriver(p.owner) == null && Flat(life.Where(p.client) ?? new Vector3(1e6f, 0f, 0f), at.Value) <= Rules.wave_metres)
                {
                    life.Tell(client, Order(player, null, string.Empty, true));
                    return;
                }
            }
        }

        public string Cancel(LifePlayer player)
        {
            Ride r = OfCustomer(player.owner);
            if (r == null)
            {
                return null;
            }
            if (r.riding)
            {
                return "The ride ends when you get out.";
            }
            rides.Remove(r);
            if (r.driver != 0)
            {
                life.TellOwner(r.driver, "Your customer does not need the ride any more.");
            }
            Changed(r);
            return "Cancelled.";
        }

        // ---------------------------------------------------------------- driving

        private void Changed(Ride r)
        {
            life.Notify(r.customer, LifeView.Task);
            if (r.driver != 0)
            {
                life.Notify(r.driver, LifeView.Task);
            }
        }

        public void Second()
        {
            if (rides.Count == 0)
            {
                return;
            }
            ending.Clear();
            ending.AddRange(rides);
            for (int i = 0; i < ending.Count; i++)
            {
                Step(ending[i]);
            }
        }

        private void Step(Ride r)
        {
            LifePlayer customer = PlayerOf(r.customer);
            (int seat, VehicleEntry car) = customer != null ? Seat(customer.client) : (-1, null);
            if (customer == null)
            {
                End(r, "the customer left");
                return;
            }
            if (!r.riding)
            {
                LifePlayer by = seat > 0 && (r.driver == 0 || car.saved.ownerAccountId == r.driver) ? PlayerOf(car.saved.ownerAccountId) : null;
                if (by != null && Drives(by.owner) && (OfDriver(by.owner) == null || OfDriver(by.owner) == r) && Seat(by.client) is (0, VehicleEntry own) && own == car)
                {
                    r.driver = by.owner;
                    r.car = car.saved.id;
                    r.riding = true;
                    r.last = life.Cars.CarAt(car);
                    string price = Money.Format(Rules.start_cents) + " and " + Money.Format(Rules.per_km_cents) + " for every kilometre";
                    life.TellOwner(r.customer, "The meter runs: " + price + ", at least " + Money.Format(Rules.least_cents) + ". You pay by card when you get out.");
                    life.TellOwner(r.driver, life.NameOf(r.customer) + " is in. " + (r.goalName.Length > 0 ? "They go to " + r.goalName + "." : "Ask where they want to go.") + " The meter runs.");
                    Changed(r);
                }
                else if (r.driver == 0 && life.Now() >= r.asked.AddMinutes(r.wave ? Math.Min(1d, Rules.wait_minutes) : Rules.wait_minutes))
                {
                    rides.Remove(r);
                    life.TellOwner(r.customer, "No driver came. You can ask again.");
                    Changed(r);
                }
                else if (r.driver != 0 && (PlayerOf(r.driver) == null || !Drives(r.driver)))
                {
                    LetGo(r);
                }
                else
                {
                    r.from = life.Where(customer.client) ?? r.from;
                }
                return;
            }
            LifePlayer driver = PlayerOf(r.driver);
            if (driver == null)
            {
                End(r, "the driver left");
                return;
            }
            bool both = seat > 0 && car.saved.id == r.car && Seat(driver.client) is (0, VehicleEntry at) && at == car;
            if (!both)
            {
                r.outFor += 1d;
                if (r.outFor >= Rules.out_seconds)
                {
                    End(r, "you are there");
                }
                return;
            }
            r.outFor = 0d;
            Vector3 now = life.Cars.CarAt(car);
            float step = Flat(now, r.last);
            r.metres += step <= MostStep ? step : 0d;
            r.last = now;
            if (!r.there && r.goal.HasValue && Flat(now, r.goal.Value) < 45f)
            {
                r.there = true;
                life.TellOwner(r.customer, "You are at " + r.goalName + ". Get out to pay " + Money.Format(PriceOf(r)) + ".");
                life.TellOwner(r.driver, "This is " + r.goalName + ".");
            }
            Changed(r);
        }

        /// <summary>The end of a ride, once: from the bank of the customer to the bank of the driver, never more than there is.</summary>
        public void End(Ride r, string why)
        {
            if (!rides.Remove(r))
            {
                return;
            }
            if (!r.riding)
            {
                if (r.driver != 0)
                {
                    life.TellOwner(r.driver, "Your ride is cancelled: " + why + ".");
                }
                Changed(r);
                return;
            }
            string from = life.OpenAccount(r.customer);
            long price = PriceOf(r);
            long cents = Math.Min(price, Math.Max(0, Wallets.Service.GetBank(from)));
            LifeChange change = new LifeChange();
            bool paid = cents > 0 && CompanyWorld.Move(from, MoneyKind.Bank, life.OpenAccount(r.driver), MoneyKind.Bank, cents, "Ride with " + life.NameOf(r.driver), change);
            if (paid)
            {
                life.Tax.Earned(r.driver, cents, change);
                change.Write(RoadTables.Rides, r.id, r.driver, r.customer, r.car, (int)Math.Min(r.metres, int.MaxValue), cents, life.Now());
                life.Store(change);
            }
            string km = (r.metres / 1000d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
            life.TellOwner(r.customer, "The ride is over: " + why + ". " + (paid ? "Paid by card: " + Money.Format(cents) + " for " + km + "." : "You pay nothing."));
            life.TellOwner(r.driver, "The ride is over. " + (paid ? "You earned " + Money.Format(cents) + " for " + km + "." + (cents < price ? " Your customer did not have more." : string.Empty) : "Nothing was paid."));
            Changed(r);
        }

        /// <summary>Somebody leaves the game: what was driven until now is paid.</summary>
        public void Leave(LifePlayer player)
        {
            Ride mine = OfCustomer(player.owner);
            if (mine != null)
            {
                End(mine, "the customer left");
            }
            Ride drives = OfDriver(player.owner);
            drivers.Remove(player.owner);
            if (drives != null && drives.riding)
            {
                End(drives, "the driver left");
            }
            else if (drives != null)
            {
                LetGo(drives);
            }
        }
    }
}
