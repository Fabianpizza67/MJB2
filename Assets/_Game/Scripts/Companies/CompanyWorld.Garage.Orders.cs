using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The customer of a garage: choosing a car that stands there, what has to be done to it, and paying. The same pages for garages of players and that of the town.</summary>
    public sealed partial class CompanyWorld
    {
        private const int MostJobsPerCar = 30;

        /// <summary>"12" (garage), "12.345" (garage and car) or "12.345.t3" (and a part). 0 is the garage of the town.</summary>
        private bool ReadGarage(string arg, out Company c, out VehicleEntry car, out string more)
        {
            string[] parts = arg.Split('.');
            c = null;
            car = null;
            more = parts.Length > 2 ? parts[2] : string.Empty;
            if (!IdOf(parts[0], out long id) || id != 0 && ((c = Find(id)) == null || !c.Can(Ability.Repairs) || c.premises == null))
            {
                return false;
            }
            car = parts.Length > 1 && IdOf(parts[1], out long number) ? CarService?.FindId(number) : null;
            return parts.Length < 2 || car != null;
        }

        private string AtGarageMenu(LifePlayer player, string arg)
        {
            if (!ReadGarage(arg, out Company c, out VehicleEntry car, out _))
            {
                return "That is not here any more.";
            }
            Vector3? at = life.Where(player.client);
            if (c == null ? !life.CanReach(player.client, DeskKind.Garage) : !at.HasValue || ShopFloor.Away(GarageOf(c), at.Value) > Workshop.reach_metres)
            {
                return c == null ? "Walk up to the desk of the garage first." : "Go to the garage first.";
            }
            if (car != null && (!AtGarage(c, car) || !CarService.HasKey(player.owner, car.saved.id) || life.Cars.IsTestCar(car)))
            {
                return "That car of yours is not at the garage.";
            }
            return life.Blocked(player.client);
        }

        private MenuPage GaragePage(LifePlayer player, string arg)
        {
            ReadGarage(arg, out Company c, out _, out _);
            MenuPage page = new MenuPage { title = c == null ? "Garage of the town" : c.name };
            page.text = c == null ? WhyNoTownGarage() ?? "Choose a car that stands in front of the garage." : GarageWorks(c) ? "Choose a car. You pay now, and the mechanic does the work." : "No mechanic is at work now. You can order, but the work starts when somebody is here.";
            List<VehicleEntry> here = CarsAt(c, player);
            for (int i = 0; i < here.Count; i++)
            {
                VehicleService.BrokenOf(here[i], broken);
                page.Button(About(here[i]) + "   " + (broken.Count == 0 ? "nothing is broken" : broken.Count + (broken.Count == 1 ? " thing is broken" : " things are broken")), "car " + here[i].saved.id);
            }
            if (here.Count == 0)
            {
                page.Line("No car of yours stands here. Park within " + Workshop.reach_metres.ToString("0") + " metres of the building, or have it towed with the Tow service app.");
            }
            return page;
        }

        private string GarageAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("car ", StringComparison.Ordinal))
            {
                life.GoTo("carjobs:" + arg.Split('.')[0] + "." + act.Substring(4));
            }
            return null;
        }

        // ---------------------------------------------------------------- one car

        private MenuPage CarJobsPage(LifePlayer player, string arg)
        {
            ReadGarage(arg, out Company c, out VehicleEntry car, out _);
            string garage = c == null ? null : c.name;
            MenuPage page = new MenuPage { title = About(car) };
            string closed = c == null ? WhyNoTownGarage() : null;
            GarageRules g = Workshop;
            page.text = closed ?? (c == null ? "The garage of the town takes " + Mathf.CeilToInt(g.town_job_seconds) + " seconds for every job. Leave the car here."
                : "Every job is done by hand. Work that " + garage + " has not done after " + g.order_hours.ToString("0.#") + " hours is paid back.");
            List<CarJob> open = JobsOn(c?.id ?? 0, car.saved.id);
            for (int i = 0; i < open.Count; i++)
            {
                page.Line("Paid: " + JobName(car, open[i].kind, open[i].value) + "   " + Money.Format(open[i].price) + (c == null && open[i].due > life.Now() ? ", ready in " + Mathf.CeilToInt((float)(open[i].due - life.Now()).TotalSeconds) + " seconds" : string.Empty));
            }
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].customer == player.owner)
                {
                    page.Button("Cancel what is not done yet", "cancel", true);
                    break;
                }
            }
            if (closed != null)
            {
                return page.Button("Back", "back");
            }
            VehicleService.BrokenOf(car, broken);
            List<VehicleService.Broken> all = new List<VehicleService.Broken>(broken);
            long sum = 0;
            long callOut = CallOut(c, car.saved.id);
            int n = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (IsOrdered(car.saved.id, all[i].kind))
                {
                    continue;
                }
                long price = JobPrice(c, car, all[i].kind, 0);
                sum += price;
                n++;
                page.Button("Repair: " + all[i].name + "   " + Money.Format(price + callOut), "do " + all[i].kind + " 0 " + (price + callOut));
            }
            if (n > 1)
            {
                page.Button("Repair everything   " + Money.Format(sum + callOut), "all " + (sum + callOut), true);
            }
            if (n == 0 && open.Count == 0)
            {
                page.Line("Nothing is broken.");
            }
            if (!ModelOf(car).IsTrailer)
            {
                page.Line("Tyres: " + VehicleService.TyresText(car.saved) + ".");
            }
            List<VehicleService.Broken> worn = new List<VehicleService.Broken>();
            VehicleService.WornOf(car, worn);
            for (int i = 0; i < worn.Count; i++)
            {
                if (!IsOrdered(car.saved.id, worn[i].kind))
                {
                    long price = JobPrice(c, car, worn[i].kind, 0);
                    n++;
                    page.Button("Fit " + worn[i].name + "   " + Money.Format(price + callOut), "do " + worn[i].kind + " 0 " + (price + callOut));
                }
            }
            if (callOut > 0 && n > 0)
            {
                page.Line("The first job costs " + Money.Format(callOut) + " more: the call-out.");
            }
            if (car.saved.ownerAccountId == player.owner && CarTuningRules.CanTune(ModelOf(car)))
            {
                string now = VehicleService.Describe(VehicleService.TuningOf(car));
                page.Line("Tuning: " + (now.Length > 0 ? now : "as it left the factory") + ". Colour: " + VehiclePaints.Name(car.saved.paint).ToLowerInvariant() + ".");
                page.Button("Paint and tuning", "tune");
            }
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "paywith");
            return page.Button("Back", "back");
        }

        private string CarJobsAct(LifePlayer player, string arg, string act, string typed)
        {
            ReadGarage(arg, out Company c, out VehicleEntry car, out _);
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "back":
                    life.GoTo(c == null ? "garage" : "cargarage:" + c.id);
                    return null;
                case "paywith":
                    player.payCash = !player.payCash;
                    return null;
                case "tune":
                    life.GoTo("cartune:" + arg);
                    return null;
                case "cancel":
                    PayBackAll(j => j.car == car.saved.id && j.company == (c?.id ?? 0) && j.customer == player.owner, null);
                    return "Cancelled. The money is back in your bank account.";
                case "all": return parts.Length == 2 && long.TryParse(parts[1], out long seen) ? OrderAll(player, c, car, seen) : null;
                case "do": return parts.Length == 4 && int.TryParse(parts[2], out int value) && long.TryParse(parts[3], out long cents) ? OrderJob(player, c, car, parts[1], value, cents) : null;
                default: return null;
            }
        }

        public string OrderJob(LifePlayer player, Company c, VehicleEntry car, string kind, int value, long seen)
        {
            return Order(player, c, car, new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(kind, value) }, seen);
        }

        public string OrderAll(LifePlayer player, Company c, VehicleEntry car, long seen)
        {
            List<KeyValuePair<string, int>> all = new List<KeyValuePair<string, int>>();
            VehicleService.BrokenOf(car, broken);
            for (int i = 0; i < broken.Count; i++)
            {
                if (!IsOrdered(car.saved.id, broken[i].kind))
                {
                    all.Add(new KeyValuePair<string, int>(broken[i].kind, 0));
                }
            }
            return all.Count == 0 ? "Nothing is broken." : Order(player, c, car, all, seen);
        }

        private static bool IsJobKind(string kind)
        {
            return kind == PaintJob || kind == VehicleService.GlassRepair || PartOf(kind) >= 0 || kind.Length == 2 && (kind[0] == 'h' || kind[0] == 'p') && char.IsDigit(kind[1]) || VehicleService.IsTyres(kind);
        }

        /// <summary>Everything together is one payment and one stored change. The money waits apart until each job is done.</summary>
        private string Order(LifePlayer player, Company c, VehicleEntry car, List<KeyValuePair<string, int>> wanted, long seen)
        {
            if (c == null ? !TownGarageWorks : c.frozen || c.closed || c.premises == null)
            {
                return c == null ? WhyNoTownGarage() : "This garage takes no work now.";
            }
            long company = c?.id ?? 0;
            long callOut = CallOut(c, car.saved.id);
            if (JobsOn(company, car.saved.id).Count + wanted.Count > MostJobsPerCar)
            {
                return "That is too much work at once.";
            }
            List<CarJob> made = new List<CarJob>();
            long sum = 0;
            DateTime due = life.Now();
            foreach (CarJob j in JobsOn(company, car.saved.id))
            {
                due = j.due > due ? j.due : due;
            }
            for (int i = 0; i < wanted.Count; i++)
            {
                string kind = wanted[i].Key;
                if (!IsJobKind(kind))
                {
                    return null;
                }
                string no = IsOrdered(car.saved.id, kind) ? "That is ordered already." : WhyNoJob(player, car, kind, wanted[i].Value) ?? MirrorWaits(car, kind, wanted);
                if (no != null)
                {
                    return no;
                }
                due = due.AddSeconds(Workshop.town_job_seconds);
                long price = JobPrice(c, car, kind, wanted[i].Value) + (i == 0 ? callOut : 0);
                sum += price;
                made.Add(new CarJob { id = nextJob++, company = company, car = car.saved.id, customer = player.owner, kind = kind, value = wanted[i].Value, price = price, due = due, until = life.Now().AddHours(Workshop.order_hours) });
            }
            if (sum != seen)
            {
                return "The price has changed. Have another look.";
            }
            LifeChange change = new LifeChange();
            string unpaid = PlayerPays(player, sum, player.payCash, Escrow, "Garage: " + car.saved.plate, change, out _);
            if (unpaid != null)
            {
                return unpaid;
            }
            for (int i = 0; i < made.Count; i++)
            {
                jobs.Add(made[i].id, made[i]);
                Write(change, made[i]);
            }
            life.Store(change);
            if (c == null)
            {
                return "Paid " + Money.Format(sum) + ". Ready in about " + Mathf.CeilToInt((float)(due - life.Now()).TotalSeconds) + " seconds. Leave the car here.";
            }
            TellMechanics(c, "New work: " + About(car) + ", " + made.Count + (made.Count == 1 ? " job" : " jobs") + " for " + Money.Format(sum) + ". Walk up to it and press F.");
            return "Paid " + Money.Format(sum) + ". The mechanic can start.";
        }

        /// <summary>A mirror needs its door: that has to be there, or be ordered before it.</summary>
        private string MirrorWaits(VehicleEntry car, string kind, List<KeyValuePair<string, int>> wanted)
        {
            string no = VehicleService.WhyNotYet(car, kind);
            if (no == null)
            {
                return null;
            }
            string door = "p" + (kind == "p" + VehicleLooseParts.MirrorLeft ? VehicleLooseParts.DoorFrontLeft : VehicleLooseParts.DoorFrontRight);
            return IsOrdered(car.saved.id, door) || wanted.Exists(w => w.Key == door) ? null : no;
        }

        /// <summary>Those at work hear it; when nobody is, the owner does.</summary>
        private void TellMechanics(Company c, string text)
        {
            bool told = false;
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (IsMechanic(life.Players[i], c))
                {
                    life.Tell(life.Players[i].client, text);
                    told = true;
                }
            }
            if (!told)
            {
                life.TellOwner(c.owner, c.name + ": " + text);
            }
            Refresh(c);
        }

        // ---------------------------------------------------------------- paint and tuning

        private MenuPage TunePage(LifePlayer player, string arg)
        {
            ReadGarage(arg, out Company c, out VehicleEntry car, out string more);
            VehicleModelConfig model = ModelOf(car);
            CarTuning now = VehicleService.TuningOf(car);
            MenuPage page = new MenuPage { title = "Paint and tuning: " + car.saved.plate };
            if (more == PaintJob)
            {
                page.text = "The colour is " + VehiclePaints.Name(car.saved.paint).ToLowerInvariant() + ".";
                for (int i = 0; i < VehiclePaints.Count; i++)
                {
                    if (i != car.saved.paint)
                    {
                        ChoiceRow(page, c, car, PaintJob, i, VehiclePaints.Name(i));
                    }
                }
                return page.Button("Back", "back");
            }
            int part = PartOf(more);
            if (part >= 0)
            {
                TuningPart p = (TuningPart)part;
                page.text = CarTuningRules.PartNames[part] + " now: " + CarTuningRules.NameOf(p, now[p]).ToLowerInvariant() + ".";
                for (int i = 0; i < CarTuningRules.Choices(model, p); i++)
                {
                    if (i != now[p] && CarTuningRules.IsAllowed(model, p, i))
                    {
                        ChoiceRow(page, c, car, more, i, CarTuningRules.NameOf(p, i) + ": " + EffectOf(car, now, p, i));
                    }
                }
                return page.Button("Back", "back");
            }
            string illegal = life.WhyIllegal();
            page.text = "You see and feel every change. " + (illegal.Length > 0 ? "Not allowed on the road now: " + illegal + ". The police can write a fine for it." : string.Empty);
            page.Button("Colour: " + VehiclePaints.Name(car.saved.paint).ToLowerInvariant(), "part " + PaintJob);
            for (int i = 0; i < CarTuning.Parts; i++)
            {
                if (CarTuningRules.Choices(model, (TuningPart)i) > 1)
                {
                    page.Button(CarTuningRules.PartNames[i] + ": " + CarTuningRules.NameOf((TuningPart)i, now[(TuningPart)i]).ToLowerInvariant(), "part t" + i);
                }
            }
            return page.Button("Back", "back");
        }

        private void ChoiceRow(MenuPage page, Company c, VehicleEntry car, string kind, int value, string text)
        {
            long price = JobPrice(c, car, kind, value) + CallOut(c, car.saved.id);
            if (IsOrdered(car.saved.id, kind))
            {
                page.Line(text);
                return;
            }
            page.Button(text + "   " + Money.Format(price), "do " + kind + " " + value + " " + price, true);
        }

        /// <summary>What a step does, in words, worked out from the numbers that the car really drives with.</summary>
        private string EffectOf(VehicleEntry car, CarTuning now, TuningPart part, int value)
        {
            CarTuning next = now;
            next[part] = (byte)value;
            VehicleTuning before = VehicleService.NumbersOf(car, now);
            VehicleTuning after = VehicleService.NumbersOf(car, next);
            TuningConfig t = VehicleConfigStore.Current.tuning;
            switch (part)
            {
                case TuningPart.Spoiler:
                case TuningPart.Splitter:
                    int kilos = CarTuningRules.DownforceKilograms(after, 180f) - CarTuningRules.DownforceKilograms(before, 180f);
                    return kilos == 0 ? "only looks" : (kilos > 0 ? "+" : string.Empty) + kilos + " kg pressed on the road at 180 km/h, a little more drag";
                case TuningPart.Skirts: return value == 0 ? "off" : "lower along the side, a little less drag";
                case TuningPart.Engine:
                    return value == 0 ? "the engine of the factory" : "+" + TuningConfig.Step(t.engine_power_percent, value).ToString("0.#") + "% power, +" + TuningConfig.Step(t.engine_top_speed_percent, value).ToString("0.#") + "% top speed, "
                        + TuningConfig.Step(t.engine_use_percent, value).ToString("0.#") + "% more fuel";
                case TuningPart.Exhaust: return (value == 0 ? "quiet" : value == CarTuning.ExhaustSport ? "a deeper sound" : "very loud") + Illegal(life.IsIllegal(part, value));
                case TuningPart.Windows: return (value == 0 ? "clear glass" : value == CarTuning.WindowsLight ? "a little darker" : "nobody can look in") + Illegal(life.IsIllegal(part, value));
                default: return value == 0 ? "as it was" : value == CarTuning.InteriorRace ? t.race_interior_weight_percent.ToString("0.#") + "% lighter, hard and plain" : "better materials to choose from on the screen of the car";
            }
        }

        private static string Illegal(bool yes)
        {
            return yes ? ". NOT ALLOWED on the road" : string.Empty;
        }

        private string TuneAct(LifePlayer player, string arg, string act, string typed)
        {
            ReadGarage(arg, out Company c, out VehicleEntry car, out string more);
            string[] keys = arg.Split('.');
            string[] parts = act.Split(' ');
            if (parts[0] == "part" && parts.Length == 2)
            {
                life.GoTo("cartune:" + keys[0] + "." + keys[1] + "." + parts[1]);
                return null;
            }
            if (parts[0] == "do" && parts.Length == 4 && int.TryParse(parts[2], out int value) && long.TryParse(parts[3], out long cents))
            {
                int before = jobs.Count;
                string answer = OrderJob(player, c, car, parts[1], value, cents);
                if (jobs.Count > before)
                {
                    life.GoTo("carjobs:" + keys[0] + "." + keys[1]);
                }
                return answer;
            }
            life.GoTo((more.Length > 0 ? "cartune:" : "carjobs:") + keys[0] + "." + keys[1]);
            return null;
        }
    }
}
