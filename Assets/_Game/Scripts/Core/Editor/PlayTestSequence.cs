using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// Runs the Play mode tests one after the other in an editor that is open with a Game tab (they need one: menus and clicks do not work in
    /// -batchmode): Unity -projectPath ... -executeMethod CityGame.Core.EditorTools.PlayTestSequence.Run (no -batchmode, no -quit). Every test prints
    /// a "... PLAYTEST PASS/FAIL" line; the summary is in Logs/playtests.txt and the editor exits at the end. The state survives the domain
    /// reload of entering Play mode (SessionState).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayTestSequence
    {
        private const string ActiveKey = "CityGame.PlayTestSequence.Active";
        private const string IndexKey = "CityGame.PlayTestSequence.Index";
        private const string StartedKey = "CityGame.PlayTestSequence.Started";
        private const string ResultsKey = "CityGame.PlayTestSequence.Results";
        private const string WaitingKey = "CityGame.PlayTestSequence.Waiting";
        private const double TimeoutSeconds = 1500d;

        private static readonly string[] Names =
        {
            "Animation", "PhoneHealth", "Movement", "PhoneClick", "Shop", "Cabin", "CarRadio", "CarLook", "Driving", "Roads", "Vehicle"
        };

        private static readonly Action[] Starts =
        {
            CityGame.Characters.EditorTools.AnimationPlayTest.Run,
            CityGame.Health.EditorTools.PhoneHealthPlayTest.Run,
            CityGame.Network.Server.EditorTools.MovementPlayTest.Run,
            CityGame.Phones.EditorTools.PhoneClickPlayTest.Run,
            CityGame.Shop.EditorTools.ShopPlayTest.Run,
            CityGame.Vehicles.Editor.CabinPlayTest.Run,
            CityGame.Vehicles.Editor.CabinPlayTest.RunRadio,
            CityGame.Vehicles.EditorTools.CarLookPlayTest.Run,
            CityGame.Vehicles.EditorTools.DrivingPlayTest.Run,
            CityGame.Vehicles.EditorTools.RoadsPlayTest.Run,
            CityGame.Vehicles.EditorTools.VehiclePlayTest.Run
        };

        static PlayTestSequence()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }

        [MenuItem("City/Run All Play Tests One By One", priority = 120)]
        public static void Run()
        {
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(IndexKey, -1);
            SessionState.SetString(ResultsKey, string.Empty);
            SessionState.SetBool(WaitingKey, false);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Neighbourhood.unity", OpenSceneMode.Single);
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            if (!SessionState.GetBool(ActiveKey, false) || !SessionState.GetBool(WaitingKey, false))
            {
                return;
            }
            bool pass = text.Contains("PLAYTEST PASS");
            bool fail = text.Contains("PLAYTEST FAIL");
            if (!pass && !fail)
            {
                return;
            }
            // A failing test prints its details after the first line; only the first line counts as the result.
            if (SessionState.GetBool(WaitingKey, false))
            {
                SessionState.SetBool(WaitingKey, false);
                int index = SessionState.GetInt(IndexKey, 0);
                string first = text.Split('\n')[0];
                Append(Names[index] + ": " + first);
            }
        }

        private static void Append(string line)
        {
            SessionState.SetString(ResultsKey, SessionState.GetString(ResultsKey, string.Empty) + line + "\n");
            Debug.Log("PLAYTESTSEQ " + line);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false) || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            bool waiting = SessionState.GetBool(WaitingKey, false);
            if (waiting)
            {
                double elapsed = EditorApplication.timeSinceStartup - Convert.ToDouble(SessionState.GetString(StartedKey, "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (elapsed > TimeoutSeconds)
                {
                    SessionState.SetBool(WaitingKey, false);
                    Append(Names[SessionState.GetInt(IndexKey, 0)] + ": TIMEOUT after " + (int)elapsed + " s");
                    EditorApplication.isPlaying = false;
                }
                return;
            }
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            int next = SessionState.GetInt(IndexKey, -1) + 1;
            if (next >= Starts.Length)
            {
                Finish();
                return;
            }
            SessionState.SetInt(IndexKey, next);
            SessionState.SetBool(WaitingKey, true);
            SessionState.SetString(StartedKey, EditorApplication.timeSinceStartup.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("PLAYTESTSEQ starting " + Names[next]);
            try
            {
                Starts[next]();
            }
            catch (Exception e)
            {
                SessionState.SetBool(WaitingKey, false);
                Append(Names[next] + ": threw " + e.Message);
            }
        }

        private static void Finish()
        {
            SessionState.SetBool(ActiveKey, false);
            string results = SessionState.GetString(ResultsKey, string.Empty);
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "playtests.txt");
            File.WriteAllText(path, results);
            bool failed = results.Contains("FAIL") || results.Contains("TIMEOUT") || results.Contains("threw");
            Debug.Log("PLAYTESTSEQ DONE\n" + results);
            EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
