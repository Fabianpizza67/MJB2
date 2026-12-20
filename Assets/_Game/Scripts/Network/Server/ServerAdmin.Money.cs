#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>Giving and taking money, with the console commands and the F10 panel (admins only). The rules are in AdminMoney.</summary>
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
            return await MoveMoney(by, order);
        }

        /// <summary>Step one in the panel: who and how much. The lines are "ok", the username, the question and the fields for step two; or only the reason why not.</summary>
        private async Task<List<string>> CheckPanelMoney(string name, string what, string amount)
        {
            AdminMoney.Order order = AdminMoney.ReadPanel(name, what, amount, host.Config.admin_money_max_euros, out string problem);
            if (order == null)
            {
                return new List<string> { problem };
            }
            List<CharacterInfo> stored = await Task.Run(() => host.Store.FindCharacters(order.name));
            CharacterInfo who = AdminMoney.Find(order, stored, CharacterService.Current.Entries, out problem);
            return who == null ? new List<string> { problem } : new List<string> { "ok", who.username, AdminMoney.Question(order, who), what, amount };
        }

        private async Task<string> MovePanelMoney(string by, string name, string what, string amount)
        {
            AdminMoney.Order order = AdminMoney.ReadPanel(name, what, amount, host.Config.admin_money_max_euros, out string problem);
            return order == null ? problem : await MoveMoney(by, order);
        }

        private async Task<string> MoveMoney(string by, AdminMoney.Order order)
        {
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
