using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Server;
using CityGame.World;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The clock and weather part of the online play test: the console moves and freezes the clock and refuses a wrong time; a player
    /// who is not an admin is refused through the F10 request; once made an admin, the same request sets a storm; the client sees
    /// 23:00, frozen and storm; the admin log has the actions; after a restart the clock is still frozen at 23:00 and it still storms.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task WorldPlayThrough(ServerConfig settings, IGameStore store)
        {
            string name = "Wa_" + System.Guid.NewGuid().ToString("N").Substring(0, 6);
            string log = Path.GetFullPath("Temp/online-world.log");
            File.Delete(log);
            ServerHost host = await StartServer(settings, store);
            Process client = StartClient("register " + name + " password1;login " + name + " password1;wait 2;adminworld setweather clear;wait 8;"
                + "adminworld setweather storm;wait 3;world;quit", log);
            try
            {
                await Until(() => Player(host, name) != null && Entry(host, name) != null && Entry(host, name).inWorld, "player in the world");
                Check((await host.Admin.Execute("settime 23:00")).Contains("23:00"), "console: settime 23:00");
                Check((await host.Admin.Execute("freezetime")).Contains("frozen at 23:00"), "console: freezetime");
                Check((await host.Admin.Execute("settime lunch")).StartsWith("Use: settime"), "console: settime refuses a word it does not know");
                Check((await host.Admin.Execute("setweather snow")).StartsWith("Use: setweather"), "console: setweather refuses snow");
                Check(DayNightCycle.Instance.Frozen && Mathf.Abs(DayNightCycle.Instance.ServerHours - 23f) < 0.01f, "clock: frozen at 23:00 on the server");
                await Task.Delay(5000);
                Check(!WeatherState.Instance.IsStorm, "panel: a player who is not an admin cannot change the weather");
                await host.Admin.Execute("setadmin " + name + " true");
                await Until(() => WeatherState.Instance.IsStorm, "the admin sets a storm through the panel request", 30f);
                Check(WeatherState.Instance.IsRaining, "weather: a storm rains");
                await Exited(client);
                client = null;
                string seen = File.Exists(log) ? File.ReadAllText(log) : string.Empty;
                Check(seen.Contains("adminworld Admins only."), "client: the request is refused before the player is an admin");
                Check(seen.Contains("adminworld The weather is now storm."), "client: the admin's request is answered");
                Check(seen.Contains("world 23:00 frozen True weather storm"), "client: sees 23:00, the frozen clock and the storm");
                var admin = host.Store.RecentLog(LogKind.Admin, 50);
                Check(admin.Exists(l => l.Contains("settime 23:00")) && admin.Exists(l => l.Contains("freezetime")) && admin.Exists(l => l.Contains("setweather storm")),
                    "admin log: settime, freezetime and setweather are written down");

                await StopServer(host);
                host = await StartServer(settings, store);
                Check(DayNightCycle.Instance.Frozen && Mathf.Abs(DayNightCycle.Instance.ServerHours - 23f) < 0.02f, "restart: the clock is still frozen at 23:00");
                Check(WeatherState.Instance.IsStorm && WeatherState.Instance.IsRaining, "restart: it still storms");
                Check((await host.Admin.Execute("unfreezetime")).Contains("runs again from 23:00") && !DayNightCycle.Instance.Frozen, "console: unfreezetime");
                Check((await host.Admin.Execute("setweather clear")).Contains("clear") && !WeatherState.Instance.IsRaining, "console: setweather clear");
            }
            finally
            {
                await Exited(client);
            }
            await StopServer(host);
        }
    }
}
