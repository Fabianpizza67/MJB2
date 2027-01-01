using System;
using System.Collections.Generic;

namespace CityGame.Life
{
    /// <summary>
    /// Admin commands about daily life, the same for the console and the F10 panel. The caller has checked that it is an admin. Lists have one line per
    /// row with tabs in between; everything that changes something is logged.
    /// </summary>
    public sealed partial class LifeWorld
    {
        public const string ItemHelp =
              "  items                                every kind of item\n"
            + "  inventory <name>                     what somebody carries\n"
            + "  giveitem <name> <item> [number]      give items\n"
            + "  takeitem <name> <item> [number]      take items away\n"
            + "  feed <name>                          not hungry and not thirsty any more\n"
            + "  moveplayer <name> <x> <z>            puts an online player on dry ground there\n";

        private static readonly string[] Commands =
        {
            "items", "inventory", "giveitem", "takeitem", "feed", "moveplayer",
            "jobs", "setjob", "clearjob", "forcepay",
            "fines", "refundfine", "records", "clearrecord", "detentions", "sentence", "release", "crimes"
        };

        partial void MoreAdmin(string by, string name, List<string> args, ref string answer);

        public static bool IsAdminCommand(string name)
        {
            return Array.IndexOf(Commands, name) >= 0 || name == PoliceChief.Command || Array.IndexOf(CityGame.Companies.CompanyWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Papers.PaperWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Housing.HousingWorld.Commands, name) >= 0
                || CityGame.Farms.FarmWorld.IsAdminCommand(name)
                || Array.IndexOf(CityGame.Freight.FreightWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.CarTrade.CarWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Haulage.HaulWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Boats.BoatWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Bikes.BikeWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Transit.TransitWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Races.RaceWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Town.TownWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Medical.MedicalWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Drugs.DrugWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Crime.CrimeWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Pictures.PictureWorld.Commands, name) >= 0
                || Array.IndexOf(CityGame.Tv.TvWorld.Commands, name) >= 0;
        }

        public string Admin(string by, string name, List<string> args)
        {
            string answer = null;
            MoreAdmin(by, name, args, ref answer);
            if (answer != null)
            {
                return answer;
            }
            if (name == "items")
            {
                return ItemService.AllItems();
            }
            if (name == "moveplayer")
            {
                return MovePlayer(by, args);
            }
            bool item = name == "giveitem" || name == "takeitem";
            if (args.Count < (item ? 2 : 1) || args.Count > (item ? 3 : 1))
            {
                return "Use:\n" + ItemHelp;
            }
            LifePerson who = FindPerson(args[0]);
            if (who == null)
            {
                return Nobody(args[0]);
            }
            int number = 1;
            if (args.Count == 3 && (!int.TryParse(args[2], out number) || number < 1))
            {
                return "Give a whole number above 0.";
            }
            switch (name)
            {
                case "inventory": return string.Join("\n", Items.AdminList(who));
                case "giveitem": return Items.AdminGive(by, who, args[1], number);
                case "takeitem": return Items.AdminTake(by, who, args[1], number);
                default: return Feed(by, who);
            }
        }

        private static string Nobody(string name)
        {
            return "There is no account called " + name + " that has been in the world.";
        }

        private string MovePlayer(string by, List<string> args)
        {
            System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
            float x = 0f;
            float z = 0f;
            if (args.Count != 3 || !float.TryParse(args[1], System.Globalization.NumberStyles.Float, plain, out x) || !float.TryParse(args[2], System.Globalization.NumberStyles.Float, plain, out z)
                || !World.MapLayout.InPlayArea(new UnityEngine.Vector3(x, 0f, z)))
            {
                return "Use: moveplayer <name> <x> <z>, a place on the map.";
            }
            LifePerson who = FindPerson(args[0]);
            LifePlayer player = who != null ? Player(ClientOf(who.id)) : null;
            if (player == null)
            {
                return "That player is not in the world now.";
            }
            if (IsDetained(who.id))
            {
                return "They are in a cell. Use release first.";
            }
            if (!Rides.StandSpots.Stand(new UnityEngine.Vector3(x, 0.6f, z), out UnityEngine.Vector3 spot))
            {
                return "There is no free dry ground at that place.";
            }
            Place(player.client, spot, 0f);
            LogAdmin(by, "moveplayer " + who.username + " " + x.ToString("0", plain) + " " + z.ToString("0", plain));
            return who.username + " stands near " + PlaceName(spot) + " now.";
        }

        private string Feed(string by, LifePerson who)
        {
            Citizen citizen = Of(who.id);
            citizen.hunger = 100f;
            citizen.thirst = 100f;
            LifeChange change = new LifeChange();
            WriteCitizen(who.id, change);
            Store(change);
            Notify(who.id, LifeView.Needs);
            LogAdmin(by, "feed " + who.username);
            return who.username + " has eaten and drunk enough.";
        }
    }
}
