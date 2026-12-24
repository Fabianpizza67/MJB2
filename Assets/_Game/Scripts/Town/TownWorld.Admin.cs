using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Numbers of people, traffic and police for admins; they are kept in a small file next to the server.</summary>
    public sealed partial class TownWorld
    {
        public const string SettingsFile = "town.settings.json";
        public static readonly string[] Commands = { "town", "townpeople", "towntraffic", "townpolice", "townpause", "towngo", "townclear" };

        public const string Help =
              "  town                                 how many people, cars and police the computer plays now\n"
            + "  townpeople <percent>                 people on the street (100 = normal, 0 = none)\n"
            + "  towntraffic <percent>                cars and bikes\n"
            + "  townpolice <percent>                 police of the town\n"
            + "  townpause, towngo                    everything stands still, and goes on\n"
            + "  townclear                            takes all of them away now; they come back slowly\n";

        [Serializable]
        private sealed class Kept
        {
            public int people = 100;
            public int traffic = 100;
            public int police = 100;
            public bool paused;
        }

        /// <summary>Set by the server: writes the settings to its folder. Null in host mode, where nothing is kept.</summary>
        public static Action<string> Keep { get; set; }

        /// <summary>The settings an admin made before, over those of the config.</summary>
        public void Restore(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }
            Kept kept = JsonUtility.FromJson<Kept>(json);
            Rules.people_percent = kept.people;
            Rules.traffic_percent = kept.traffic;
            Rules.police_percent = kept.police;
            Rules.paused = kept.paused;
            Rules.Limit();
        }

        private void Store()
        {
            Keep?.Invoke(JsonUtility.ToJson(new Kept { people = Rules.people_percent, traffic = Rules.traffic_percent, police = Rules.police_percent, paused = Rules.paused }, true));
        }

        /// <summary>Null when it is not one of these commands. The caller has checked that it is an admin.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            switch (name)
            {
                case "town":
                    return Summary();
                case "townpause":
                case "towngo":
                    Rules.paused = name == "townpause";
                    break;
                case "townclear":
                    int n = Clear();
                    life.LogAdmin(by, "townclear");
                    return n + " people and vehicles of the town are gone. New ones come slowly" + (Rules.paused ? " (it is paused)." : ".");
                default:
                    if (args.Count != 1 || !int.TryParse(args[0].TrimEnd('%'), out int percent) || percent < 0 || percent > 300)
                    {
                        return "Use: " + name + " <percent from 0 to 300>.";
                    }
                    if (name == "townpeople")
                    {
                        Rules.people_percent = percent;
                    }
                    else if (name == "towntraffic")
                    {
                        Rules.traffic_percent = percent;
                    }
                    else
                    {
                        Rules.police_percent = percent;
                    }
                    break;
            }
            life.LogAdmin(by, name + (args.Count > 0 ? " " + args[0] : string.Empty));
            string problem = string.Empty;
            try
            {
                Store();
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                problem = " It could not be stored, so it counts until the server restarts.";
            }
            return Settings() + problem;
        }

        private string Settings()
        {
            return "People " + Rules.people_percent + "%, traffic " + Rules.traffic_percent + "%, police " + Rules.police_percent + "%" + (Rules.paused ? ", PAUSED." : ".");
        }

        private string Summary()
        {
            int[] n = new int[7];
            for (int i = 0; i < agents.Count; i++)
            {
                n[(int)agents[i].look.kind]++;
            }
            return "Settings\t" + Settings()
                + "\nPeople\t" + n[(int)TownKind.Person] + " (around each player: " + Wanted(true) + ")"
                + "\nCars\t" + n[(int)TownKind.Car]
                + "\nBikes\t" + n[(int)TownKind.Bike]
                + "\nPolice\t" + n[(int)TownKind.PoliceCar] + " cars, " + n[(int)TownKind.Officer] + " officers, busy with " + open.Count + " player(s)"
                + "\nAmbulance\t" + n[(int)TownKind.Ambulance] + ", " + casualties.Count + " hurt"
                + "\nServer\t" + Milliseconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms per frame, " + (Sender != null ? Sender.KilobytesPerSecond : 0f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB/s to "
                + watchers.Count + " player(s)";
        }

        /// <summary>Who sends it all to the clients (null in tests).</summary>
        public TownSender Sender { get; set; }
    }
}
