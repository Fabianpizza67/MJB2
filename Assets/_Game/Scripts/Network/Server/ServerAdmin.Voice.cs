#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Threading.Tasks;
using CityGame.Net;
using CityGame.Server;
using CityGame.Voice;

namespace CityGame.Network.Server
{
    /// <summary>The moderators' voice commands: switch a player's voice off or on (saved), and read when they spoke. No sound is ever kept.</summary>
    public sealed partial class ServerAdmin
    {
        private const int DefaultVoiceMuteMinutes = 60;
        private const int LongestVoiceMuteMinutes = 60 * 24 * 365;

        private async Task<string> VoiceMute(string by, string name, string duration)
        {
            int minutes = DefaultVoiceMuteMinutes;
            if (duration == "perm")
            {
                minutes = VoiceService.Forever;
            }
            else if (duration.Length > 0 && (!int.TryParse(duration, out minutes) || minutes < 1 || minutes > LongestVoiceMuteMinutes))
            {
                return "Use a number of minutes (1 to " + LongestVoiceMuteMinutes + ") or perm.";
            }
            AccountRecord account = await FindForVoice(name);
            if (account == null)
            {
                return "There is no account called " + name + ".";
            }
            if (IsSelf(by, account.username))
            {
                return "You cannot voice mute yourself.";
            }
            VoiceService.Current.ServerMute(account.id, minutes);
            Log(by, "voicemute " + account.username + " " + (minutes == VoiceService.Forever ? "perm" : minutes + " minutes"));
            return account.username + " cannot be heard " + (minutes == VoiceService.Forever ? "until you lift it." : "for " + minutes + " minutes.");
        }

        private async Task<string> VoiceUnmute(string by, string name)
        {
            AccountRecord account = await FindForVoice(name);
            if (account == null)
            {
                return "There is no account called " + name + ".";
            }
            VoiceService.Current.ServerMute(account.id, 0);
            Log(by, "voiceunmute " + account.username);
            return account.username + " can be heard again.";
        }

        private string VoiceMarks(string name)
        {
            OnlineSession session = host.Sessions.FindName(name);
            return session == null ? name + " is not online." : session.username + ":\n" + VoiceService.Current.MarksOf(session.clientId).TrimEnd('\n');
        }

        private async Task<AccountRecord> FindForVoice(string name)
        {
            if (AccountRules.CheckUsername(name) != null)
            {
                return null;
            }
            return await Task.Run(() => host.Store.FindAccount(name));
        }
    }
}

#endif
