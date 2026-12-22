#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Life;
using CityGame.Server;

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
            ServerLog.Info("Daily life: " + life.Summary());
        }

        private static void StopLife()
        {
            LifeWorld.Logged -= ServerLog.Info;
            LifeWorld.End();
        }
    }
}
#endif
