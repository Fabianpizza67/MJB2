using System;
using System.Collections.Generic;
using CityGame.CarTrade;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>The freight board at the harbour office: what hangs on it, choosing how to drive it, and taking a job.</summary>
    public sealed partial class HaulWorld
    {
        /// <summary>How somebody wants to drive the job they look at.</summary>
        public sealed class Choice
        {
            public int offer;

            /// <summary>For this company, 0 for themselves.</summary>
            public long company;
            public bool hireTruck;

            /// <summary>The own trailer, 0 to hire one.</summary>
            public long trailer;
            public bool overload;
        }

        private readonly List<HaulOffer> offers = new List<HaulOffer>();
        private readonly Dictionary<long, Choice> choices = new Dictionary<long, Choice>();
        private int nextOffer = 1;

        public IReadOnlyList<HaulOffer> Offers => offers;

        private void AddBoardMenus()
        {
            life.AddMenu("haulboard", AtBoard, BoardPage, BoardAct);
            life.AddMenu("hauloffer", AtBoard, OfferPage, OfferAct);
        }

        private string AtBoard(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.HarbourDesk) || life.CanReach(player.client, DeskKind.Wholesale) ? life.Blocked(player.client) : "Walk up to the desk of the harbour office first.";
        }

        /// <summary>Keeps the board full, with a bit of everything.</summary>
        private void OfferSecond()
        {
            double now = life.Clock();
            offers.RemoveAll(o => now > o.until);
            while (offers.Count < Rules.offers)
            {
                offers.Add(MakeOffer(offers.Count, now));
            }
        }

        private HaulOffer MakeOffer(int at, double now)
        {
            HaulCargo[] all = Rules.cargos;
            // The kinds of load take turns, so there is always something for every trailer.
            HaulCargo cargo = all[(nextOffer + at) % all.Length];
            List<HaulPlace> fits = new List<HaulPlace>();
            foreach (HaulPlace p in HaulPlaces.All)
            {
                if (p.bodies.Contains(cargo.body))
                {
                    fits.Add(p);
                }
            }
            HaulPlace place = fits.Count > 0 ? fits[life.random.Next(fits.Count)] : HaulPlaces.All[0];
            return new HaulOffer { id = nextOffer++, cargo = cargo, place = place, km = HaulPlaces.Km(place), until = now + Rules.offer_minutes * 60d * (0.6d + 0.8d * life.random.NextDouble()) };
        }

        private static string BodyName(string body)
        {
            return body == "fridge" ? "trailer that cools" : body == "flat" ? "flat trailer" : body == "tank" ? "tank trailer" : "closed trailer";
        }

        private static string Km(float km)
        {
            return km.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        // ---------------------------------------------------------------- the pages

        private MenuPage BoardPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Freight board" };
            HaulJob mine = JobOf(player.owner);
            if (mine != null)
            {
                page.text = mine.What + " to " + mine.place.name + ", " + mine.Size + ". Pay: " + Money.Format(mine.pay) + ", deposit " + Money.Format(mine.deposit) + ".";
                VehicleEntry trailer = Vehicle(mine.trailer);
                if (trailer != null)
                {
                    page.Line(TextOf(mine, trailer, player, out _, out _));
                }
                if (mine.Stolen)
                {
                    double wait = Rules.fetch_minutes - (life.Now() - (mine.stolenAt ?? life.Now())).TotalMinutes;
                    page.Line(wait > 0d ? "The harbour can send somebody for the trailer in " + Math.Ceiling(wait) + " minutes." : "The harbour knows where the trailer is.");
                    if (wait <= 0d)
                    {
                        page.Button("Have the trailer brought back to the yard", "back");
                    }
                }
                page.Button(mine.loaded == 0 ? "Give the job back (you get the deposit back)" : "Give up (the harbour keeps the deposit)", "stop", true);
                return page.Button("Back", "close");
            }
            page.text = "Loads that have to go today. You load them on the truck yard north of the quay. " + LeftToday(player.owner);
            if (Rules.jobs_need_licence && !HasLicence(player.owner))
            {
                page.Line("You need a truck licence for these. The driving school on the Havenweg gives the course.");
            }
            for (int i = 0; i < offers.Count; i++)
            {
                HaulOffer o = offers[i];
                page.Button(Capital(o.cargo.name) + " to " + o.place.name + ", " + Km(o.km) + "   " + Money.Format(Rules.Pay(o.cargo, o.km, false)), "offer " + o.id);
            }
            page.Button("Orders of companies that look for a driver", "deliveries");
            return page.Button("Back", "back");
        }

        private string BoardAct(LifePlayer player, string arg, string act, string typed)
        {
            HaulJob mine = JobOf(player.owner);
            switch (act)
            {
                case "stop": return mine != null ? GiveUp(mine) : null;
                case "back":
                    if (mine != null)
                    {
                        return FetchBack(mine);
                    }
                    life.GoTo("port");
                    return null;
                case "deliveries":
                    life.GoTo("deliveries");
                    return null;
                case "close":
                    life.GoTo("port");
                    return null;
            }
            if (act.StartsWith("offer ", StringComparison.Ordinal) && int.TryParse(act.Substring(6), out int id))
            {
                life.GoTo("hauloffer:" + id);
            }
            return null;
        }

        private static string Capital(string text)
        {
            return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }

        /// <summary>What somebody chose for this offer; at first a hired truck and trailer, or their own when they have them.</summary>
        public Choice ChoiceOf(LifePlayer player, HaulOffer offer)
        {
            if (!choices.TryGetValue(player.owner, out Choice c) || c.offer != offer.id)
            {
                long company = c != null ? c.company : 0;
                c = new Choice { offer = offer.id, company = company };
                choices[player.owner] = c;
                Fit(player, offer, c);
            }
            return c;
        }

        private void Fit(LifePlayer player, HaulOffer offer, Choice c)
        {
            if (c.company != 0 && !MayDriveFor(player.owner, c.company))
            {
                c.company = 0;
            }
            List<VehicleEntry> own = OwnTrailers(player.owner, c.company, offer.cargo.body);
            c.trailer = own.Count > 0 ? own[0].saved.id : 0;
            c.hireTruck = !OwnTruck(player.owner, c.company);
        }

        private bool MayDriveFor(long owner, long company)
        {
            Company c = Companies.Find(company);
            return c != null && !c.closed && !c.frozen && c.May(owner, Rights.Drive);
        }

        private bool Belongs(VehicleEntry car, long owner, long company)
        {
            return company != 0 ? Companies.CompanyOfVehicle(car.saved.id)?.id == company : car.saved.ownerAccountId == owner && Companies.CompanyOfVehicle(car.saved.id) == null;
        }

        private bool OwnTruck(long owner, long company)
        {
            foreach (VehicleEntry car in Cars.Entries)
            {
                if (ModelOf(car).IsSemi && Belongs(car, owner, company))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The own trailers of this kind (or those of the company) that are free.</summary>
        private List<VehicleEntry> OwnTrailers(long owner, long company, string body)
        {
            List<VehicleEntry> list = new List<VehicleEntry>();
            foreach (VehicleEntry car in Cars.Entries)
            {
                if (ModelOf(car).IsTrailer && ModelOf(car).body == body && Belongs(car, owner, company) && Cars.HasKey(owner, car.saved.id) && JobWith(car.saved.id) == null
                    && !life.Cars.Theft.IsAway(car.saved.id))
                {
                    list.Add(car);
                }
            }
            return list;
        }

        private MenuPage OfferPage(LifePlayer player, string arg)
        {
            HaulOffer o = OfferOf(arg);
            MenuPage page = new MenuPage { title = "Freight job" };
            if (o == null || JobOf(player.owner) != null)
            {
                return page.Line(o == null ? "Somebody was faster, or it went with another truck." : "You have a job already.").Button("Back", "back");
            }
            Choice c = ChoiceOf(player, o);
            float kg = o.cargo.units * o.cargo.unit_kg * (c.overload ? 1f + Rules.overload_percent / 100f : 1f);
            long pay = Rules.Pay(o.cargo, o.km, c.overload);
            page.title = Capital(o.cargo.name);
            page.text = "To " + o.place.name + ", " + Km(o.km) + ". " + (o.cargo.look >= 3 ? string.Empty : o.cargo.units + " pallets, ") + HaulJob.Tons(kg) + ", in a " + BodyName(o.cargo.body) + ". "
                + Mathf.CeilToInt(Rules.Seconds(o.km) / 60f) + " minutes. " + HowToLoad(o.cargo, kg);
            page.Line("Pay: " + Money.Format(pay) + ". Later or damaged is less. " + LeftToday(c.company != 0 ? HaulTables.Company(c.company) : player.owner));
            List<Company> mine = Companies.With(player.owner, Rights.Drive);
            if (mine.Count > 0)
            {
                page.Button("For: " + (c.company != 0 ? Companies.Find(c.company).name : "yourself"), "who");
            }
            HaulRent waits = WaitingRent(player.owner, m => m.IsSemi);
            page.Button("Truck: " + (!c.hireTruck ? "your own" : (waits != null ? "the hired one you have, " : "hire one, ") + Money.Format(Rules.rent_truck_cents)), "truck");
            VehicleEntry own = Vehicle(c.trailer);
            page.Button("Trailer: " + (own != null ? own.saved.plate + " of " + (c.company != 0 ? "the company" : "yourself") : "hire one, " + Money.Format(Rules.rent_trailer_cents)), "trailer");
            if (Rules.overload_percent > 0f && Rules.overload_pay_percent > 0f)
            {
                page.Button("Weight: " + (c.overload ? "too heavy, " + Rules.overload_pay_percent.ToString("0") + "% more pay. The scales in the road and the police fine that" : "as the law says"), "heavy");
            }
            page.Line("Now you pay a deposit of " + Money.Format(Rules.Deposit(pay)) + " (back when it arrives whole)" + (RentOf(c) > 0 ? " and " + Money.Format(RentOf(c)) + " for hiring" : string.Empty) + ", from the bank account"
                + (c.company != 0 ? " of the company." : "."));
            page.Button("Take the job", "take " + (Rules.Deposit(pay) + RentOf(c)), true);
            return page.Button("Back", "back");
        }

        private static string HowToLoad(HaulCargo cargo, float kg)
        {
            switch (cargo.look)
            {
                case 3: return "The crane puts it on the trailer.";
                case 4: return "The forklift of the yard, or the crane, puts it on the trailer.";
                case 5: return "It goes in and out through a hose.";
                case 2: return "You load it with a pallet truck. Switch on the cooling, or it goes bad.";
                default: return "You load it with a pallet truck.";
            }
        }

        private long RentOf(Choice c)
        {
            return (c.hireTruck ? Rules.rent_truck_cents : 0) + (c.trailer == 0 ? Rules.rent_trailer_cents : 0);
        }

        private HaulOffer OfferOf(string arg)
        {
            return int.TryParse(arg, out int id) ? offers.Find(o => o.id == id) : null;
        }

        private string OfferAct(LifePlayer player, string arg, string act, string typed)
        {
            HaulOffer o = OfferOf(arg);
            if (act == "back" || o == null || JobOf(player.owner) != null)
            {
                life.GoTo("haulboard");
                return null;
            }
            Choice c = ChoiceOf(player, o);
            switch (act)
            {
                case "who":
                    List<Company> mine = Companies.With(player.owner, Rights.Drive);
                    int at = mine.FindIndex(x => x.id == c.company);
                    c.company = at + 1 < mine.Count ? mine[at + 1].id : 0;
                    Fit(player, o, c);
                    return null;
                case "truck":
                    c.hireTruck = !c.hireTruck;
                    return null;
                case "trailer":
                    List<VehicleEntry> own = OwnTrailers(player.owner, c.company, o.cargo.body);
                    int now = own.FindIndex(x => x.saved.id == c.trailer);
                    c.trailer = now + 1 < own.Count ? own[now + 1].saved.id : 0;
                    return own.Count == 0 ? "There is no " + BodyName(o.cargo.body) + " of your own that is free." : null;
                case "heavy":
                    c.overload = !c.overload && Rules.overload_percent > 0f;
                    return null;
            }
            return act.StartsWith("take ", StringComparison.Ordinal) && long.TryParse(act.Substring(5), out long seen) ? Take(player, o, c, seen) : null;
        }

        // ---------------------------------------------------------------- taking it

        /// <summary>Everything at once: the deposit, the rent, the hired vehicles and the job.</summary>
        public string Take(LifePlayer player, HaulOffer o, Choice c, long seen)
        {
            string no = life.Blocked(player.client) ?? WhyNotTake(player, o, c);
            if (no != null)
            {
                return no;
            }
            long pay = Rules.Pay(o.cargo, o.km, c.overload);
            long deposit = Rules.Deposit(pay);
            long rent = RentOf(c);
            if (seen != deposit + rent)
            {
                return "That costs " + Money.Format(deposit + rent) + " now. Look again.";
            }
            string account = c.company != 0 ? Companies.Find(c.company).Account : life.WalletOf(player.client);
            CompanyWorld.Ready(CompanyWorld.Escrow);
            if (Wallets.Service.GetBank(account) < deposit + rent)
            {
                return "There is not " + Money.Format(deposit + rent) + " in the " + (c.company != 0 ? "account of the company." : "bank account.");
            }
            HaulRent oldTruck = c.hireTruck ? WaitingRent(player.owner, m => m.IsSemi) : null;
            HaulRent oldTrailer = c.trailer == 0 ? WaitingRent(player.owner, m => m.IsTrailer && m.body == o.cargo.body) : null;
            Vector4 truckAt = default;
            Vector4 trailerAt = default;
            if (c.hireTruck && oldTruck == null && !life.Cars.FreeTruckPlace(false, out truckAt) || c.trailer == 0 && oldTrailer == null && !life.Cars.FreeTruckPlace(true, out trailerAt))
            {
                return "The truck yard is full now. Try again in a moment.";
            }
            LifeChange change = new LifeChange();
            HaulJob j = new HaulJob
            {
                id = nextJob++, owner = player.owner, company = c.company, cargo = o.cargo, place = o.place, km = o.km, overload = c.overload, pay = pay, deposit = deposit,
                units = o.cargo.look == 5 ? HaulJob.TankParts : o.cargo.units, secondsLeft = Rules.Seconds(o.km), seenAt = life.Now(), takenAt = life.Now(), saveIn = SaveEvery
            };
            j.unitKg = o.cargo.unit_kg * o.cargo.units / j.units * (c.overload ? 1f + Rules.overload_percent / 100f : 1f);
            string reason = "Freight job: " + o.cargo.name;
            if (!CompanyWorld.Move(account, MoneyKind.Bank, CompanyWorld.Escrow, MoneyKind.Bank, deposit, reason + ", deposit", change)
                || !CompanyWorld.Move(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, rent, reason + ", hire", change))
            {
                // Nothing was taken when the first failed; the second cannot, the balance was looked at above.
                life.Store(change);
                return "The bank does not answer. Try again later.";
            }
            if (c.hireTruck)
            {
                Hire(j, "astrel_titan", oldTruck, truckAt, Rules.rent_truck_cents, change);
            }
            j.trailer = c.trailer != 0 ? c.trailer : Hire(j, "trailer_" + o.cargo.body, oldTrailer, trailerAt, Rules.rent_trailer_cents, change).saved.id;
            VehicleEntry trailer = Vehicle(j.trailer);
            j.health = HealthOf(trailer);
            Companies.BookFreight(change, j.company, "freight", -(deposit + rent), player.owner, reason + ", deposit and hire");
            Log(change, "taken", j, 0, deposit + rent, o.cargo.name + " to " + o.place.id + (c.overload ? ", too heavy" : string.Empty));
            jobs.Add(j);
            Write(change, j);
            life.Store(change);
            offers.Remove(o);
            choices.Remove(player.owner);
            life.GoTo(string.Empty);
            life.Notify(player.owner, LifeView.Task);
            return "The job is yours. The trailer is " + trailer.saved.plate + (c.hireTruck ? ", and a truck waits on the yard; you have the keys." : ".") + " The marker shows where to go.";
        }

        private string WhyNotTake(LifePlayer player, HaulOffer o, Choice c)
        {
            if (JobOf(player.owner) != null)
            {
                return "You have a job already.";
            }
            if (!offers.Contains(o))
            {
                return "Somebody was faster.";
            }
            if (Rules.jobs_need_licence && !HasLicence(player.owner))
            {
                return "You need a truck licence for that. The driving school gives the course.";
            }
            if (TestOf(player.owner) != null)
            {
                return "First finish your driving test.";
            }
            if (c.company != 0 && !MayDriveFor(player.owner, c.company))
            {
                return "You do not drive for that company.";
            }
            if (RoomToday(c.company != 0 ? HaulTables.Company(c.company) : player.owner) <= 0)
            {
                return "That is enough for today. The harbour gives others a turn; there is work again tomorrow.";
            }
            if (!c.hireTruck && !OwnTruck(player.owner, c.company))
            {
                return "You have no truck. Hire one, or buy one at the car dealer.";
            }
            if (c.trailer != 0)
            {
                VehicleEntry own = OwnTrailers(player.owner, c.company, o.cargo.body).Find(x => x.saved.id == c.trailer);
                if (own == null)
                {
                    return "That trailer is not free.";
                }
                if (life.Freight.InVehicle(c.trailer) > 0)
                {
                    return "There are crates in that trailer. Take them out first.";
                }
            }
            return null;
        }
    }
}
