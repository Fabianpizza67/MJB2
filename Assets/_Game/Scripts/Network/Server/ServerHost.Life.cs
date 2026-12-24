#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.IO;
using CityGame.Life;
using CityGame.Server;
using CityGame.Town;

namespace CityGame.Network.Server
{
    /// <summary>Items, hunger, jobs and the law: life.config.json next to the server, then everything that was stored.</summary>
    public partial class ServerHost
    {
        private void StartLife(LifeData data)
        {
            LifeConfig rules = LifeConfig.Load(BaseFolder, out string problem);
            if (problem != null)
            {
                ServerLog.Warning(LifeConfig.FileName + ": " + problem + " The built-in numbers are used.");
            }
            LifeWorld.Logged += ServerLog.Info;
            LifeWorld life = LifeWorld.Begin(new LifeSaver(queue), data, rules);
            life.OpenWallet = (account, cash, bank) => wallet.Load(account, cash, bank);
            RestoreTown(life);
            ServerLog.Info("Daily life: " + life.Summary());
        }

        /// <summary>What admins set for the people and traffic of the computer: a small file next to the server, no secret and no part of the database.</summary>
        private void RestoreTown(LifeWorld life)
        {
            string file = Path.Combine(BaseFolder, TownWorld.SettingsFile);
            TownWorld.Keep = json => File.WriteAllText(file, json);
            try
            {
                life.Town.Restore(File.Exists(file) ? File.ReadAllText(file) : null);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                ServerLog.Warning(TownWorld.SettingsFile + " could not be read: " + e.Message);
            }
        }

        private static void StopLife()
        {
            TownWorld.Keep = null;
            LifeWorld.Logged -= ServerLog.Info;
            LifeWorld.End();
        }
    }
}
#endif
