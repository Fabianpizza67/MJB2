using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Net;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Numbers of people, traffic and police for admins; they are kept in the database.</summary>
    public sealed partial class TownWorld
    {
        public static readonly string[] Commands = { "town", "townpeople", "towntraffic", "townpolice", "townpause", "towngo", "townclear", "townchases", "townchase" };

        public const string Help =
              "  town                                 how many people, cars and police the computer plays now\n"
            + "  townpeople <percent>                 people on the street (100 = normal, 0 = none)\n"
            + "  towntraffic <percent>                cars and bikes\n"
            + "  townpolice <percent>                 police of the town\n"
            + "  townpause, towngo                    everything stands still, and goes on\n"
            + "  townclear                            takes all of them away now; they come back slowly\n"
            + "  townchases                           who the police of the town are after now\n"
            + "  townchase <player> <offence>         they go after a player: speeding, car_theft, hit_person or robbery. A number after it: seconds that it lasts already\n";

        /// <summary>Set by the server: stores everything that was changed until now. Null in host mode, where nothing is kept.</summary>
        public static Action<SavedTown> Keep { get; set; }

        /// <summary>Only what an admin changed. The rest follows life.config.json, also when that is edited later.</summary>
        private SavedTown changed;

        public bool IsChanged => changed.people.HasValue || changed.traffic.HasValue || changed.police.HasValue || changed.paused.HasValue;

        /// <summary>The settings admins changed before, over those of the config.</summary>
        public void Restore(SavedTown stored)
        {
            changed = stored;
            Rules.people_percent = stored.people ?? Rules.people_percent;
            Rules.traffic_percent = stored.traffic ?? Rules.traffic_percent;
            Rules.police_percent = stored.police ?? Rules.police_percent;
            Rules.paused = stored.paused ?? Rules.paused;
            Rules.Limit();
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
                case "townchases":
                    return Chases();
                case "townchase":
                    return StartOne(by, args);
                case "townpause":
                case "towngo":
                    Rules.paused = name == "townpause";
                    changed.paused = Rules.paused;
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
                        changed.people = percent;
                    }
                    else if (name == "towntraffic")
                    {
                        Rules.traffic_percent = percent;
                        changed.traffic = percent;
                    }
                    else
                    {
                        Rules.police_percent = percent;
                        changed.police = percent;
                    }
                    break;
            }
            life.LogAdmin(by, name + (args.Count > 0 ? " " + args[0] : string.Empty));
            Keep?.Invoke(changed);
            return Settings();
        }

        public string Settings()
        {
            return "People " + Rules.people_percent + "%, traffic " + Rules.traffic_percent + "%, police " + Rules.police_percent + "%" + (Rules.paused ? ", PAUSED." : ".");
        }

        private string Summary()
        {
            int[] n = new int[(int)TownKind.Spikes + 1];
            for (int i = 0; i < agents.Count; i++)
            {
                n[(int)agents[i].look.kind]++;
            }
            return "Settings\t" + Settings()
                + "\nPeople\t" + n[(int)TownKind.Person] + " (around each player: " + Wanted(true) + ")"
                + "\nCars\t" + n[(int)TownKind.Car] + ", " + Semis + " of them with a trailer"
                + "\nBikes\t" + n[(int)TownKind.Bike]
                + "\nPolice\t" + n[(int)TownKind.PoliceCar] + " cars, " + n[(int)TownKind.Officer] + " officers, busy with " + open.Count + " player(s), " + n[(int)TownKind.Dog] + " dogs, " + n[(int)TownKind.Helicopter] + " helicopters, " + n[(int)TownKind.Spikes] + " spike strips"
                + "\nAmbulance\t" + n[(int)TownKind.Ambulance] + ", " + casualties.Count + " hurt"
                + "\nServer\t" + Milliseconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms per frame, " + (Sender != null ? Sender.KilobytesPerSecond : 0f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KB/s to "
                + watchers.Count + " player(s)";
        }

        /// <summary>Who sends it all to the clients (null in tests).</summary>
        public TownSender Sender { get; set; }
    }
}
