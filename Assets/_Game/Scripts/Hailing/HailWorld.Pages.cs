using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Hailing
{
    /// <summary>The Rides app and the lines in the corner of the screen.</summary>
    public sealed partial class HailWorld
    {
        private static readonly string[] Known = { "Town hall", "Hospital", "Police station", "Car dealer", "Garage", "Bank", "Marina", "Racetrack", "Ferry terminal", "West beach" };

        private MenuPage RidesPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Rides" };
            Ride mine = OfCustomer(player.owner);
            if (mine != null)
            {
                return CustomerPage(page, mine);
            }
            if (Drives(player.owner))
            {
                return DriverPage(page, player);
            }
            page.text = "People drive you in their own car. " + Money.Format(Rules.start_cents) + " and " + Money.Format(Rules.per_km_cents) + " for every kilometre, at least " + Money.Format(Rules.least_cents) + ", paid by card at the end. Drivers now: " + drivers.Count + ".";
            page.input = "Where to: a place or address";
            page.Button("Order a ride to that place", "typed");
            page.Button("Order a ride, I tell the driver where", "order");
            for (int i = 0; i < Known.Length; i++)
            {
                if (Find(Known[i], out Vector3 at, out string name))
                {
                    page.Button("To " + name + Estimate(player, at), "to " + Known[i]);
                }
            }
            page.Line("You can also wave at a driver who comes by.");
            page.Line("Do you have a car and a driving licence?");
            return page.Button("Drive for others", "on");
        }

        private string Estimate(LifePlayer player, Vector3 goal)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue ? "   about " + Money.Format(PriceOf(Flat(at.Value, goal) * 1.3d)) : string.Empty;
        }

        private MenuPage CustomerPage(MenuPage page, Ride r)
        {
            if (r.riding)
            {
                page.text = "You ride with " + life.NameOf(r.driver) + ". " + Meter(r) + " You pay by card when you get out.";
                return page;
            }
            page.text = r.driver != 0 ? life.NameOf(r.driver) + " comes to you" + Far(r) + "." : "Looking for a driver.";
            return page.Button("Cancel", "cancel", r.driver != 0);
        }

        private string Far(Ride r)
        {
            LifePlayer driver = PlayerOf(r.driver);
            Vector3? at = driver != null ? life.Where(driver.client) : null;
            return at.HasValue ? ", " + Metres(Flat(at.Value, r.from)) + " away" : string.Empty;
        }

        private static string Metres(float m)
        {
            return m < 950f ? Mathf.Max(10, Mathf.RoundToInt(m / 10f) * 10) + " m" : (m / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        private string Meter(Ride r)
        {
            return (r.metres / 1000d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km, " + Money.Format(PriceOf(r)) + ".";
        }

        private MenuPage DriverPage(MenuPage page, LifePlayer player)
        {
            Ride now = OfDriver(player.owner);
            if (now != null)
            {
                page.text = now.riding ? "You drive " + life.NameOf(now.customer) + (now.goalName.Length > 0 ? " to " + now.goalName : string.Empty) + ". " + Meter(now)
                    : life.NameOf(now.customer) + " waits at " + LifeWorld.PlaceName(now.from) + ".";
                return now.riding ? page.Line("The ride ends when your customer gets out.") : page.Button("I cannot come", "drop", true);
            }
            page.text = "You drive for others. Use your own car. The app counts the kilometres and the customer pays by card.";
            Vector3? at = life.Where(player.client);
            int shown = 0;
            foreach (Ride r in rides)
            {
                float far = at.HasValue ? Flat(at.Value, r.from) : float.MaxValue;
                if (r.driver == 0 && r.customer != player.owner && far <= (r.wave ? Rules.wave_metres * 2f : Rules.search_metres))
                {
                    shown++;
                    page.Button((r.wave ? "Waves: " : string.Empty) + life.NameOf(r.customer) + " at " + LifeWorld.PlaceName(r.from) + ", " + Metres(far) + (r.goalName.Length > 0 ? ", to " + r.goalName : string.Empty), "take " + r.id);
                }
            }
            if (shown == 0)
            {
                page.Line("Nobody wants a ride now.");
            }
            return page.Button("Stop driving for others", "off");
        }

        private string RidesAct(LifePlayer player, string arg, string act, string typed)
        {
            switch (act)
            {
                case "on": return SwitchDriving(player, true);
                case "off": return SwitchDriving(player, false);
                case "order": return Order(player, null, string.Empty, false);
                case "cancel": return Cancel(player);
                case "typed": return OrderTo(player, typed);
                case "drop":
                    Ride mine = OfDriver(player.owner);
                    if (mine == null || mine.riding)
                    {
                        return null;
                    }
                    LetGo(mine);
                    return "Somebody else can take it.";
            }
            if (act.StartsWith("to ", StringComparison.Ordinal))
            {
                return OrderTo(player, act.Substring(3));
            }
            return act.StartsWith("take ", StringComparison.Ordinal) && long.TryParse(act.Substring(5), out long id) ? Take(player, id) : null;
        }

        private string OrderTo(LifePlayer player, string where)
        {
            return Find(where, out Vector3 at, out string name) ? Order(player, at, name, false) : "There is no place with that name. Try a street with a number.";
        }

        /// <summary>A place or an address from what somebody typed: the whole name first, then the start of one, then a part.</summary>
        public static bool Find(string typed, out Vector3 at, out string name)
        {
            at = Vector3.zero;
            name = string.Empty;
            string wanted = (typed ?? string.Empty).Trim();
            if (wanted.Length < 3 || wanted.Length > 40)
            {
                return false;
            }
            int best = 0;
            foreach (NamedPlace p in IslandData.Current.places)
            {
                int now = Match(p.name, wanted);
                if (now > best)
                {
                    best = now;
                    at = new Vector3(p.x, 0f, p.z);
                    name = p.name;
                }
            }
            IslandBuilding[] all = IslandData.Current.buildings;
            for (int i = 0; best < 3 && i < all.Length; i++)
            {
                if (!string.IsNullOrEmpty(all[i].street) && Match(all[i].street + " " + all[i].number, wanted) == 3)
                {
                    best = 3;
                    at = all[i].World(new Vector3(all[i].door, 0f, 3f));
                    name = all[i].street + " " + all[i].number;
                }
            }
            return best > 0;
        }

        private static int Match(string name, string wanted)
        {
            return string.IsNullOrEmpty(name) ? 0 : string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase) ? 3 : name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase) ? 2 : name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            Ride r = rides.Count > 0 ? OfCustomer(player.owner) ?? OfDriver(player.owner) : null;
            if (r == null)
            {
                if (Drives(player.owner))
                {
                    view.Todo("You drive for others. Orders come in the Rides app.");
                }
                return;
            }
            bool drives = r.driver == player.owner;
            if (r.riding)
            {
                AddText(view, (drives ? "Ride for " + life.NameOf(r.customer) : "Ride with " + life.NameOf(r.driver)) + ": " + Meter(r));
                if (drives && r.goal.HasValue)
                {
                    Point(view, r.goal.Value);
                }
                return;
            }
            if (!drives)
            {
                AddText(view, r.driver != 0 ? life.NameOf(r.driver) + " comes to pick you up." : "Waiting for a driver.");
                return;
            }
            view.Todo("Pick up " + life.NameOf(r.customer) + " at " + LifeWorld.PlaceName(r.from) + ".");
            Point(view, r.from);
        }

        private static void AddText(TaskView view, string line)
        {
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + line;
        }

        private static void Point(TaskView view, Vector3 at)
        {
            view.marker = true;
            view.spot = 0;
            view.prompt = string.Empty;
            view.x = at.x;
            view.y = at.y;
            view.z = at.z;
        }
    }
}
