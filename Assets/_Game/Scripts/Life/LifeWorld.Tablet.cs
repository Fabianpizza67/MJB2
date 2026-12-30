using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The Police app: looking up plates and people for officers at work, reporting a stolen car for everybody else.</summary>
    public sealed partial class LifeWorld
    {
        private MenuPage PlatePage(LifePlayer player, string arg)
        {
            VehicleEntry car = VehicleService.Exists ? VehicleService.Current.FindPlate(arg) : null;
            MenuPage page = new MenuPage { title = "Plate " + arg.ToUpperInvariant() };
            if (car == null)
            {
                return page.Line("There is no car with this plate.");
            }
            long owner = car.saved.ownerAccountId;
            VehicleModelConfig model = VehicleConfigStore.Current.Model(car.modelIndex);
            page.Line(model.FullName + (stolen.ContainsKey(car.saved.id) ? "\nReported STOLEN." : "\nNot reported stolen."));
            if (owner == 0)
            {
                page.Line("Not registered to a citizen.");
                Haul.PoliceRows(car, page);
                return page;
            }
            List<Fine> open = OpenFines(owner);
            page.Line("Owner: " + NameOf(owner) + ", citizen " + (Person(owner).citizen.Length > 0 ? Person(owner).citizen : car.saved.ownerCitizen) + "\nUnpaid fines: " + open.Count
                + (IsWanted(owner) ? ". WANTED." : ".") + "\n" + Cars.LicenceLine(owner));
            TuningRows(car, page);
            Haul.PoliceRows(car, page);
            page.Button("Write a fine for the owner", "fine");
            page.Button("Look at the file of the owner", "file");
            page.Button(stolen.ContainsKey(car.saved.id) ? "The car is found" : "Report as stolen", "stolen");
            return page;
        }

        private string PlateAct(LifePlayer player, string arg, string act, string typed)
        {
            VehicleEntry car = VehicleService.Exists ? VehicleService.Current.FindPlate(arg) : null;
            if (car != null && act == "haul")
            {
                return Haul.PoliceAct(player, car, act);
            }
            if (car == null || car.saved.ownerAccountId == 0)
            {
                return null;
            }
            if (act.StartsWith("part ", System.StringComparison.Ordinal))
            {
                return FineTuning(player, car, act);
            }
            switch (act)
            {
                case "fine":
                    goTo = "fine:" + car.saved.ownerAccountId + "." + car.saved.plate;
                    return null;
                case "file":
                    goTo = "file:" + car.saved.ownerAccountId;
                    return null;
                case "stolen":
                    if (Cars.Theft.IsAway(car.saved.id))
                    {
                        return "Nobody knows where it is. The owner can have it traced for a fee.";
                    }
                    if (stolen.ContainsKey(car.saved.id))
                    {
                        Cars.Theft.Found(car);
                        return "The report is closed and the owner knows where it is.";
                    }
                    SetStolen(car.saved.id, true, 0);
                    TellOwner(car.saved.ownerAccountId, "The police reported your car " + car.saved.plate + " as stolen.");
                    return null;
                default: return null;
            }
        }

        /// <summary>Somebody rode off on a bike of another. Only in the log: officers hear of it when the owner reports it.</summary>
        public void NoteBikeTheft(UnityEngine.Vector3 where, long thief, long owner, string frame)
        {
            WriteCrime("bike_theft", where, thief, owner, frame);
        }

        private MenuPage FilePage(LifePlayer player, string arg)
        {
            long.TryParse(arg, out long owner);
            LifePerson person = Person(owner);
            MenuPage page = new MenuPage { title = NameOf(owner), text = "Citizen " + person.citizen + (IsWanted(owner) ? ". WANTED for an unpaid fine." : ".") };
            page.Line(Cars.LicenceLine(owner));
            Detention d = DetentionOf(owner);
            if (d != null)
            {
                page.Line("Detained in cell " + d.cell + ": " + d.reason + ".");
            }
            foreach (Fine f in OpenFines(owner))
            {
                page.Line("Unpaid: " + OffenceName(f.offence) + ", " + Money.Format(f.cents) + (f.secondsLeft <= 0f ? ", too late" : string.Empty));
            }
            Crime.FileRows(owner, page);
            List<CrimeRecord> mine = records.FindAll(r => r.owner == owner);
            page.Line(mine.Count == 0 ? "No criminal record." : "Criminal record:");
            for (int i = mine.Count - 1; i >= 0 && i >= mine.Count - 12; i--)
            {
                page.Line(DutchTime.FromUtc(mine[i].at).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + ": " + OffenceName(mine[i].offence) + " (" + mine[i].note + "), " + mine[i].officer);
            }
            return page;
        }

        private string FileAct(LifePlayer player, string arg, string act, string typed)
        {
            return null;
        }

        private MenuPage TabletPage(LifePlayer player, string arg)
        {
            return player.duty == Jobs.Police && !player.cuffed ? OfficerTablet() : CitizenPage(player);
        }

        private MenuPage OfficerTablet()
        {
            MenuPage page = new MenuPage { title = "Police tablet", input = "Plate, bike frame, name or citizen number" };
            page.Button("Look up", "find");
            int officers = 0;
            for (int i = 0; i < list.Count; i++)
            {
                officers += list[i].duty == Jobs.Police ? 1 : 0;
            }
            page.Line("Officers at work: " + officers);
            HashSet<long> wanted = new HashSet<long>();
            for (int i = 0; i < fines.Count; i++)
            {
                if (IsWanted(fines[i].owner) && wanted.Add(fines[i].owner) && wanted.Count <= 15)
                {
                    page.Button("WANTED: " + NameOf(fines[i].owner), "file " + fines[i].owner);
                }
            }
            Crime.SuspectRows(page);
            Bikes.StolenRows(page);
            page.Line("Last reports:");
            int shown = 0;
            for (int i = crimes.Count - 1; i >= 0 && shown < 8; i--)
            {
                Crime c = crimes[i];
                if (c.kind != "pickpocket" && c.kind != "bike_theft")
                {
                    shown++;
                    page.Line(DutchTime.FromUtc(c.at).ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " " + c.kind.Replace('_', ' ') + ", " + PlaceName(new Vector3(c.x, 0f, c.z)));
                }
            }
            return shown == 0 ? page.Line("Nothing happened yet.") : page;
        }

        private MenuPage CitizenPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Police", text = "Is your car or bike stolen? Report it here, then every officer sees it." };
            Bikes.ReportRows(player, page);
            if (!VehicleService.Exists)
            {
                return page;
            }
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (car.saved.ownerAccountId == player.owner)
                {
                    bool gone = stolen.ContainsKey(car.saved.id);
                    if (!Cars.Theft.IsAway(car.saved.id))
                    {
                        page.Button(car.saved.plate + (gone ? ": I have it back" : ": report stolen"), "own " + car.saved.id, !gone);
                    }
                    Cars.Theft.OwnRow(player, car, page);
                }
            }
            return page.rows.Count == 0 ? page.Line("You have no car and no bike.") : page;
        }

        private string TabletAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("back ", StringComparison.Ordinal))
            {
                return Cars.Theft.BringBack(player, act.Substring(5));
            }
            if (act.StartsWith("own ", StringComparison.Ordinal))
            {
                VehicleEntry car = VehicleService.Exists && long.TryParse(act.Substring(4), out long id) ? VehicleService.Current.FindId(id) : null;
                if (car == null || car.saved.ownerAccountId != player.owner)
                {
                    return null;
                }
                bool was = stolen.ContainsKey(car.saved.id);
                if (was && Cars.Theft.IsTaken(car.saved.id) && !Cars.Theft.IsBeside(player, car))
                {
                    return "Somebody else drives it. Go to your car first, or have it brought back.";
                }
                SetStolen(car.saved.id, !was, 0);
                if (was)
                {
                    Cars.Theft.Ended(car.saved.id);
                }
                if (!was)
                {
                    AlertPolice("Car reported stolen: " + car.saved.plate + ".");
                }
                return was ? "Good. The report is closed." : "Reported. The police see it now.";
            }
            string bike = Bikes.ReportAct(player, act, AlertPolice);
            if (bike != null)
            {
                return bike;
            }
            if (player.duty != Jobs.Police || player.cuffed)
            {
                return null;
            }
            if (act.StartsWith("frame ", StringComparison.Ordinal))
            {
                goTo = "frame:" + act.Substring(6);
                return null;
            }
            if (act.StartsWith("file ", StringComparison.Ordinal))
            {
                goTo = "file:" + act.Substring(5);
                return null;
            }
            string text = Cut((typed ?? string.Empty).Trim(), 60);
            if (act != "find" || text.Length == 0)
            {
                return null;
            }
            if (VehicleService.Exists && VehicleService.Current.FindPlate(text) != null)
            {
                goTo = "plate:" + VehicleService.Current.FindPlate(text).saved.plate;
                return null;
            }
            Bikes.BikeEntry found = Bikes.FindFrame(text);
            if (found != null)
            {
                goTo = "frame:" + found.id;
                return null;
            }
            LifePerson person = FindPerson(text);
            if (person == null)
            {
                return "Nothing found for \"" + text + "\".";
            }
            goTo = "file:" + person.id;
            return null;
        }
    }
}
