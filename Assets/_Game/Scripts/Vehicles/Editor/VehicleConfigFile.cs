using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Writes a kept vehicles.config.json again as a full file of the current version, with the numbers the server really uses. In batch mode:
    /// -executeMethod CityGame.Vehicles.EditorTools.VehicleConfigFile.Write -from old.json -to new.json. A file of the current version is no longer
    /// changed in memory when it is read, so after this every edit in it counts.
    /// </summary>
    public static class VehicleConfigFile
    {
        [MenuItem("City/Vehicles/Write an Old vehicles.config.json as a Current One", priority = 44)]
        public static void Pick()
        {
            string from = EditorUtility.OpenFilePanel("The old file", "server", "json");
            string to = from.Length > 0 ? EditorUtility.SaveFilePanel("The new file", "server", "vehicles.config.new.json", "json") : string.Empty;
            if (to.Length > 0)
            {
                Convert(from, to);
            }
        }

        public static void Write()
        {
            string[] args = Environment.GetCommandLineArgs();
            Convert(args[Array.IndexOf(args, "-from") + 1], args[Array.IndexOf(args, "-to") + 1]);
        }

        private static void Convert(string from, string to)
        {
            string used = VehicleConfigStore.Upgraded(File.ReadAllText(from));
            string text = Tidy(JsonUtility.ToJson(VehicleConfig.Parse(used), true));
            string again = VehicleConfigStore.Upgraded(text);
            bool same = JsonUtility.ToJson(VehicleConfig.Parse(again)) == JsonUtility.ToJson(VehicleConfig.Parse(used));
            if (!same || again != text)
            {
                Debug.LogError("FAILED: the new file does not give the same numbers.");
                return;
            }
            File.WriteAllText(to, text, new UTF8Encoding(false));
            Debug.Log("OK vehicles.config.json: version " + VehicleConfig.CurrentVersion + ", " + VehicleConfig.Parse(text).models.Length + " models, the same numbers as the server reads from the old file");
        }

        /// <summary>Short numbers and lists of numbers on one line.</summary>
        private static string Tidy(string json)
        {
            json = Regex.Replace(json, @"(?<=[\s:\[])-?\d+\.\d+(e[-+]?\d+)?(?=[\s,\]\}])", m => float.Parse(m.Value, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));
            json = Regex.Replace(json, @"\[\s*(-?[\d.eE+-]+(?:,\s*-?[\d.eE+-]+)*)\s*\]", m => "[" + Regex.Replace(m.Groups[1].Value, @",\s*", ", ") + "]");
            return json.Replace("\r\n", "\n") + "\n";
        }
    }
}
