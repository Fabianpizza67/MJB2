using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What somebody does with police gear in the hand, the menu for people and cars close by, and the police tablet.</summary>
    public sealed partial class LifeWorld
    {
        private const float BatonReach = 2.2f;
        private const float RadarReach = 90f;
        private const float RadarFresh = 180f;

        /// <summary>Who somebody aims at within some metres with nothing in between, or ulong.MaxValue. Replaceable for the self-tests.</summary>
        public Func<ulong, float, ulong> PersonAimedAt = LifeAim.Person;
        public Func<ulong, float, VehicleEntry> CarAimedAt = LifeAim.Car;
        public Func<ulong, VehicleEntry> CarNear = LifeAim.CarNear;

        partial void UseGear(LifePlayer player, ItemDef held, ref string answer)
        {
            if (Clock() < player.gearReadyAt)
            {
                return;
            }
            switch (held.id)
            {
                case Life.Items.Handcuffs:
                    LifePlayer near = Player(InFrontOf(player.client));
                    answer = player.duty != Jobs.Police ? "Only the police use these." : near == null ? "Nobody is standing in front of you." : Cuff(player, near);
                    break;
                case Life.Items.Taser:
                    player.gearReadyAt = Clock() + config.law.taser_wait_seconds;
                    Act(player);
                    Hit(player, PersonAimedAt(player.client, config.law.taser_range), 2, 2f, "taser", ref answer);
                    break;
                case Life.Items.Baton:
                    player.gearReadyAt = Clock() + 0.7d;
                    Act(player);
                    Hit(player, PersonAimedAt(player.client, BatonReach), 1, 8f, "baton", ref answer);
                    break;
                case Life.Items.Pistol:
                    Shoot(player, ref answer);
                    break;
                case Life.Items.Radar:
                    Measure(player, ref answer);
                    break;
                case Life.Items.FirstAidKit:
                case Life.Items.Bandage:
                case Life.Items.Pills:
                    player.gearReadyAt = Clock() + 2d;
                    answer = Medical.UseHeld(player, held);
                    break;
                case CityGame.Drugs.DrugBook.Tent:
                case CityGame.Drugs.DrugBook.Table:
                    player.gearReadyAt = Clock() + 1d;
                    answer = Drugs.PutDown(player, held);
                    break;
                default:
                    if (CityGame.Drugs.DrugBook.Portion(held) != null)
                    {
                        player.gearReadyAt = Clock() + 2d;
                        answer = Drugs.Use(player, held);
                    }
                    break;
            }
        }

        /// <summary>One stroke or shock. The taser counts for two strokes, and two strokes within a few seconds knock somebody down.</summary>
        private void Hit(LifePlayer player, ulong at, int strokes, float damage, string cause, ref string answer)
        {
            LifePlayer target = Player(at);
            if (target == null && HitTown(player, cause == "taser" ? config.law.taser_range : BatonReach, cause))
            {
                return;
            }
            if (target == null && Medical.HitAbsent(player, cause == "taser" ? config.law.taser_range : BatonReach))
            {
                return;
            }
            if (target == null || Collapsed(at) || IsDetained(target.owner))
            {
                return;
            }
            target.strokes = Clock() < target.strokesUntil ? target.strokes + strokes : strokes;
            target.strokesUntil = Clock() + 6d;
            if (target.strokes >= 2)
            {
                target.strokes = 0;
                target.downUntil = Clock() + config.law.knockout_seconds;
                target.handsUp = false;
                target.heldSlot = -1;
                target.crate = false;
                target.doing = null;
                Tell(target.client, "You are knocked down.");
            }
            ShowStatus(target);
            Hurt(at, damage, cause);
            if (player.duty != Jobs.Police)
            {
                WriteCrime("assault", Where(player.client), player.owner, target.owner, cause);
            }
        }

        private void Shoot(LifePlayer player, ref string answer)
        {
            LifeChange change = new LifeChange();
            if (!Items.PackOf(player.owner).Take(Life.Items.Ammo, 1, change))
            {
                player.gearReadyAt = Clock() + 0.5d;
                answer = "Click. No more rounds.";
                return;
            }
            player.gearReadyAt = Clock() + 0.45d;
            Items.Done(player.owner, change);
            Act(player);
            LifePlayer target = Player(PersonAimedAt(player.client, config.law.gun_range));
            if (Clock() > player.shotNoteAt || target != null)
            {
                player.shotNoteAt = Clock() + 20d;
                WriteCrime("shots", Where(player.client), player.owner, target != null ? target.owner : 0, player.duty == Jobs.Police ? "by an officer at work" : "with a stolen gun");
                if (player.duty != Jobs.Police)
                {
                    AlertPolice("Shots fired at " + PlaceName(Where(player.client)) + ".");
                }
            }
            if (target == null)
            {
                if (!HitTown(player, config.law.gun_range, "a gunshot"))
                {
                    Medical.HitAbsent(player, config.law.gun_range);
                }
            }
            else if (!IsDetained(target.owner))
            {
                Hurt(target.client, config.law.gun_damage, "a gunshot");
            }
        }

        private void Measure(LifePlayer player, ref string answer)
        {
            if (player.duty != Jobs.Police)
            {
                answer = "Only the police use this.";
                return;
            }
            player.gearReadyAt = Clock() + 1d;
            VehicleEntry car = CarAimedAt(player.client, RadarReach);
            if (car == null || car.net == null)
            {
                answer = "No car in sight.";
                return;
            }
            Vector3 at = car.net.transform.position;
            float kmh = car.net.Authority.State.SpeedKmh;
            int limit = SpeedZones.City.LimitAt(at.x, at.z);
            answer = Measured(player, car.saved.id, car.saved.plate, kmh, limit);
        }

        public string Measured(LifePlayer player, long car, string plate, float kmh, int limit)
        {
            string text = plate + ": " + Mathf.RoundToInt(kmh) + " km/h" + (limit > 0 ? ", " + limit + " is allowed." : ".");
            if (limit > 0 && SpeedingCents(kmh, limit) > 0)
            {
                player.radar = new RadarNote { car = car, plate = plate, kmh = kmh, limit = limit, at = Clock() };
                return text + " Too fast! Open the menu for people to write the fine.";
            }
            return text;
        }

        // ---------------------------------------------------------------- people and cars close by

        private void AddPoliceMenus()
        {
            AddMenu("person", (p, a) => Blocked(p.client), PersonPage, PersonAct);
            AddMenu("fine", CheckPolice, FinePage, FineAct);
            AddMenu("plate", CheckPolice, PlatePage, PlateAct);
            AddMenu("file", CheckPolice, FilePage, FileAct);
            AddMenu("frame", CheckPolice, (p, a) => Bikes.FramePage(p, a), (p, a, act, t) => Bikes.FrameAct(p, a, act));
            AddMenu("tablet", null, TabletPage, TabletAct);
        }

        private string CheckPolice(LifePlayer player, string arg)
        {
            return player.duty == Jobs.Police ? Blocked(player.client) : "Only for police officers at work.";
        }

        /// <summary>The person an act is about: still in front, or led by this officer.</summary>
        private LifePlayer Close(LifePlayer player, string owner)
        {
            LifePlayer target = long.TryParse(owner, out long id) ? Player(ClientOf(id)) : null;
            return target != null && target != player && (target.escortedBy == player.client || InFrontOf(player.client) == target.client) ? target : null;
        }

        private MenuPage PersonPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Close to you" };
            bool police = player.duty == Jobs.Police;
            LifePlayer near = Player(InFrontOf(player.client));
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer p = list[i];
                if (p == player || p != near && p.escortedBy != player.client)
                {
                    continue;
                }
                string who = police ? NameOf(p.owner) : "this person";
                string id = " " + p.owner;
                if (police)
                {
                    page.Line(NameOf(p.owner) + ", citizen " + Person(p.owner).citizen + (IsWanted(p.owner) ? ". WANTED for an unpaid fine." : "."));
                    if (!p.cuffed)
                    {
                        page.Button("Handcuff " + who, "cuff" + id);
                    }
                    else
                    {
                        page.Button(p.escortedBy == player.client ? "Stop leading " + who : "Lead " + who + " along", "lead" + id);
                        page.Button("Put " + who + " in the car close by", "seat" + id);
                        page.Button("Take police equipment from " + who, "search" + id);
                        page.Button("Take the handcuffs off", "uncuff" + id);
                    }
                    page.Button("Write a fine for " + who, "fine" + id);
                    page.Button("Look at the file of " + who, "file" + id);
                }
                else
                {
                    page.Line("Somebody is standing in front of you.");
                }
                if (player.duty.Length == 0)
                {
                    page.Button("Pick their pocket (from behind)", "steal" + id);
                }
            }
            AddRescues(player, page);
            Medical.PersonRows(player, page);
            Drugs.PersonRows(player, page);
            VehicleEntry car = CarNear(player.client);
            if (car != null)
            {
                page.Line("Car " + car.saved.plate + (police && stolen.ContainsKey(car.saved.id) ? ". STOLEN." : "."));
                if (police)
                {
                    page.Button("Look up " + car.saved.plate, "plate " + car.saved.plate);
                    page.Button("Let somebody in handcuffs get out", "out " + car.saved.plate);
                }
                else
                {
                    Cars.Theft.Rows(player, car, page);
                }
            }
            if (police && player.radar != null && Clock() - player.radar.at < RadarFresh)
            {
                RadarNote r = player.radar;
                page.Button("Fine " + r.plate + ": " + Mathf.RoundToInt(r.kmh) + " where " + r.limit + " is allowed, " + Money.Format(SpeedingCents(r.kmh, r.limit)), "radar", true);
            }
            if (page.rows.Count == 0)
            {
                page.text = "There is nobody in front of you, and no car close by.";
            }
            return page;
        }

        private string PersonAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(new[] { ' ' }, 2);
            string rest = parts.Length > 1 ? parts[1] : string.Empty;
            bool police = player.duty == Jobs.Police;
            switch (parts[0])
            {
                case "med":
                    return Medical.PersonAct(player, rest);
                case "drug":
                    return Drugs.PersonAct(player, rest);
                case "rescue":
                    return Rescue(player, rest);
                case "smash":
                    return Cars.Theft.Smash(player, rest);
                case "steal":
                    LifePlayer victim = Close(player, rest);
                    if (victim == null)
                    {
                        return "They are too far away.";
                    }
                    goTo = string.Empty;
                    return StartStealing(player, victim);
            }
            if (!police)
            {
                return null;
            }
            switch (parts[0])
            {
                case "plate":
                    goTo = "plate:" + rest;
                    return null;
                case "out":
                    return TakeOut(player, rest);
                case "radar":
                    return FineByRadar(player);
            }
            LifePlayer target = Close(player, rest);
            if (target == null)
            {
                return "They are too far away.";
            }
            switch (parts[0])
            {
                case "cuff": return Cuff(player, target);
                case "uncuff":
                    TakeCuffsOff(target, true);
                    return "The handcuffs are off.";
                case "lead":
                    if (target.escortedBy == player.client)
                    {
                        StopLeading(target, true);
                        return "They stay here.";
                    }
                    return target.Led ? "Somebody else is leading them." : Lead(player, target);
                case "seat": return target.cuffed ? PutIn(player, target) : "Handcuff them first.";
                case "search":
                    if (!target.cuffed)
                    {
                        return "Handcuff them first.";
                    }
                    LifeChange change = new LifeChange();
                    int n = TakePoliceThings(target.owner, change);
                    Items.Done(target.owner, change);
                    return n == 0 ? "They have no police equipment." : "Taken: " + n + " thing(s). They go back to the station.";
                case "fine":
                    goTo = "fine:" + target.owner;
                    return null;
                case "file":
                    goTo = "file:" + target.owner;
                    return null;
                default: return null;
            }
        }

        private string FineByRadar(LifePlayer officer)
        {
            RadarNote r = officer.radar;
            officer.radar = null;
            VehicleEntry car = r != null && VehicleService.Exists ? VehicleService.Current.FindId(r.car) : null;
            if (car == null || Clock() - r.at > RadarFresh)
            {
                return "That measurement is too old.";
            }
            if (car.saved.ownerAccountId == 0)
            {
                return "This car is not registered to anybody.";
            }
            GiveFine(car.saved.ownerAccountId, "speeding", SpeedingCents(r.kmh, r.limit), PlaceName(Where(officer.client)) + ", " + r.plate, NameOf(officer.owner));
            return "The owner of " + r.plate + " got the fine.";
        }

        // ---------------------------------------------------------------- writing a fine: "owner" or "owner.plate"

        private MenuPage FinePage(LifePlayer player, string arg)
        {
            string[] parts = arg.Split('.');
            long.TryParse(parts[0], out long owner);
            MenuPage page = new MenuPage { title = "Fine for " + NameOf(owner), text = parts.Length > 1 ? "As the owner of " + parts[1] + "." : "What for?" };
            foreach (OffenceEntry offence in config.law.offences)
            {
                if (offence.cents > 0)
                {
                    page.Button(offence.name + ", " + Money.Format(offence.cents), "give " + offence.id, true);
                }
            }
            return page;
        }

        private string FineAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            OffenceEntry offence = act.StartsWith("give ", StringComparison.Ordinal) ? config.Offence(act.Substring(5)) : null;
            if (offence == null || offence.cents <= 0 || !long.TryParse(parts[0], out long owner) || !people.ContainsKey(owner))
            {
                return null;
            }
            if (owner == player.owner)
            {
                return "You cannot fine yourself.";
            }
            string plate = parts.Length > 1 ? parts[1] : null;
            if (plate == null && Close(player, parts[0]) == null)
            {
                return "They are too far away.";
            }
            if (plate != null && VehicleService.Current.FindPlate(plate)?.saved.ownerAccountId != owner)
            {
                return "That plate belongs to somebody else.";
            }
            if (fines.FindAll(f => f.owner == owner && f.at > Now().AddMinutes(-10)).Count >= 5 || fines.Exists(f => f.owner == owner && f.offence == offence.id && f.at > Now().AddMinutes(-1)))
            {
                return "They just got a fine. Wait a while.";
            }
            GiveFine(owner, offence.id, offence.cents, PlaceName(Where(player.client)) + (plate != null ? ", " + plate : string.Empty), NameOf(player.owner));
            if (offence.serious)
            {
                AddRecord(owner, offence.id, "fine", NameOf(player.owner));
            }
            goTo = string.Empty;
            return "The fine is written: " + offence.name + ", " + Money.Format(offence.cents) + ".";
        }
    }

    /// <summary>What an officer measured last.</summary>
    public sealed class RadarNote
    {
        public long car;
        public string plate;
        public float kmh;
        public int limit;
        public double at;
    }
}
