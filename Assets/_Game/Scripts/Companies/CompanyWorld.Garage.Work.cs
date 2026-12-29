using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// The mechanic: which cars wait, standing at the right side of the car, and the bars of the work. Good work uses the parts, does the job and brings the
    /// money in, all in one stored change; bad work only costs time.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const float WorkReach = 2.1f;
        private const float BesideCar = 7f;

        private sealed class Handwork
        {
            public long job;
            public SkillGame game;
        }

        private readonly Dictionary<ulong, Handwork> handwork = new Dictionary<ulong, Handwork>();

        private string ForMechanics(LifePlayer player, string arg)
        {
            Company c = FromArg(arg.Split('.')[0]);
            return c == null || !c.Can(Ability.Repairs) || !c.May(player.owner, Rights.Repair | Rights.Prices) ? "That is not your company." : null;
        }

        /// <summary>The cars with open work at a garage, the longest waiting first.</summary>
        private List<VehicleEntry> CarsWaiting(Company c)
        {
            List<CarJob> all = new List<CarJob>();
            foreach (CarJob j in jobs.Values)
            {
                if (j.company == c.id)
                {
                    all.Add(j);
                }
            }
            all.Sort((a, b) => a.id.CompareTo(b.id));
            List<VehicleEntry> cars = new List<VehicleEntry>();
            for (int i = 0; i < all.Count; i++)
            {
                VehicleEntry car = CarService?.FindId(all[i].car);
                if (car != null && !cars.Contains(car))
                {
                    cars.Add(car);
                }
            }
            return cars;
        }

        // ---------------------------------------------------------------- the page of the garage on the phone

        private MenuPage MechanicPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Garage work at " + c.name };
            page.text = IsMechanic(player, c) ? "Walk up to a car and press F to start on it." : "Start working at the cash register to repair cars.";
            foreach (VehicleEntry car in CarsWaiting(c))
            {
                long sum = 0;
                List<CarJob> open = JobsOn(c.id, car.saved.id);
                for (int i = 0; i < open.Count; i++)
                {
                    sum += open[i].price;
                }
                page.Button(About(car) + ": " + open.Count + (open.Count == 1 ? " job, " : " jobs, ") + Money.Format(sum) + (AtGarage(c, car) ? string.Empty : ", not here now"), "car " + car.saved.id);
            }
            if (page.rows.Count == 0)
            {
                page.Line("No car waits for work.");
            }
            TowRows(page, player, c);
            page.Line("Parts in the storage: " + PartsText(c));
            if (c.May(player.owner, Rights.Prices))
            {
                page.Button("What we ask", "prices");
            }
            return page;
        }

        private static readonly string[] SpareParts = { "tyre", "body_panel", "lamp_set", "car_window", "engine_parts", "paint_can", "tint_film", "body_kit", "exhaust", "engine_kit", "interior_kit" };

        private string PartsText(Company c)
        {
            string text = string.Empty;
            for (int i = 0; i < SpareParts.Length; i++)
            {
                int n = InCrates(c, SpareParts[i]);
                text += n > 0 ? (text.Length > 0 ? ", " : string.Empty) + ItemService.Amount(SpareParts[i], n) : string.Empty;
            }
            return (text.Length > 0 ? text : "nothing") + ". The harbour sells them by the crate.";
        }

        private string MechanicAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            if (act == "prices")
            {
                life.GoTo("cogarageprices:" + c.id);
                return null;
            }
            if (act.StartsWith("car ", StringComparison.Ordinal))
            {
                life.GoTo("carwork:" + c.id + "." + act.Substring(4));
                return null;
            }
            return TowAct(player, c, act);
        }

        private MenuPage GaragePricesPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            GaragePrices p = PricesOf(c);
            MenuPage page = new MenuPage { title = "What " + c.name + " asks", input = "New number, like 3.50 or 110" };
            page.text = "The garage of the town asks " + Workshop.town_percent.ToString("0") + "% of the damage and " + Money.Format(Workshop.town_labour_cents) + " for every job. Parts cost you about "
                + Money.Format(WholesalePrice("tyre")) + " to " + Money.Format(WholesalePrice("engine_kit")) + " each.";
            page.Button("For every job: " + Money.Format(p.labour), "typed labour");
            page.Button("Repairs: " + p.repair.ToString("0") + "% of the damage", "typed repair");
            page.Button("Paint and tuning: " + p.tuning.ToString("0") + "% of the list", "typed tuning");
            page.Button("Fetching a car: " + Money.Format(p.tow), "typed tow");
            return page.Button("Back", "back");
        }

        private string GaragePricesAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            if (!act.StartsWith("typed ", StringComparison.Ordinal))
            {
                life.GoTo("cogarage:" + c.id);
                return null;
            }
            return SetGaragePrice(c, act.Substring(6), typed);
        }

        public string SetGaragePrice(Company c, string what, string typed)
        {
            if (!Money.TryParseEuros((typed ?? string.Empty).Replace("%", string.Empty).Trim(), out long hundredths) || hundredths < 0)
            {
                return "Type a number, like 3.50 or 110.";
            }
            GaragePrices now = PricesOf(c);
            GaragePrices p = new GaragePrices { labour = now.labour, repair = now.repair, tuning = now.tuning, tow = now.tow };
            float percent = Mathf.Round(hundredths / 100f);
            bool isPercent = what == "repair" || what == "tuning";
            if (isPercent && (percent < 50f || percent > 400f) || what == "labour" && hundredths > Workshop.most_labour_cents || what == "tow" && hundredths > Workshop.most_tow_cents)
            {
                return isPercent ? "Between 50 and 400 percent." : "At most " + Money.Format(what == "tow" ? Workshop.most_tow_cents : Workshop.most_labour_cents) + ".";
            }
            switch (what)
            {
                case "labour": p.labour = hundredths; break;
                case "tow": p.tow = hundredths; break;
                case "repair": p.repair = percent; break;
                case "tuning": p.tuning = percent; break;
                default: return null;
            }
            garagePrices[c.id] = p;
            life.Store(new LifeChange().Write(RoadTables.GaragePrices, c.id, p.labour, p.repair, p.tuning, p.tow));
            return "That is what you ask from now on. What was paid already stays as it was.";
        }

        // ---------------------------------------------------------------- working on one car

        /// <summary>F at a car: a mechanic at work gets the list of what has to be done instead of a seat. Null for everybody else.</summary>
        public string WorkInstead(ulong client, VehicleEntry car)
        {
            LifePlayer player = life.Player(client);
            Company c = player != null ? OfDuty(player.duty) : null;
            if (c == null || !IsMechanic(player, c) || JobsOn(c.id, car.saved.id).Count == 0 || !AtGarage(c, car))
            {
                return null;
            }
            life.ShowPage(client, "carwork:" + c.id + "." + car.saved.id);
            return string.Empty;
        }

        private static float YawOf(VehicleEntry car)
        {
            return car.net != null ? car.net.Authority.State.yaw : car.saved.yaw;
        }

        /// <summary>Where a mechanic has to stand for a job.</summary>
        private Vector3 StandAt(VehicleEntry car, string kind)
        {
            return life.Cars.CarAt(car) + Quaternion.Euler(0f, YawOf(car), 0f) * VehicleService.PlaceOn(car, kind);
        }

        private bool StandsAt(LifePlayer player, VehicleEntry car, string kind)
        {
            Vector3? at = life.Where(player.client);
            Vector3 place = StandAt(car, kind);
            return at.HasValue && new Vector2(at.Value.x - place.x, at.Value.z - place.z).magnitude <= WorkReach && Mathf.Abs(at.Value.y - place.y) < 3f;
        }

        /// <summary>Why this mechanic cannot work on this car now, or null.</summary>
        private string WhyNoWork(LifePlayer player, Company c, VehicleEntry car)
        {
            if (!IsMechanic(player, c))
            {
                return "Start working at the cash register first.";
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            Vector3? at = life.Where(player.client);
            Vector3 there = life.Cars.CarAt(car);
            if (!at.HasValue || !AtGarage(c, car) || new Vector2(at.Value.x - there.x, at.Value.z - there.z).magnitude > BesideCar)
            {
                return AtGarage(c, car) ? "Walk up to the car first." : "The car is not at the garage now.";
            }
            return life.Cars.InUse(car) ? "Somebody sits in it. Ask them to get out." : IsTowed(car) ? "It still hangs on the tow truck." : life.Blocked(player.client);
        }

        private bool ReadWork(string arg, out Company c, out VehicleEntry car)
        {
            string[] parts = arg.Split('.');
            c = FromArg(parts[0]);
            car = parts.Length > 1 && IdOf(parts[1], out long id) ? CarService?.FindId(id) : null;
            return c != null && car != null;
        }

        private MenuPage WorkPage(LifePlayer player, string arg)
        {
            if (!ReadWork(arg, out Company c, out VehicleEntry car))
            {
                return new MenuPage { title = "Garage" }.Line("The car is gone.");
            }
            MenuPage page = new MenuPage { title = About(car) };
            string no = WhyNoWork(player, c, car);
            Handwork work = no == null && handwork.TryGetValue(player.client, out Handwork mine) && jobs.TryGetValue(mine.job, out CarJob j) && j.car == car.saved.id && j.company == c.id ? mine : null;
            if (work != null)
            {
                CarJob now = jobs[work.job];
                page.text = JobName(car, now.kind, now.value) + ". Press when the mark is in the green part.";
                work.game.Show(page, "Start", "Now!");
                return page.Button("Stop with this", "leave");
            }
            page.text = no ?? "Choose what you do now. You stand at another side of the car for every job.";
            List<CarJob> open = JobsOn(c.id, car.saved.id);
            for (int i = 0; i < open.Count; i++)
            {
                int need = PartsFor(car, open[i].kind, open[i].value, out string item);
                string text = JobName(car, open[i].kind, open[i].value) + "   " + Money.Format(open[i].price) + (need > 0 ? "\nNeeds " + ItemService.Amount(item, need) + ", " + InCrates(c, item) + " in the storage" : "\nNeeds no part")
                    + ". Stand " + VehicleService.SideOf(VehicleService.PlaceOn(car, open[i].kind)) + ".";
                if (no != null)
                {
                    page.Line(text);
                }
                else
                {
                    page.Button(text, "pick " + open[i].id);
                }
            }
            if (open.Count == 0)
            {
                page.Line("Everything is done. The customer can take the car.");
            }
            if (c.May(player.owner, Rights.Repair) && open.Count > 0)
            {
                page.Button("Refuse the rest, and give the money back", "refuse", true);
            }
            if (car.net != null && CarService.HasKey(player.owner, car.saved.id))
            {
                page.Button("Get in the car", "enter");
            }
            return page.Button("All cars", "back");
        }

        private string WorkAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!ReadWork(arg, out Company c, out VehicleEntry car) || act == "back")
            {
                life.GoTo("cogarage:" + arg.Split('.')[0]);
                return null;
            }
            if (act == "enter")
            {
                life.GoTo(string.Empty);
                return car.net != null ? CarService.TryEnter(car.net, player.client, 0, true) : null;
            }
            if (act == "refuse")
            {
                if (!c.May(player.owner, Rights.Repair))
                {
                    return "You may not refuse work.";
                }
                PayBackAll(j => j.company == c.id && j.car == car.saved.id, c.name + " cannot do the work");
                return "The customer has the money back.";
            }
            if (act == "leave")
            {
                handwork.Remove(player.client);
                return null;
            }
            string no = WhyNoWork(player, c, car);
            if (no != null)
            {
                handwork.Remove(player.client);
                return no;
            }
            return act.StartsWith("pick ", StringComparison.Ordinal) ? Pick(player, c, car, act.Substring(5)) : HandsOn(player, c, car, act);
        }

        private string Pick(LifePlayer player, Company c, VehicleEntry car, string number)
        {
            if (!long.TryParse(number, out long id) || !jobs.TryGetValue(id, out CarJob j) || j.company != c.id || j.car != car.saved.id)
            {
                return "That is done already.";
            }
            string no = WhyNoPart(c, car, j) ?? VehicleService.WhyNotYet(car, j.kind) ?? (StandsAt(player, car, j.kind) ? null : "Stand " + VehicleService.SideOf(VehicleService.PlaceOn(car, j.kind)) + " for this.");
            if (no != null)
            {
                return no;
            }
            GarageRules g = Workshop;
            handwork[player.client] = new Handwork { job = id, game = new SkillGame(life.random, g.work_rounds, g.work_seconds, g.work_best_seconds, g.work_good_seconds, 1f) };
            return null;
        }

        private string WhyNoPart(Company c, VehicleEntry car, CarJob j)
        {
            int need = PartsFor(car, j.kind, j.value, out string item);
            return need > 0 && InCrates(c, item) < need ? "You need " + ItemService.Amount(item, need) + " in the storage crates. The harbour sells them." : null;
        }

        /// <summary>One press on a bar. After the last one the work is good or has to be done again.</summary>
        private string HandsOn(LifePlayer player, Company c, VehicleEntry car, string act)
        {
            if (!handwork.TryGetValue(player.client, out Handwork work) || !jobs.TryGetValue(work.job, out CarJob j) || j.car != car.saved.id || j.company != c.id)
            {
                handwork.Remove(player.client);
                return null;
            }
            if (!StandsAt(player, car, j.kind))
            {
                handwork.Remove(player.client);
                return "You walked away from it. Stand " + VehicleService.SideOf(VehicleService.PlaceOn(car, j.kind)) + ".";
            }
            if (act == "bar")
            {
                work.game.Start(life.Clock());
                return null;
            }
            string words = work.game.Stop(SkillGame.BarOf(act), life.Clock());
            if (words == null || !work.game.Done)
            {
                return words;
            }
            handwork.Remove(player.client);
            if (work.game.Skill * 100f < Workshop.work_least_percent)
            {
                return words + " That is not good enough. No part was used: try it again.";
            }
            return words + " " + FinishJob(player, c, car, j);
        }

        /// <summary>The job is done: parts out of the storage, the money to the garage, and the car really changes.</summary>
        internal string FinishJob(LifePlayer player, Company c, VehicleEntry car, CarJob j)
        {
            string gone = IsRepair(j.kind) ? BrokenThing(car, j.kind).HasValue ? null : "It is whole already." : car.saved.ownerAccountId == j.customer ? null : "The car has another owner now.";
            if (gone != null)
            {
                PayBack(j, gone);
                return gone + " The customer has the money back.";
            }
            string no = WhyNoPart(c, car, j) ?? VehicleService.WhyNotYet(car, j.kind);
            if (no != null)
            {
                return no;
            }
            string what = JobName(car, j.kind, j.value);
            int need = PartsFor(car, j.kind, j.value, out string item);
            LifeChange change = new LifeChange();
            Ready(Escrow);
            Ready(c.Account);
            if (!Move(Escrow, MoneyKind.Bank, c.Account, MoneyKind.Bank, j.price, "Garage: " + car.saved.plate, change))
            {
                return "The money of this job could not be moved. Ask an admin.";
            }
            if (need > 0)
            {
                TakeFromCrates(change, c, item, need, out _);
            }
            Earned(change, c, j.price, 0, false, j.customer, what + ", " + car.saved.plate + " of " + life.NameOf(j.customer));
            jobs.Remove(j.id);
            change.Delete(RoadTables.Jobs, j.id);
            life.Store(change);
            Carry(car, j);
            LifeWorld.Log(life.Person(player.owner).username + " did a job at company " + c.id + ": " + what + ", " + car.saved.plate + ", " + j.price + " cents.");
            int left = JobsOn(c.id, car.saved.id).Count;
            life.TellOwner(j.customer, c.name + ": " + what + " is done." + (left == 0 ? " " + car.saved.plate + " is ready." : string.Empty));
            return "Done. " + Money.Format(j.price) + " came in for " + c.name + "." + (left == 0 ? " The car is ready." : string.Empty);
        }
    }
}
