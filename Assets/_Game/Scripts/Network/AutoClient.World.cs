#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using CityGame.Player;
using CityGame.World;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Clock and weather steps of the test client: world (what this client sees: time, frozen, weather) and adminworld followed by a
    /// command line (sent through the F10 panel's request, as an admin would; the answer is printed).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator WorldStep(string[] words)
        {
            switch (words[0])
            {
                case "world":
                {
                    DayNightCycle clock = DayNightCycle.Instance;
                    WeatherState weather = WeatherState.Instance;
                    Say("world " + (clock != null ? WorldControlRules.FormatTime(clock.ServerHours) : "-") + " frozen " + (clock != null && clock.Frozen)
                        + " weather " + (weather != null ? WorldControlRules.WeatherName(weather.Setting) : "-"));
                    break;
                }
                case "adminworld":
                {
                    string[] answer = null;
                    Action<AdminRequest, string[]> heard = (request, lines) =>
                    {
                        if (request == AdminRequest.World)
                        {
                            answer = lines;
                        }
                    };
                    PlayerAdmin.Local.Answered += heard;
                    PlayerAdmin.Local.Ask(AdminRequest.World, string.Join(" ", words, 1, words.Length - 1));
                    float until = Time.unscaledTime + 10f;
                    while (answer == null && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    if (PlayerAdmin.Local != null)
                    {
                        PlayerAdmin.Local.Answered -= heard;
                    }
                    Say("adminworld " + (answer == null ? "no answer" : string.Join(" ", answer)));
                    break;
                }
                default:
                    Say("unknown step " + words[0]);
                    break;
            }
        }
    }
}
#endif
