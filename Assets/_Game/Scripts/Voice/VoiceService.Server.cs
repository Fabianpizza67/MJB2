#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Server;

namespace CityGame.Voice
{
    /// <summary>The parts of the voice service that need the server's settings and store (not in client builds).</summary>
    public static class VoiceServerLink
    {
        public static VoiceSettingsOnServer SettingsOf(ServerConfig config)
        {
            return new VoiceSettingsOnServer
            {
                enabled = config.voice_enabled, rangeMetres = config.voice_range_m, maxTalkers = config.voice_max_talkers_per_listener,
                bitrateCap = config.voice_bitrate_cap, groupCallMax = config.group_call_max
            };
        }

        public static void Apply(ServerConfig config)
        {
            VoiceService.Apply(SettingsOf(config));
        }

        /// <summary>The online server stores what the voice service changes.</summary>
        public static WriteJob JobOf(VoiceChange change)
        {
            if (change.serverMute)
            {
                return new VoiceServerMuteJob { accountId = change.accountId, until = change.until };
            }
            return new VoiceMuteJob { accountId = change.accountId, mutedAccountId = change.mutedAccountId, name = change.name, delete = change.delete };
        }
    }
}
#endif
