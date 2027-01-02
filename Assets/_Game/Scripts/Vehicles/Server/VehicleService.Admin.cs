using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CityGame.Characters;
using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Admin car tools, the same on the server console and in the F10 panel. Every action is logged (server log and admin log).
    /// "here" means where the admin stands; the console has no position, so it needs a player name or coordinates instead.
    /// </summary>
    public sealed partial class VehicleService
    {
        public const string AdminHelp = "Car commands:\n"
            + "  spawncar <model> [paint] [owner|-] [here|<player>|x,y,z]   new car (owner gets the key)\n"
            + "  removecar <plate>                    remove a car for good\n"
            + "  repaircar <plate>                    repair everything (also a broken engine), free\n"
            + "  detachpart <plate> <part>            take a part off (front_bumper, hood, door_front_left, mirror_right ...)\n"
            + "  restoreparts <plate>                 put all missing parts back, free (damage stays)\n"
            + "  refuel <plate>                       fill the tank and the battery, free\n"
            + "  settyres <plate> <0-100>             what is left of the tyres in percent (100 = new)\n"
            + "  listcars [owner]                     cars with plate, model, owner and place\n"
            + "  setplate <plate> <new plate>         change a number plate (XX-999-X)\n"
            + "  teleportcar <plate> <here|player|x,y,z>  move a car (riders get out first)\n"
            + "  lockcar <plate> <true|false>         lock or unlock a car\n"
            + "  setinterior <plate> <part> <value>   seat, seatcolour, trim, dash, ambient, brightness, light (or: standard)\n"
            + "  tunecar <plate> <part> <step>        spoiler, splitter, skirts, engine, exhaust, windows, interior (or: standard), free\n"
            + "  reloadconfig                         read vehicles.config.json and player.config.json again";

        private static readonly string[] Commands = { "spawncar", "removecar", "repaircar", "detachpart", "restoreparts", "refuel", "settyres", "listcars", "setplate", "teleportcar", "lockcar", "setinterior", "tunecar", "reloadconfig" };

        public static bool IsAdminCommand(string name)
        {
            for (int i = 0; i < Commands.Length; i++)
            {
                if (Commands[i] == name)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Runs one admin car command. <paramref name="adminClient"/> is the admin's connection (null on the console);
        /// <paramref name="runtimeFolder"/> is where vehicles.config.json lives (null when reloading is not possible).
        /// </summary>
        public string Admin(string by, ulong? adminClient, string name, List<string> args, string runtimeFolder)
        {
            string answer = AdminCore(by, adminClient, name, args, runtimeFolder, out bool changed);
            if (changed)
            {
                string action = name + (args.Count > 0 ? " " + string.Join(" ", args) : string.Empty);
                persistence?.LogAdmin(by, action.Length > 200 ? action.Substring(0, 200) : action);
                Log(by + ": " + action);
            }
            return answer;
        }

        private string AdminCore(string by, ulong? adminClient, string name, List<string> args, string runtimeFolder, out bool changed)
        {
            changed = false;
            VehicleEntry entry;
            switch (name)
            {
                case "spawncar":
                    {
                        if (args.Count < 1)
                        {
                            return "Use: spawncar <model> [paint] [owner|-] [here|<player>|x,y,z]. Models: " + ModelList();
                        }
                        int model = VehicleConfigStore.Current.ModelIndex(args[0]);
                        if (model < 0)
                        {
                            return "Unknown model. Models: " + ModelList();
                        }
                        int paint = VehiclePaints.Default(VehicleConfigStore.Current.models[model]);
                        if (args.Count > 1 && (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out paint) || paint < 0 || paint >= VehiclePaints.Count))
                        {
                            return "Paint is a number from 0 to " + (VehiclePaints.Count - 1) + ".";
                        }
                        long ownerId = 0;
                        string citizen = string.Empty;
                        if (args.Count > 2 && args[2] != "-")
                        {
                            CharacterEntry owner = CharacterService.Exists ? CharacterService.Current.FindName(args[2]) : null;
                            if (owner == null)
                            {
                                return "The owner must be online (or use - for no owner).";
                            }
                            ownerId = owner.accountId > 0 ? owner.accountId : OwnerIdOf(owner.clientId);
                            citizen = owner.record.citizenNumber ?? string.Empty;
                        }
                        string where = args.Count > 3 ? args[3] : "here";
                        if (!ResolvePlace(where, adminClient, out Vector3 position, out float yaw, out string problem))
                        {
                            return problem;
                        }
                        // In front of the person, not on top of them.
                        position += Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 4f);
                        entry = Create(ownerId, citizen, model, paint, position, yaw, ownerId != 0);
                        changed = true;
                        return "Spawned " + entry.saved.plate + " (" + VehicleConfigStore.Current.models[model].name + ", " + VehiclePaints.Name(paint) + ").";
                    }
                case "removecar":
                    if (!FindArg(args, 1, "removecar <plate>", out entry, out string removeProblem))
                    {
                        return removeProblem;
                    }
                    Remove(entry);
                    changed = true;
                    return "Removed " + entry.saved.plate + ".";
                case "repaircar":
                    if (!FindArg(args, 1, "repaircar <plate>", out entry, out string repairProblem))
                    {
                        return repairProblem;
                    }
                    entry.saved.damage = VehicleParts.Full();
                    entry.saved.engineBroken = false;
                    NewTyres(entry);
                    SetMissing(entry, 0);
                    AfterRepair(entry);
                    Save(entry);
                    changed = true;
                    return "Repaired " + entry.saved.plate + ".";
                case "settyres":
                    return FindArg(args, 2, "settyres <plate> <percent>", out entry, out string tyreProblem) ? AdminTyres(entry, args[1], out changed) : tyreProblem;
                case "detachpart":
                    return FindArg(args, 2, "detachpart <plate> <part>", out entry, out string detachProblem) ? AdminDetach(entry, args[1], out changed) : detachProblem;
                case "restoreparts":
                    return FindArg(args, 1, "restoreparts <plate>", out entry, out string partsProblem) ? AdminRestoreParts(entry, out changed) : partsProblem;
                case "refuel":
                    {
                        if (!FindArg(args, 1, "refuel <plate>", out entry, out string fuelProblem))
                        {
                            return fuelProblem;
                        }
                        VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
                        entry.saved.fuel = model.UsesFuel ? model.fuel_litres : 0f;
                        entry.saved.charge = model.UsesBattery ? model.battery_kwh : 0f;
                        AfterRepair(entry);
                        Save(entry);
                        changed = true;
                        return "Filled up " + entry.saved.plate + ".";
                    }
                case "listcars":
                    return ListCars(args.Count > 0 ? args[0] : null);
                case "setplate":
                    {
                        if (!FindArg(args, 2, "setplate <plate> <new plate>", out entry, out string plateProblem))
                        {
                            return plateProblem;
                        }
                        string plate = VehiclePlates.Normalize(args[1]);
                        if (plate == null)
                        {
                            return "A plate looks like XX-999-X with the letters " + VehiclePlates.Letters + ".";
                        }
                        if (plates.Contains(plate))
                        {
                            return plate + " is already used.";
                        }
                        string old = entry.saved.plate;
                        plates.Remove(old);
                        plates.Add(plate);
                        entry.saved.plate = plate;
                        entry.net?.ServerSetPlate(plate);
                        Save(entry);
                        changed = true;
                        return old + " is now " + plate + ".";
                    }
                case "teleportcar":
                    {
                        if (!FindArg(args, 2, "teleportcar <plate> <here|player|x,y,z>", out entry, out string moveProblem))
                        {
                            return moveProblem;
                        }
                        if (!ResolvePlace(args[1], adminClient, out Vector3 position, out float yaw, out string problem))
                        {
                            return problem;
                        }
                        if (entry.net != null && entry.net.IsSpawned)
                        {
                            EjectAll(entry.net);
                            position += Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 4f);
                            entry.net.ServerPlace(position, yaw);
                        }
                        Save(entry);
                        changed = true;
                        return "Moved " + entry.saved.plate + ".";
                    }
                case "lockcar":
                    if (!FindArg(args, 2, "lockcar <plate> <true|false>", out entry, out string lockProblem))
                    {
                        return lockProblem;
                    }
                    if (!bool.TryParse(args[1], out bool locked))
                    {
                        return "Use: lockcar <plate> <true|false>";
                    }
                    SetLocked(entry, locked);
                    changed = true;
                    return (locked ? "Locked " : "Unlocked ") + entry.saved.plate + ".";
                case "setinterior":
                    return FindArg(args, 1, SetInteriorUse, out entry, out string insideProblem) ? AdminInterior(entry, args, out changed) : insideProblem;
                case "tunecar":
                    return FindArg(args, 1, TuneCarUse, out entry, out string tuneProblem) ? AdminTune(entry, args, out changed) : tuneProblem;
                case "reloadconfig":
                    {
                        if (runtimeFolder == null)
                        {
                            return "Reloading needs the server's own folder.";
                        }
                        string playerProblem = CityGame.Phones.PlayerConfigStore.LoadRuntime(runtimeFolder);
                        if (playerProblem != null)
                        {
                            return CityGame.Phones.PlayerConfigStore.FileName + " was not used: " + playerProblem + " The old numbers stay.";
                        }
                        string problem = VehicleConfigStore.LoadRuntime(runtimeFolder);
                        if (problem != null)
                        {
                            return "vehicles.config.json was not used: " + problem + " The old numbers stay.";
                        }
                        foreach (VehicleEntry e in byId.Values)
                        {
                            e.modelIndex = ModelIndexOf(e.saved.model);
                            AfterRepair(e);
                        }
                        changed = true;
                        return "vehicles.config.json reloaded: " + VehicleConfigStore.Current.models.Length + " models. Every player got the new numbers.";
                    }
                default:
                    return "Unknown car command.";
            }
        }

        private bool FindArg(List<string> args, int needed, string usage, out VehicleEntry entry, out string problem)
        {
            entry = null;
            problem = null;
            if (args.Count < needed)
            {
                problem = "Use: " + usage;
                return false;
            }
            entry = FindPlate(args[0]);
            if (entry == null)
            {
                problem = "No car with plate " + args[0] + ".";
                return false;
            }
            return true;
        }

        private static bool ResolvePlace(string where, ulong? adminClient, out Vector3 position, out float yaw, out string problem)
        {
            position = Vector3.zero;
            yaw = 0f;
            problem = null;
            if (where == "here")
            {
                if (adminClient.HasValue && ServerChecks.TryGetPlayer(adminClient.Value, out NetworkObject self))
                {
                    position = self.transform.position;
                    yaw = self.transform.eulerAngles.y;
                    return true;
                }
                problem = "The console has no position: give a player name or x,y,z.";
                return false;
            }
            string[] parts = where.Split(',');
            if (parts.Length == 3 && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
            {
                if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || Mathf.Abs(x) > 20000f || Mathf.Abs(z) > 20000f || Mathf.Abs(y) > 2000f)
                {
                    problem = "Those coordinates are outside the world.";
                    return false;
                }
                position = new Vector3(x, y, z);
                return true;
            }
            CharacterEntry player = CharacterService.Exists ? CharacterService.Current.FindName(where) : null;
            if (player != null && ServerChecks.TryGetPlayer(player.clientId, out NetworkObject target))
            {
                position = target.transform.position;
                yaw = target.transform.eulerAngles.y;
                return true;
            }
            problem = "Use here, an online player's name or x,y,z.";
            return false;
        }

        private string ListCars(string owner)
        {
            long ownerId = 0;
            if (!string.IsNullOrEmpty(owner))
            {
                CharacterEntry entry = CharacterService.Exists ? CharacterService.Current.FindName(owner) : null;
                if (entry == null)
                {
                    return "That player is not online.";
                }
                ownerId = entry.accountId > 0 ? entry.accountId : OwnerIdOf(entry.clientId);
            }
            StringBuilder text = new StringBuilder();
            int shown = 0;
            foreach (VehicleEntry e in byId.Values)
            {
                if (ownerId != 0 && e.saved.ownerAccountId != ownerId)
                {
                    continue;
                }
                if (shown++ >= 60)
                {
                    text.Append("\n  ... and more");
                    break;
                }
                Vector3 p = e.net != null && e.net.IsSpawned ? e.net.transform.position : new Vector3(e.saved.x, e.saved.y, e.saved.z);
                text.Append("\n  ").Append(e.saved.plate).Append("  ").Append(e.saved.model).Append("  owner ")
                    .Append(e.saved.ownerAccountId != 0 ? e.saved.ownerAccountId.ToString(CultureInfo.InvariantCulture) : "-")
                    .Append("  at ").Append(p.x.ToString("0", CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("0", CultureInfo.InvariantCulture))
                    .Append(',').Append(p.z.ToString("0", CultureInfo.InvariantCulture))
                    .Append(e.saved.locked ? "  locked" : string.Empty)
                    .Append("  damage ").Append(VehicleParts.Missing(e.saved.damage)).Append(e.saved.engineBroken ? "  engine broken" : string.Empty)
                    .Append("  tyres ").Append(Mathf.CeilToInt(e.saved.tyreFront)).Append('/').Append(Mathf.CeilToInt(e.saved.tyreRear))
                    .Append(e.net != null && e.net.IsSpawned && e.net.Authority.State.tumbling ? "  rolled over" : string.Empty);
                if (e.net != null && e.net.Seats.Count > 0)
                {
                    text.Append("  in use");
                }
            }
            return "Cars: " + byId.Count + (ownerId != 0 ? " (shown: " + shown + ")" : string.Empty) + text;
        }

        private static string ModelList()
        {
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < models.Length; i++)
            {
                text.Append(i > 0 ? ", " : string.Empty).Append(models[i].id);
            }
            return text.ToString();
        }
    }
}
