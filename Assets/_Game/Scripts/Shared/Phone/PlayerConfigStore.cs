using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>
    /// The phone and health numbers in use on the server (and in host mode). The runtime copy player.config.json stands next to the
    /// executable and is written with the defaults when missing. A broken file is refused and the old numbers stay.
    /// Clients never need the file: the server sends the few limits they show.
    /// </summary>
    public static class PlayerConfigStore
    {
        public const string FileName = "player.config.json";

        public static PlayerConfig Current { get; private set; } = new PlayerConfig();

        public static string DefaultsJson()
        {
            return JsonUtility.ToJson(new PlayerConfig(), true);
        }

        /// <summary>Reads the runtime copy in a folder. Returns null or the problem.</summary>
        public static string LoadRuntime(string folder)
        {
            string path = Path.Combine(folder, FileName);
            try
            {
                if (!File.Exists(path))
                {
                    File.WriteAllText(path, DefaultsJson() + "\n", new UTF8Encoding(false));
                }
                return Apply(File.ReadAllText(path), out string error) ? null : error;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return FileName + " could not be read (" + e.Message + "); the numbers in use stay.";
            }
        }

        public static bool Apply(string json, out string error)
        {
            try
            {
                Current = PlayerConfig.Parse(json);
                error = null;
                return true;
            }
            catch (FormatException e)
            {
                error = e.Message;
                return false;
            }
        }

        public static void Use(PlayerConfig config)
        {
            Current = config ?? new PlayerConfig();
        }
    }
}
