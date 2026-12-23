using System.Collections.Generic;
using System.Threading.Tasks;

namespace CityGame.Server
{
    /// <summary>What the admin API needs from the running game. Everything here is called on the game thread.</summary>
    public interface IAdminAppBackend
    {
        /// <summary>Players, uptime and tick times.</summary>
        void FillStatus(AdminAppStatus status);

        List<AdminAppPlayer> AppPlayers();

        Task<string> AppKick(string name, string reason);

        Task<string> AppBan(string name, string duration, string reason);

        Task<string> AppUnban(string name);

        List<AdminAppReport> AppReports();

        string AppClearReport(long id);

        /// <summary>Runs one console line and returns what the console would show.</summary>
        Task<string> AppCommand(string line);

        /// <summary>Tells the players and restarts the server a little later.</summary>
        string AppRestart();
    }
}
