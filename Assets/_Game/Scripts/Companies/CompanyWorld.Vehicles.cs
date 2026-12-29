using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A van, truck or tractor of a company. The vehicle itself belongs to nobody; this row says which company has it.</summary>
    public sealed class CompanyVehicle
    {
        public long car;
        public long company;

        /// <summary>What was paid for it; 0 when it is rented.</summary>
        public long paid;

        /// <summary>For every day; 0 when it is bought.</summary>
        public long rent;
        public DateTime since;
        public string rentDay;
        public int unpaid;
    }

    /// <summary>
    /// Vehicles for work: a company buys them or rents them by the day, from its own account. The people with the box "Driving" have the key (for a tractor
    /// also "Farming"), for as long as they have that box. Rent is taken at midnight; when it stays unpaid the vehicle goes back.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>Where tractors are brought: the grass beside the yard in the polder.</summary>
        private static readonly Vector2[] Yard =
        {
            new Vector2(80f, -201f), new Vector2(74f, -201f), new Vector2(86f, -201f), new Vector2(68f, -201f), new Vector2(92f, -201f), new Vector2(98f, -201f),
            new Vector2(80f, -207f), new Vector2(74f, -207f), new Vector2(86f, -207f), new Vector2(68f, -207f), new Vector2(92f, -207f), new Vector2(98f, -207f)
        };

        private readonly Dictionary<long, CompanyVehicle> vehicles = new Dictionary<long, CompanyVehicle>();

        /// <summary>Why a vehicle cannot be given back now (goods of somebody in it), or null.</summary>
        public Func<long, string> VehicleBusy = car => null;

        /// <summary>A vehicle is about to go: what is in it has to be put somewhere.</summary>
        public event Action<long> VehicleLeaves;

        private void AddVehicleMenus()
        {
            life.AddMenu("workcars", (p, a) => life.CanReach(p.client, DeskKind.CarDealer) ? life.Blocked(p.client) : "Walk up to the desk of the car dealer first.", WorkCarsPage, WorkCarsAct);
            life.AddMenu("covehicles", For(Rights.Office | Rights.Drive | Rights.Farm), VehiclesPage, VehiclesAct);
        }

        private void LoadVehicles(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.CompanyVehicles))
            {
                if (Find(r.Long(1)) != null)
                {
                    vehicles[r.Long(0)] = new CompanyVehicle
                    {
                        car = r.Long(0), company = r.Long(1), paid = r.Long(2), rent = r.Long(3), since = r.Time(4) ?? DateTime.UtcNow, rentDay = r.Text(5), unpaid = r.Int(6)
                    };
                }
            }
        }

        private static void WriteVehicle(LifeChange change, CompanyVehicle v)
        {
            change.Write(LifeTables.CompanyVehicles, v.car, v.company, v.paid, v.rent, v.since, v.rentDay, v.unpaid);
        }

        // ---------------------------------------------------------------- asked by others

        /// <summary>The company that has a vehicle, or null.</summary>
        public Company CompanyOfVehicle(long vehicleId)
        {
            return vehicles.TryGetValue(vehicleId, out CompanyVehicle v) ? Find(v.company) : null;
        }

        public List<CompanyVehicle> VehiclesOf(Company c)
        {
            List<CompanyVehicle> mine = new List<CompanyVehicle>();
            foreach (CompanyVehicle v in vehicles.Values)
            {
                if (v.company == c.id)
                {
                    mine.Add(v);
                }
            }
            return mine;
        }

        /// <summary>For the car service: may somebody open and start it? Null for a car that is not of a company.</summary>
        public bool? VehicleKey(long person, VehicleEntry car)
        {
            Company c = CompanyOfVehicle(car.saved.id);
            return c == null ? DealerKey(person, car) : person != 0 && c.May(person, ModelOf(car).kind == "tractor" ? Rights.Drive | Rights.Farm : Rights.Drive);
        }

        /// <summary>The vehicle does not exist any more.</summary>
        public void VehicleGone(long car)
        {
            if (vehicles.Remove(car))
            {
                LifeChange change = new LifeChange();
                change.Delete(LifeTables.CompanyVehicles, car);
                life.Store(change);
            }
        }

        private static VehicleModelConfig ModelOf(VehicleEntry car)
        {
            return VehicleConfigStore.Current.Model(car.modelIndex);
        }

        private WorkVehiclePrice PriceOfVehicle(string model)
        {
            return Array.Find(Rules.vehicles, p => p.model == model);
        }

        /// <summary>What the dealer gives for a bought one: less every day, less for damage, and never more than a part of what was paid.</summary>
        public long VehicleValue(CompanyVehicle v)
        {
            VehicleEntry car = life.Cars.Cars()?.FindId(v.car);
            if (car == null || v.paid <= 0)
            {
                return 0;
            }
            double days = Math.Max(0d, (life.Now() - v.since).TotalDays);
            double part = Math.Max(Rules.vehicle_least_percent, 100d - days * Rules.vehicle_loss_percent_per_day) / 100d;
            // Never more than a part of what a new one costs now, also when it was dearer once.
            WorkVehiclePrice price = Array.Find(Rules.vehicles, p => p.model == car.saved.model);
            long worth = Math.Min((long)Math.Floor(v.paid * part), price != null ? price.buy_cents : long.MaxValue);
            long whole = (long)Math.Floor(worth * (double)Rules.vehicle_trade_percent / 100d);
            return Math.Max(0, whole - life.Cars.Cars().RepairCost(car));
        }

        /// <summary>What still has to be paid at the end of a rent: open days, damage, and what is missing in the tank (less than a litre does not count).</summary>
        public long RentBill(CompanyVehicle v)
        {
            VehicleService cars = life.Cars.Cars();
            VehicleEntry car = cars?.FindId(v.car);
            if (car == null || v.rent <= 0)
            {
                return 0;
            }
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            double energy = Math.Floor(VehicleService.Room(car, false)) * prices.fuel_cents_per_litre + Math.Floor(VehicleService.Room(car, true)) * prices.charge_cents_per_kwh;
            return v.rent * v.unpaid + cars.RepairCost(car) + (long)Math.Ceiling(energy);
        }

        // ---------------------------------------------------------------- at the dealer

        private MenuPage WorkCarsPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Vans, trucks and tractors" };
            Company c = FromArg(arg);
            if (c == null || !c.May(player.owner, Rights.Spend))
            {
                page.text = "Only for companies. They are paid from the account of the company.";
                foreach (Company mine in With(player.owner, Rights.Spend))
                {
                    page.Button("For " + mine.name, "for " + mine.id);
                }
                return page.rows.Count > 0 ? page.Button("Back", "back") : page.Line("You do not run a company. You can start one at the town hall.").Button("Back", "back");
            }
            page.text = "For " + c.name + ". In the account: " + Money.Format(Funds(c)) + ". Rent is paid now for today, and then every midnight.";
            for (int i = 0; i < Rules.vehicles.Length; i++)
            {
                WorkVehiclePrice price = Rules.vehicles[i];
                int index = VehicleConfigStore.Current.ModelIndex(price.model);
                if (index < 0)
                {
                    continue;
                }
                VehicleModelConfig m = VehicleConfigStore.Current.Model(index);
                page.Line(m.FullName + ", " + CarTrade.CarWorld.KindOf(m) + (m.crates > 0 ? ": room for " + m.crates + " crates" : string.Empty) + (m.IsTrailer ? "." : ", " + m.top_speed_kmh.ToString("0") + " km/h.")
                    + (m.kind == "tractor" ? " We bring it to the yard in the polder." : m.IsBig ? " We bring it to the truck yard at the harbour." : string.Empty));
                page.Button("Rent it for " + Money.Format(price.rent_cents) + " a day", "rent " + price.model + " " + price.rent_cents, true);
                page.Button("Buy it for " + Money.Format(price.buy_cents), "buy " + price.model + " " + price.buy_cents, true);
            }
            GiveBackRows(c, page);
            return page.Button("Back", "back");
        }

        private void GiveBackRows(Company c, MenuPage page)
        {
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                VehicleEntry car = life.Cars.Cars()?.FindId(v.car);
                if (car == null)
                {
                    continue;
                }
                string name = car.saved.plate + ", " + ModelOf(car).FullName;
                if (v.rent > 0)
                {
                    long bill = RentBill(v);
                    page.Button("End the rent of " + name + (bill > 0 ? ": " + Money.Format(bill) + " for damage, fuel and open days" : string.Empty), "end " + v.car + " " + bill, true);
                }
                else
                {
                    page.Button("Sell " + name + " for " + Money.Format(VehicleValue(v)), "end " + v.car + " " + VehicleValue(v), true);
                }
            }
        }

        private string WorkCarsAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            Company c = FromArg(arg);
            if (parts[0] == "for" && parts.Length == 2)
            {
                life.GoTo("workcars:" + parts[1]);
                return null;
            }
            if (act == "back" || c == null)
            {
                life.GoTo(c != null ? "workcars" : "dealer");
                return null;
            }
            if (parts.Length != 3 || !IdOf(parts[2], out long seen))
            {
                return null;
            }
            return parts[0] == "end" ? IdOf(parts[1], out long car) ? GiveBack(player, c, car, seen) : null
                : parts[0] == "rent" || parts[0] == "buy" ? TakeVehicle(player, c, parts[1], parts[0] == "rent", seen, out _) : null;
        }

        /// <summary>One vehicle for a company. The money, the row of the company and the vehicle are handed to the store in the same frame, which writes them together.</summary>
        public string TakeVehicle(LifePlayer player, Company c, string model, bool rent, long seen, out VehicleEntry car)
        {
            car = null;
            VehicleService cars = life.Cars.Cars();
            WorkVehiclePrice price = PriceOfVehicle(model);
            int index = VehicleConfigStore.Current.ModelIndex(model);
            if (!c.May(player.owner, Rights.Spend) || cars == null || price == null || index < 0)
            {
                return "That is not for sale.";
            }
            long cents = rent ? price.rent_cents : price.buy_cents;
            if (cents != seen || cents <= 0)
            {
                return "The price has changed. Have another look.";
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            if (VehiclesOf(c).Count >= Rules.most_vehicles)
            {
                return c.name + " has " + Rules.most_vehicles + " vehicles. Give one back first.";
            }
            VehicleModelConfig m = VehicleConfigStore.Current.Model(index);
            bool tractor = m.kind == "tractor";
            if (!(tractor ? FreeYard(cars, out Vector4 bay) : m.IsBig ? life.Cars.FreeTruckPlace(m.IsTrailer, out bay) : life.Cars.FreeBay(false, out bay)))
            {
                return tractor ? "The yard in the polder is full. Move a tractor first." : m.IsBig ? "The truck yard at the harbour is full. Move something first." : "The car park across the street is full. We cannot bring it now.";
            }
            LifeChange change = new LifeChange();
            Ready(c.Account);
            if (!Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, (rent ? "Rent: " : "Bought: ") + m.FullName, change))
            {
                return NotEnough(c, cents) + " Put money in with the bank app.";
            }
            car = cars.Create(0, string.Empty, index, Mathf.Abs(c.colour) % VehiclePaints.Count, new Vector3(bay.x, bay.y, bay.z), bay.w, true);
            CompanyVehicle v = new CompanyVehicle { car = car.saved.id, company = c.id, paid = rent ? 0 : cents, rent = rent ? cents : 0, since = life.Now(), rentDay = Today };
            vehicles[v.car] = v;
            WriteVehicle(change, v);
            BookVehicle(change, c, rent ? "vehicle rent" : "vehicle", -cents, player.owner, car.saved.plate + ", " + m.FullName);
            life.Store(change);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + (rent ? " rents " : " bought ") + car.saved.plate + " (" + model + ") for " + cents + " cents.");
            return m.FullName + " with number plate " + car.saved.plate + " is " + (tractor ? "beside the yard in the polder" : m.IsBig ? "on the truck yard at the harbour" : "in the car park across the street") + ". Everybody who may drive for "
                + c.name + " has the key.";
        }

        private void BookVehicle(LifeChange change, Company c, string kind, long cents, long account, string detail)
        {
            Book(change, c, kind, cents, 0, account, detail);
            if (kind == "vehicle rent")
            {
                CompanyDay day = DayOf(c.id, Today);
                day.rent -= cents;
                WriteDay(change, day);
            }
        }

        private static bool FreeYard(VehicleService cars, out Vector4 bay)
        {
            for (int i = 0; i < Yard.Length; i++)
            {
                Vector3 at = new Vector3(Yard[i].x, 0.05f, Yard[i].y);
                bool free = true;
                foreach (VehicleEntry other in cars.Entries)
                {
                    Vector3 there = VehicleService.PlaceOf(other);
                    free &= (there.x - at.x) * (there.x - at.x) + (there.z - at.z) * (there.z - at.z) > 16f;
                }
                if (Physics.Raycast(new Vector3(at.x, 6f, at.z), Vector3.down, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    at.y = hit.point.y + 0.05f;
                }
                if (free && !Physics.CheckBox(at + Vector3.up * 1.3f, new Vector3(1.1f, 0.9f, 2f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    bay = new Vector4(at.x, at.y, at.z, 0f);
                    return true;
                }
            }
            bay = default;
            return false;
        }

        // ---------------------------------------------------------------- giving back

        /// <summary>The dealer fetches it where it stands. <paramref name="seen"/>: the amount the player saw.</summary>
        public string GiveBack(LifePlayer player, Company c, long id, long seen)
        {
            VehicleEntry car = life.Cars.Cars()?.FindId(id);
            if (!c.May(player.owner, Rights.Spend) || car == null || !vehicles.TryGetValue(id, out CompanyVehicle v) || v.company != c.id)
            {
                return "That is not a vehicle of " + c.name + ".";
            }
            if (car.net != null && car.net.Seats.Count > 0)
            {
                return "Somebody is sitting in it.";
            }
            string no = VehicleBusy(id);
            if (no != null)
            {
                return no;
            }
            long cents = VehicleValue(v);
            long bill = RentBill(v);
            if (cents + bill != seen)
            {
                return "What it costs or is worth has changed. Have another look.";
            }
            string plate = car.saved.plate;
            if (bill > 0)
            {
                LifeChange change = new LifeChange();
                if (c.frozen || !Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, bill, "End of rent " + plate, change))
                {
                    return c.frozen ? "The town froze this company." : NotEnough(c, bill) + " It has to pay for the damage, the fuel and the open days.";
                }
                // Together with the change in End: what happens in one frame is stored together.
                BookVehicle(change, c, "vehicle rent", -bill, player.owner, plate + ": open days, damage and fuel");
                life.Store(change);
            }
            End(c, v, car, "Given back by " + life.NameOf(player.owner));
            return plate + (cents > 0 ? " is sold for " + Money.Format(cents) + "." : " is given back" + (bill > 0 ? ", for " + Money.Format(bill) + "." : "."));
        }

        /// <summary>The money for a bought one comes in and the vehicle goes, in one frame.</summary>
        private void End(Company c, CompanyVehicle v, VehicleEntry car, string why)
        {
            LifeChange change = new LifeChange();
            long cents = VehicleValue(v);
            vehicles.Remove(v.car);
            change.Delete(LifeTables.CompanyVehicles, v.car);
            if (cents > 0)
            {
                Ready(c.Account);
                Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, cents, "Sold: " + car.saved.plate, change);
            }
            Book(change, c, cents > 0 ? "vehicle sold" : "vehicle back", cents, 0, 0, (car != null ? car.saved.plate + ", " + ModelOf(car).FullName + ". " : string.Empty) + why);
            if (cents > 0 && !c.frozen)
            {
                // Pay that is still owed goes first, like with the auction.
                PayOwed(c, change);
            }
            life.Store(change);
            if (car != null)
            {
                VehicleLeaves?.Invoke(v.car);
                life.Cars.Cars().Remove(car);
            }
            Refresh(c);
        }

        /// <summary>A company that closes or stops: everything it drives goes back, and what the bought ones are worth comes into its account.</summary>
        private void TakeVehicles(Company c, string why)
        {
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                End(c, v, life.Cars.Cars()?.FindId(v.car), why);
            }
        }

        private string PlateOf(CompanyVehicle v)
        {
            VehicleEntry car = life.Cars.Cars()?.FindId(v.car);
            return car != null ? car.saved.plate : "a vehicle";
        }

        /// <summary>Pays as many open days as there is money for, as part of a change.</summary>
        private void PayVehicleRent(Company c, CompanyVehicle v, LifeChange change)
        {
            int days = v.rent > 0 ? (int)Math.Min(v.unpaid, Funds(c) / v.rent) : 0;
            if (days > 0 && Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, v.rent * days, "Rent of " + PlateOf(v), change))
            {
                v.unpaid -= days;
                BookVehicle(change, c, "vehicle rent", -v.rent * days, 0, PlateOf(v) + (days > 1 ? ", " + days + " days" : string.Empty));
            }
            WriteVehicle(change, v);
        }

        /// <summary>At midnight, with the rent of the building.</summary>
        private void VehicleRent(Company c, string today)
        {
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                int due = v.rent > 0 ? DaysBetween(v.rentDay, today) : 0;
                if (due <= 0)
                {
                    continue;
                }
                VehicleEntry car = life.Cars.Cars()?.FindId(v.car);
                if (car == null && life.Cars.Cars() != null)
                {
                    VehicleGone(v.car);
                    continue;
                }
                string plate = PlateOf(v);
                LifeChange change = new LifeChange();
                v.rentDay = today;
                v.unpaid += Math.Min(due, MostRentDays);
                PayVehicleRent(c, v, change);
                life.Store(change);
                if (v.unpaid >= Rules.rent_unpaid_days)
                {
                    End(c, v, car, "The rent was not paid");
                    life.TellOwner(c.owner, c.name + " lost " + plate + ": the rent was not paid.");
                }
                else if (v.unpaid > 0)
                {
                    life.TellOwner(c.owner, c.name + " could not pay the rent of " + plate + " (" + v.unpaid + " of " + Rules.rent_unpaid_days + " days).");
                }
            }
        }

        // ---------------------------------------------------------------- on the phone

        private MenuPage VehiclesPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Vehicles", text = "Vans, trucks and tractors of " + c.name + ". Everybody whose role has the box for driving has the key." };
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                VehicleEntry car = life.Cars.Cars()?.FindId(v.car);
                if (car != null)
                {
                    VehicleModelConfig m = ModelOf(car);
                    page.Line(car.saved.plate + ", " + m.FullName + ": " + LifeWorld.PlaceName(VehicleService.PlaceOf(car)) + ", tank " + Mathf.RoundToInt(100f * car.saved.fuel / Mathf.Max(1f, m.fuel_litres)) + "%. "
                        + (v.rent > 0 ? "Rent " + Money.Format(v.rent) + " a day" + (v.unpaid > 0 ? ", NOT PAID for " + v.unpaid + " day(s)" : string.Empty) + "." : "Worth " + Money.Format(VehicleValue(v)) + "."));
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There are none yet. The car dealer rents and sells them.");
            }
            else if (c.May(player.owner, Rights.Spend))
            {
                GiveBackRows(c, page);
            }
            return page.Button("Back", "back");
        }

        private string VehiclesAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            Company c = FromArg(arg);
            if (parts.Length == 3 && parts[0] == "end" && IdOf(parts[1], out long car) && IdOf(parts[2], out long seen))
            {
                return GiveBack(player, c, car, seen);
            }
            life.GoTo(c.May(player.owner, Rights.Office) ? "co:" + c.id : "company");
            return null;
        }
    }
}
