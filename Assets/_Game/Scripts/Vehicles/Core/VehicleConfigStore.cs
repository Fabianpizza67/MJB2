using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The vehicle numbers in use on this computer. The server (and host mode) reads the runtime copy vehicles.config.json next to
    /// the executable (the project folder in the editor), writing the defaults there first if it is missing, and sends the text to
    /// every client, which uses exactly that. A broken file is refused and the old numbers stay.
    /// </summary>
    public static class VehicleConfigStore
    {
        public const string FileName = "vehicles.config.json";
        public const string DefaultsResource = "Vehicles/VehicleDefaults";

        private static VehicleConfig current;
        private static string currentJson;
        private static VehicleTuning[,] tunings;
        private static readonly System.Collections.Generic.Dictionary<(int model, int level, ulong tuned), VehicleTuning> tuned = new System.Collections.Generic.Dictionary<(int, int, ulong), VehicleTuning>();

        /// <summary>Raised after new numbers were applied (reloadconfig, or the server's copy arrived on a client).</summary>
        public static event Action Changed;

        /// <summary>Goes up with every applied config, so cached tunings can tell they are old.</summary>
        public static int Generation { get; private set; }

        public static VehicleConfig Current
        {
            get
            {
                if (current == null)
                {
                    Apply(DefaultsJson(), out _);
                }
                return current;
            }
        }

        /// <summary>The text of the numbers in use (what the server sends to clients).</summary>
        public static string Json
        {
            get
            {
                if (current == null)
                {
                    Apply(DefaultsJson(), out _);
                }
                return currentJson;
            }
        }

        /// <summary>Short fingerprint of <see cref="Json"/> (FNV-1a), shown by reloadconfig and checked by the tests.</summary>
        public static uint Hash => Fingerprint(Json);

        public static string DefaultsJson()
        {
            TextAsset asset = Resources.Load<TextAsset>(DefaultsResource);
            if (asset == null)
            {
                throw new InvalidOperationException("Resources/" + DefaultsResource + ".json is missing.");
            }
            return asset.text;
        }

        /// <summary>Server and host: reads the runtime copy in a folder (creating it from the defaults when missing). Returns null or the problem.</summary>
        public static string LoadRuntime(string folder)
        {
            string path = Path.Combine(folder, FileName);
            string json;
            try
            {
                if (!File.Exists(path))
                {
                    json = DefaultsJson();
                    File.WriteAllText(path, json, new UTF8Encoding(false));
                }
                else
                {
                    json = File.ReadAllText(path);
                }
            }
            catch (IOException e)
            {
                Apply(DefaultsJson(), out _);
                return FileName + " could not be read (" + e.Message + "); the defaults are used.";
            }
            catch (UnauthorizedAccessException e)
            {
                Apply(DefaultsJson(), out _);
                return FileName + " could not be read (" + e.Message + "); the defaults are used.";
            }
            return Apply(Upgraded(json), out string error) ? null : error;
        }

        /// <summary>A kept file with everything it does not have yet, also whole new models; the file itself is left alone.</summary>
        public static string Upgraded(string json)
        {
            try
            {
                VehicleConfig old = VehicleConfig.Parse(json);
                int had = old.version;
                if (!old.Upgrade(VehicleConfig.Parse(DefaultsJson()), out string added))
                {
                    return json;
                }
                if (had < VehicleConfig.CurrentVersion)
                {
                    Debug.Log(FileName + " is from an older version: what it does not have yet comes from this version, the other numbers are kept.");
                }
                if (added.Length > 0)
                {
                    Debug.Log(FileName + " does not have " + added + "; the built-in numbers are used for it. The file itself is not changed.");
                }
                return JsonUtility.ToJson(old);
            }
            catch (FormatException)
            {
                // Apply refuses it and says why.
                return json;
            }
        }

        /// <summary>Uses new numbers. False (with the reason) when they cannot be used; the old numbers stay then.</summary>
        public static bool Apply(string json, out string error)
        {
            VehicleConfig parsed;
            try
            {
                parsed = VehicleConfig.Parse(json);
            }
            catch (FormatException e)
            {
                error = e.Message;
                if (current == null && json != DefaultsJsonSafe())
                {
                    Apply(DefaultsJson(), out _);
                }
                return false;
            }
            current = parsed;
            currentJson = json;
            tunings = new VehicleTuning[parsed.models.Length, VehicleConfig.MaxLevel];
            tuned.Clear();
            Generation++;
            error = null;
            Changed?.Invoke();
            return true;
        }

        /// <summary>The simulation numbers for a model at a handling level (cached until the config changes).</summary>
        public static VehicleTuning Tuning(int modelIndex, int level)
        {
            VehicleConfig config = Current;
            modelIndex = Mathf.Clamp(modelIndex, 0, config.models.Length - 1);
            level = Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            VehicleTuning tuning = tunings[modelIndex, level - 1];
            if (tuning == null)
            {
                tuning = VehicleTuning.From(config, modelIndex, level);
                tunings[modelIndex, level - 1] = tuning;
            }
            return tuning;
        }

        /// <summary>The same for a car that a garage worked on. Cars that were tuned alike share their numbers.</summary>
        public static VehicleTuning Tuning(int modelIndex, int level, CarTuning tuning)
        {
            CarTuning driving = tuning.Driving;
            if (driving.IsStandard)
            {
                return Tuning(modelIndex, level);
            }
            VehicleConfig config = Current;
            (int, int, ulong) key = (Mathf.Clamp(modelIndex, 0, config.models.Length - 1), Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel), driving.Pack());
            if (!tuned.TryGetValue(key, out VehicleTuning numbers))
            {
                numbers = VehicleTuning.From(config, key.Item1, key.Item2, driving);
                tuned[key] = numbers;
            }
            return numbers;
        }

        public static uint Fingerprint(string text)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < text.Length; i++)
            {
                hash = (hash ^ text[i]) * 16777619u;
            }
            return hash;
        }

        private static string DefaultsJsonSafe()
        {
            try
            {
                return DefaultsJson();
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}
