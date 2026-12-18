#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using CityGame.Server;
using CityGame.World;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Clock and weather commands, from the console and the F10 panel: settime, freezetime, unfreezetime, setweather. The server
    /// changes its synced clock and weather (every client follows), writes the admin log and saves the world at once.
    /// </summary>
    public sealed partial class ServerAdmin
    {
        public const string WorldHelp =
              "  settime <HH:MM|morning|noon|evening|night>   move the clock (settime alone shows it)\n"
            + "  freezetime / unfreezetime            stop the clock where it is / let it run on\n"
            + "  setweather <clear|rain|storm>        change the weather for everybody\n";

        private static readonly string[] WorldCommandNames = { "settime", "freezetime", "unfreezetime", "setweather" };

        public static bool IsWorldCommand(string name)
        {
            return Array.IndexOf(WorldCommandNames, name) >= 0;
        }

        /// <summary>A world, phone or health command from the F10 panel (the whole line, split over the three text fields).</summary>
        private string RunWorldLine(string by, string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command != null && IsPlayerCommand(command.name))
            {
                return RunPlayerCommand(by, command.name, command.args);
            }
            if (command == null || !IsWorldCommand(command.name))
            {
                return WorldHelp.TrimEnd('\n');
            }
            return RunWorldCommand(by, command.name, command.args);
        }

        private string RunWorldCommand(string by, string name, List<string> args)
        {
            DayNightCycle clock = DayNightCycle.Instance;
            WeatherState weather = WeatherState.Instance;
            if (clock == null || weather == null)
            {
                return "The clock and the weather are not running.";
            }
            switch (name)
            {
                case "settime":
                    if (args.Count != 1 || !WorldControlRules.TryParseTime(args[0], out float hours))
                    {
                        return "Use: settime <" + WorldControlRules.TimeWords + ">. " + WorldStatus(clock, weather);
                    }
                    clock.ServerSetHours(hours);
                    Changed(by, "settime " + WorldControlRules.FormatTime(hours));
                    return "The time is now " + WorldControlRules.FormatTime(hours) + (clock.Frozen ? " (the clock stays frozen)." : ".");
                case "freezetime":
                    if (args.Count != 0)
                    {
                        return "Use: freezetime";
                    }
                    if (clock.Frozen)
                    {
                        return "The clock is already frozen at " + WorldControlRules.FormatTime(clock.ServerHours) + ".";
                    }
                    clock.ServerFreeze(true);
                    Changed(by, "freezetime at " + WorldControlRules.FormatTime(clock.ServerHours));
                    return "The clock is frozen at " + WorldControlRules.FormatTime(clock.ServerHours) + ".";
                case "unfreezetime":
                    if (args.Count != 0)
                    {
                        return "Use: unfreezetime";
                    }
                    if (!clock.Frozen)
                    {
                        return "The clock is already running.";
                    }
                    clock.ServerFreeze(false);
                    Changed(by, "unfreezetime at " + WorldControlRules.FormatTime(clock.ServerHours));
                    return "The clock runs again from " + WorldControlRules.FormatTime(clock.ServerHours) + ".";
                case "setweather":
                    if (args.Count != 1 || !WorldControlRules.TryParseWeather(args[0], out WeatherSetting setting))
                    {
                        return "Use: setweather <" + WorldControlRules.WeatherWords + ">. " + WorldStatus(clock, weather);
                    }
                    weather.SetWeather(setting);
                    Changed(by, "setweather " + WorldControlRules.WeatherName(setting));
                    return "The weather is now " + WorldControlRules.WeatherName(setting) + ".";
                default:
                    return WorldHelp.TrimEnd('\n');
            }
        }

        private static string WorldStatus(DayNightCycle clock, WeatherState weather)
        {
            return "Now: " + WorldControlRules.FormatTime(clock.ServerHours) + (clock.Frozen ? " (frozen)" : string.Empty)
                + ", " + WorldControlRules.WeatherName(weather.Setting) + ", day " + clock.DayCount + ".";
        }

        private void Changed(string by, string action)
        {
            Log(by, action);
            host.SaveWorldNow();
        }
    }
}
#endif
