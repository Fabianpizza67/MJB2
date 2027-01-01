#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Life;
using CityGame.Net;
using CityGame.Server;
using CityGame.Town;

namespace CityGame.Network.Server
{
    /// <summary>Items, hunger, jobs and the law: life.config.json next to the server, then everything that was stored.</summary>
    public partial class ServerHost
    {
        private void StartLife(LifeData data, SavedTown town)
        {
            LifeConfig rules = LifeConfig.Load(BaseFolder, out string problem);
            if (problem != null)
            {
                ServerLog.Warning(LifeConfig.FileName + ": " + problem + " The built-in numbers are used.");
            }
            LifeWorld.Logged += ServerLog.Info;
            LifeWorld life = LifeWorld.Begin(new LifeSaver(queue), data, rules);
            life.OpenWallet = (account, cash, bank) => wallet.Load(account, cash, bank);
            life.Pictures.Vault = new PictureSaver(queue, store, BaseFolder);
            RestoreTown(life, town);
            ServerLog.Info("Daily life: " + life.Summary());
        }

        /// <summary>What admins changed for the people and traffic of the computer comes from the database, over the numbers of life.config.json.</summary>
        private void RestoreTown(LifeWorld life, SavedTown town)
        {
            TownWorld.Keep = changed => queue.Add(new TownJob { town = changed });
            life.Town.Restore(town);
            if (life.Town.IsChanged)
            {
                ServerLog.Info("Town, as admins set it: " + life.Town.Settings());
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
