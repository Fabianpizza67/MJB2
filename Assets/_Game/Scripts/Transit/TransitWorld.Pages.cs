using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The timetable at a stop, the depot, and the commands of admins.</summary>
    public sealed partial class TransitWorld
    {
        private const float PageReach = 5f;

        private void AddMenus()
        {
            life.AddMenu("busstop", (p, a) => StopOf(a, out int stop) && Near(p, line.stops[stop].shelter) ? null : "Walk up to the bus stop first.", StopPage, (p, a, act, t) => null);
            life.AddMenu("busdepot", (p, a) => Near(p, BusPlaces.DepotDesk) ? life.Blocked(p.client) : "Walk up to the desk of the bus depot first.", (p, a) => life.WorkPage(p, Jobs.Bus, "Bus depot"),
                (p, a, act, t) => life.DoWork(p, Jobs.Bus, act));
        }

        private bool Near(LifePlayer player, Vector3 place)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && new Vector2(at.Value.x - place.x, at.Value.z - place.z).magnitude <= PageReach;
        }

        private bool StopOf(string arg, out int stop)
        {
            return int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out stop) && stop < line.stops.Length;
        }

        /// <summary>Seconds until every bus leaves from a stop, the first one first.</summary>
        public List<float> Departures(int stop)
        {
            double now = Clock();
            List<float> all = new List<float>();
            foreach (BusEntry b in buses)
            {
                if (b.beside <= 4f)
                {
                    all.Add(BusTimes.Seconds(line, stop, b.pilot.next, b.pilot.stopped, b.pilot.start, b.pilot.Late(now), now));
                }
            }
            all.Sort();
            return all;
        }

        private MenuPage StopPage(LifePlayer player, string arg)
        {
            StopOf(arg, out int stop);
            MenuPage page = new MenuPage { title = "Line " + BusLine.Name + "   " + line.stops[stop].name, text = "Check in with your bank card when you get on. " + Money.Format(Rules.base_cents) + " and "
                + Money.Format(Rules.cents_per_km) + " for every kilometre, never more than " + Money.Format(Rules.most_cents) + "." };
            string next = string.Empty;
            foreach (float seconds in Departures(stop))
            {
                next += (next.Length > 0 ? ", " : string.Empty) + BusTimes.Text(seconds) + " (" + DutchTime.FromUtc(life.Now().AddSeconds(seconds)).ToString("HH:mm", CultureInfo.InvariantCulture) + ")";
            }
            page.Line("Next buses: " + (next.Length > 0 ? next : "none now"));
            page.Line("Every " + Mathf.RoundToInt(line.lap / Mathf.Max(1, buses.Count) / 60f * 2f) / 2f + " minutes, day and night.");
            for (int i = 1; i < line.stops.Length; i++)
            {
                int k = (stop + i) % line.stops.Length;
                float ride = line.stops[k].due - line.stops[stop].due;
                page.Line(line.stops[k].name + "   " + Mathf.Max(1, Mathf.RoundToInt((ride > 0f ? ride : ride + line.lap) / 60f)) + " min   "
                    + Money.Format(Rules.Fare(line.Ahead(line.stops[stop].at, line.stops[k].at))));
            }
            return page;
        }

        // ---------------------------------------------------------------- admins

        public const string Help =
              "  buses                                where every bus is, who drives it and how late it is\n"
            + "  resetbus <number>                    puts everybody off a bus and the bus back on its timetable\n";

        public static readonly string[] Commands = { "buses", "resetbus" };

        /// <summary>Null when it is not one of these commands. The caller has checked that it is an admin.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "buses")
            {
                return ListAll();
            }
            BusEntry b = args.Count > 0 && int.TryParse(args[0], out int number) ? buses.Find(x => x.number == number) : null;
            if (b == null)
            {
                return "Use: resetbus <number>. \"buses\" shows the numbers.";
            }
            PutOut(b, "This bus goes out of service. The next one comes soon.");
            OnTime(b);
            life.LogAdmin(by, "resetbus " + b.number);
            return "Bus " + b.number + " is back on its timetable, near " + LifeWorld.PlaceName(b.at) + ".";
        }

        private string ListAll()
        {
            StringBuilder text = new StringBuilder("Buses: " + buses.Count + ", a lap takes " + Mathf.RoundToInt(line.lap / 60f) + " minutes");
            foreach (BusEntry b in buses)
            {
                LifePlayer driver = b.Driver != RideNet.Nobody ? life.Player(b.Driver) : null;
                text.Append("\nbus ").Append(b.number).Append('\t').Append(driver != null ? "driven by " + life.Person(driver.owner).username : "by itself").Append("\tnear ").Append(LifeWorld.PlaceName(b.at))
                    .Append(", next stop ").Append(line.stops[b.pilot.next].name).Append(", ").Append(BusTimes.LateText(b.pilot.Late(Clock()))).Append(", ").Append(b.Passengers).Append(" passengers")
                    .Append(b.off ? ", not in service" : string.Empty).Append(b.beside > 4f ? ", off the line" : string.Empty).Append(b.pilot.passing ? ", passing something" : string.Empty);
            }
            return text.ToString();
        }
    }
}
