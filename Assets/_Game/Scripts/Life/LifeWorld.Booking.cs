using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The desks of the police station and the prison: a fine, some time in a cell, or letting somebody go.</summary>
    public sealed partial class LifeWorld
    {
        private void AddBooking()
        {
            AddMenu("policedesk", (p, a) => CanReach(p.client, DeskKind.PoliceDesk) || p.duty == Jobs.Police && CanBook(p) ? Blocked(p.client) : "Walk up to the desk first.", DeskOfPolice, DeskOfPoliceAct);
            AddMenu("book", CheckBook, BookPage, BookAct);
            AddMenu("hold", CheckBook, HoldPage, HoldAct);
            AddMenu("prison", (p, a) => CanReach(p.client, DeskKind.PrisonDesk) ? null : "Walk up to the desk first.", PrisonPage, (p, a, act, t) => null);
        }

        private bool CanBook(LifePlayer officer)
        {
            Vector3? here = Where(officer.client);
            return here.HasValue && LawRooms.InStation(here.Value);
        }

        private List<LifePlayer> Arrested(LifePlayer officer)
        {
            List<LifePlayer> found = new List<LifePlayer>();
            Vector3? here = Where(officer.client);
            for (int i = 0; i < list.Count && here.HasValue; i++)
            {
                Vector3? at = list[i].cuffed ? Where(list[i].client) : null;
                if (at.HasValue && (at.Value - here.Value).sqrMagnitude < 100f)
                {
                    found.Add(list[i]);
                }
            }
            return found;
        }

        private MenuPage DeskOfPolice(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Police station", text = "Is your car gone, or did something happen? You can report a car in the Police app on your phone." };
            if (player.duty != Jobs.Police)
            {
                return player.duty.Length == 0 && HasJob(player.owner, Jobs.Police) ? page.Line("You work here. The lockers are in the back.") : page;
            }
            page.text = "Bring arrested people here to book them.";
            foreach (LifePlayer one in Arrested(player))
            {
                page.Button("Book " + NameOf(one.owner), "book " + one.owner);
            }
            return page.Button("Ask for a police car in the car park", "car");
        }

        private string DeskOfPoliceAct(LifePlayer player, string arg, string act, string typed)
        {
            if (player.duty != Jobs.Police)
            {
                return null;
            }
            if (act == "car")
            {
                return BringPoliceCar(player.client);
            }
            if (act.StartsWith("book ", StringComparison.Ordinal))
            {
                goTo = "book:" + act.Substring(5);
            }
            return null;
        }

        /// <summary>The person of a booking page: "12" or "12.offence".</summary>
        private LifePlayer Booked(string arg, out string offence)
        {
            string[] parts = arg.Split('.');
            offence = parts.Length > 1 ? parts[1] : string.Empty;
            return long.TryParse(parts[0], out long owner) ? Player(ClientOf(owner)) : null;
        }

        private string CheckBook(LifePlayer player, string arg)
        {
            LifePlayer target = Booked(arg, out _);
            return player.duty != Jobs.Police ? "Only for police officers at work." : !CanBook(player) ? "Booking is done at the police station."
                : target == null || !Arrested(player).Contains(target) ? "Bring them here in handcuffs first." : Blocked(player.client);
        }

        private MenuPage BookPage(LifePlayer player, string arg)
        {
            LifePlayer target = Booked(arg, out _);
            MenuPage page = new MenuPage
            {
                title = "Book " + NameOf(target.owner), text = "Citizen " + Person(target.owner).citizen + ". " + records.FindAll(r => r.owner == target.owner).Count + " earlier offence(s)."
                    + (IsWanted(target.owner) ? " Wanted for an unpaid fine." : string.Empty)
            };
            page.Button("Let them go", "free");
            foreach (OffenceEntry offence in config.law.offences)
            {
                if (offence.cents > 0)
                {
                    page.Button("Fine: " + offence.name + ", " + Money.Format(offence.cents), "fine " + offence.id, true);
                }
                if (offence.serious && (offence.id != "unpaid_fine" || IsWanted(target.owner)))
                {
                    page.Button("Detain: " + offence.name, "hold " + offence.id);
                }
            }
            return page;
        }

        private string BookAct(LifePlayer player, string arg, string act, string typed)
        {
            LifePlayer target = Booked(arg, out _);
            if (act == "free")
            {
                TakeCuffsOff(target, true);
                goTo = "policedesk";
                return NameOf(target.owner) + " may go.";
            }
            string id = act.Substring(act.IndexOf(' ') + 1);
            OffenceEntry offence = config.Offence(id);
            if (offence == null)
            {
                return null;
            }
            if (act.StartsWith("hold ", StringComparison.Ordinal))
            {
                goTo = "hold:" + target.owner + "." + id;
                return null;
            }
            GiveFine(target.owner, id, offence.cents, PlaceName(Where(player.client)), NameOf(player.owner));
            AddRecord(target.owner, id, "fine", NameOf(player.owner));
            TakeCuffsOff(target, true);
            goTo = "policedesk";
            return NameOf(target.owner) + " got the fine and may go.";
        }

        private static readonly int[] HoldMinutes = { 5, 10, 20, 30, 60, 90 };

        /// <summary>The longest that an officer can give: more for the worst crimes, but only with evidence.</summary>
        private float MostHold(long owner, string offence)
        {
            return Crime.HasProof(owner, offence) ? Mathf.Max(config.law.detention_max_minutes, Crime.JailMinutes(offence)) : config.law.detention_max_minutes;
        }

        private MenuPage HoldPage(LifePlayer player, string arg)
        {
            LifePlayer target = Booked(arg, out string offence);
            MenuPage page = new MenuPage { title = "Detain " + NameOf(target.owner), text = OffenceName(offence) + ". For how long? Longer than 10 minutes is in the prison." };
            for (int i = 0; i < HoldMinutes.Length; i++)
            {
                if (HoldMinutes[i] <= MostHold(target.owner, offence))
                {
                    page.Button(HoldMinutes[i] + " minutes", HoldMinutes[i].ToString(), true);
                }
            }
            return page;
        }

        private string HoldAct(LifePlayer player, string arg, string act, string typed)
        {
            LifePlayer target = Booked(arg, out string id);
            OffenceEntry offence = config.Offence(id);
            if (offence == null || !offence.serious || !int.TryParse(act, out int minutes) || minutes <= 0 || minutes > MostHold(target.owner, id))
            {
                return "That is not possible.";
            }
            string name = NameOf(target.owner);
            AddRecord(target.owner, id, "detained " + minutes + " minutes", NameOf(player.owner));
            Detain(target.owner, offence.name, minutes, NameOf(player.owner), false);
            goTo = "policedesk";
            return name + " is detained for " + minutes + " minutes.";
        }

        private MenuPage PrisonPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Prison", text = "Visitors are welcome in this hall. The doors to the cells stay shut." };
            int n = 0;
            for (int i = 0; i < detentions.Count; i++)
            {
                if (!detentions[i].released.HasValue && detentions[i].place == Detention.InPrison)
                {
                    page.Line("Cell " + detentions[i].cell + ": " + NameOf(detentions[i].owner) + ", " + Mathf.CeilToInt((float)(detentions[i].until - Now()).TotalMinutes) + " minutes left");
                    n++;
                }
            }
            return n == 0 ? page.Line("Nobody is in a cell now.") : page;
        }
    }
}
