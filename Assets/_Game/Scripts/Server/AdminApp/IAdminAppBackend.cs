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

        /// <summary>The reported pictures, the oldest first, without the pictures themselves.</summary>
        List<AdminAppPicture> AppPictures();

        /// <summary>A reported picture is fine (true) or goes for good (false).</summary>
        string AppJudgePicture(long id, bool keep);

        /// <summary>Runs one console line and returns what the console would show.</summary>
        Task<string> AppCommand(string line);

        /// <summary>Tells the players and restarts the server a little later.</summary>
        string AppRestart();
    }
}
