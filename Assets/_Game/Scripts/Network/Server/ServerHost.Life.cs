#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.IO;
using CityGame.Life;
using CityGame.Net;
using CityGame.Server;
using CityGame.Town;
using CityGame.Tv;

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
            OpenMedia(life);
            RestoreTown(life, town);
            ServerLog.Info("Daily life: " + life.Summary());
        }

        /// <summary>A file of a recording or video that the database does not know is thrown away after this many days: an older backup of the database may be back.</summary>
        private const double OrphanDays = 14d;

        /// <summary>Recordings and web videos are files, not rows: the database stays small. Without the folder everything else works.</summary>
        private void OpenMedia(LifeWorld life)
        {
            string home = Path.DirectorySeparatorChar == '/' ? Environment.GetEnvironmentVariable("HOME") : null;
            string folder = !string.IsNullOrWhiteSpace(config.media_dir) ? FullPath(config.media_dir) : Path.Combine(string.IsNullOrEmpty(home) ? BaseFolder : home, "media");
            try
            {
                PictureSaver disk = new PictureSaver(queue, store, folder);
                life.Tv.UseMedia(new TvMedia(folder) { Free = disk.FreeMb }, OrphanDays);
                life.Tv.Fetcher = Tv.Videos.VideoFetcher.Fetch;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                ServerLog.Warning("Television: the folder for recordings cannot be used (" + e.GetType().Name + "). Nothing is recorded.");
            }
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
