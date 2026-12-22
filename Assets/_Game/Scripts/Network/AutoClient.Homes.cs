#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using CityGame.Economy;
using CityGame.Homes;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Apartment and bank steps of the test client: untilhome (waits for the own apartment), home (what it knows about doors, keys and people who
    /// left), homeask what number (ToggleLock, Ring, Knock, BuyCopy, ReplaceLost, Give, Drop), atm in|out cents, atmrush out cents times (all in
    /// one moment, and does not wait for an answer).
    /// </summary>
    public partial class AutoClient
    {
        private static string homeAnswer;

        private static IEnumerator HomeStep(string[] words)
        {
            CityServicesNet city = CityServicesNet.Instance;
            switch (words[0])
            {
                case "untilhome":
                    yield return WaitFor(() => HomeClient.OwnFlat != 0);
                    Say("untilhome " + HomeClient.OwnFlat);
                    break;
                case "home":
                    Say("home " + HomeClient.OwnFlat + " keys " + HomeClient.Keys.Length + " left " + (LeftBehindNet.Instance != null ? LeftBehindNet.Instance.Count : -1));
                    break;
                case "homeask":
                    yield return Answer(() => city.Ask((HomeRequest)Enum.Parse(typeof(HomeRequest), words[1]), words.Length > 2 && words[2] != "own" ? (int)Number(words, 2) : HomeClient.OwnFlat));
                    Say("homeask " + words[1] + ": " + homeAnswer);
                    break;
                case "atm":
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Answer(() => city.MoveMoney(words[1] == "in", (long)Number(words, 2)));
                    Say("atm " + homeAnswer);
                    break;
                case "atmrush":
                    for (int i = 0; i < (int)Number(words, 3); i++)
                    {
                        city.MoveMoney(words[1] == "in", (long)Number(words, 2));
                    }
                    Say("atmrush sent");
                    break;
                default:
                    yield return RoadStep(words);
                    break;
            }
        }

        private static IEnumerator Answer(Action ask)
        {
            homeAnswer = null;
            Action<bool, string> listen = (ok, text) => homeAnswer = (ok ? "ok " : "refused ") + text;
            CityServicesNet.Answered += listen;
            ask();
            yield return WaitFor(() => homeAnswer != null);
            CityServicesNet.Answered -= listen;
        }
    }
}
#endif
