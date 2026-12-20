#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The console's money commands. Only on the server console, not in the F10 panel. The rules are in AdminMoney.</summary>
    public sealed partial class ServerAdmin
    {
        private const string MoneyHelp =
              "  givemoney <name> <euros> [cash]      money for a character, in the bank or as cash (also offline)\n"
            + "  takemoney <name> <euros> [cash]      takes it away, never below zero\n";

        private async Task<string> AdjustMoney(string by, bool give, List<string> args)
        {
            AdminMoney.Order order = AdminMoney.Read(give, args, host.Config.admin_money_max_euros, out string problem);
            if (order == null)
            {
                return problem;
            }
            List<CharacterInfo> stored = await Task.Run(() => host.Store.FindCharacters(order.name));
            string answer = AdminMoney.Run(order, stored, CharacterService.Current.Entries, host.Wallet, line => Log(by, line), out CharacterInfo who);
            OnlineSession session = who != null ? host.Sessions.FindName(who.username) : null;
            if (session != null)
            {
                PlayerMessages.Send(session.clientId, AdminMoney.PlayerText);
            }
            return answer;
        }
    }
}
#endif
