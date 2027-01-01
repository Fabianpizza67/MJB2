using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using UnityEngine;

namespace CityGame.Server
{
    /// <summary>
    /// Settings of the dedicated server, read from server.config.json next to the executable. Every field can be
    /// overridden with an environment variable: CITY_ plus the field name in capitals (CITY_DB_PASSWORD).
    /// The real file is git-ignored; only server.config.example.json is in the repository.
    /// </summary>
    [Serializable]
    public class ServerConfig
    {
        public const string FileName = "server.config.json";
        public const string EnvironmentPrefix = "CITY_";

        public int game_port = 7790;

        /// <summary>Address and port the auth API listens on, e.g. 0.0.0.0:8080 or 127.0.0.1:8080.</summary>
        public string auth_bind = "0.0.0.0:8080";

        /// <summary>Only requests from these addresses may tell us the real client address (the nginx host).</summary>
        public string[] trusted_proxy_ips = new string[0];

        public int max_players = 32;

        public string db_host = "127.0.0.1";
        public int db_port = 3306;
        public string db_name = "cityserver";
        public string db_user = "cityserver";
        public string db_password = string.Empty;

        public int login_log_days = 30;
        public int money_log_days = 90;
        public int admin_log_days = 365;

        /// <summary>Where the nightly backup script puts its files (the server itself only reports the folder).</summary>
        public string backup_dir = "/var/backups/cityserver";

        /// <summary>Folder of the rolling server log, relative to the executable unless absolute.</summary>
        public string log_dir = "ServerLogs";

        /// <summary>Folder for the recordings of television channels and the web videos that the admin approved. Empty: the folder media in the home folder of the service, or beside the server.</summary>
        public string media_dir = "";

        /// <summary>Lowest car handling level anyone may drive with (1 arcade .. 5 realistic). Players may always choose higher.</summary>
        public int min_handling_level = 1;

        /// <summary>Above this many cars in the world the log warns once (cars never despawn; there is no hard limit).</summary>
        public int vehicle_warning_count = 150;

        /// <summary>The most one givemoney or takemoney command can move, in whole euros.</summary>
        public int admin_money_max_euros = 1000000;

        /// <summary>What an inviter (not an admin) may do: codes that still work at the same time, uses per code, days until a code ends.</summary>
        public int inviter_max_active_invites = 10;
        public int inviter_max_uses_per_invite = 5;
        public int inviter_max_expiry_days = 30;

        /// <summary>Wrong invite codes from one address: so many within these minutes, then no registering from there for so long.</summary>
        public int invite_wrong_tries = 10;
        public int invite_wrong_window_minutes = 10;
        public int invite_wrong_block_minutes = 15;

        /// <summary>Voice chat: on or off, how far a voice carries (metres), how many people one listener hears at once, the most one talker may send
        /// (bits per second) and the most people in one phone call. Read again by reloadconfig.</summary>
        public bool voice_enabled = true;
        public float voice_range_m = 25f;
        public int voice_max_talkers_per_listener = 8;
        public int voice_bitrate_cap = 64000;
        public int group_call_max = 8;

        /// <summary>A player whose computer says nothing for this many seconds is out of the game.</summary>
        public int dead_connection_seconds = 10;

        /// <summary>Somebody who logs in with the right password takes the place of their own old connection when that says nothing for this many seconds.</summary>
        public int takeover_silence_seconds = 3;

        /// <summary>The username of the one account that may pair a device with the private admin API. Empty = that API does not exist.</summary>
        public string admin_owner = string.Empty;

        /// <summary>The key file of the Firebase service account for notifications to that device. Empty or missing = no notifications.</summary>
        public string fcm_service_account_file = string.Empty;

        /// <summary>Money warnings, in whole euros: one move of at least this much, and a player who gets at least this much within an hour.</summary>
        public int warn_move_euros = 100000;
        public int warn_hour_euros = 250000;

        /// <summary>Reads the file (missing = defaults) and the environment. Throws FormatException with a clear text.</summary>
        public static ServerConfig Load(string path, Func<string, string> environment)
        {
            ServerConfig config = new ServerConfig();
            if (File.Exists(path))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), config);
                }
                catch (ArgumentException)
                {
                    // The parser's message can quote the file, and the file holds the database password.
                    throw new FormatException(FileName + " is not valid JSON.");
                }
            }
            config.ApplyEnvironment(environment);
            config.Validate();
            return config;
        }

        private void ApplyEnvironment(Func<string, string> environment)
        {
            FieldInfo[] fields = typeof(ServerConfig).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                string name = EnvironmentPrefix + fields[i].Name.ToUpperInvariant();
                string value = environment(name);
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }
                if (fields[i].FieldType == typeof(int))
                {
                    if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number))
                    {
                        throw new FormatException(name + " must be a whole number.");
                    }
                    fields[i].SetValue(this, number);
                }
                else if (fields[i].FieldType == typeof(string[]))
                {
                    fields[i].SetValue(this, value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
                }
                else
                {
                    fields[i].SetValue(this, value);
                }
            }
        }

        public void Validate()
        {
            RequireRange(game_port, 1, 65535, nameof(game_port));
            RequireRange(db_port, 1, 65535, nameof(db_port));
            RequireRange(max_players, 1, 250, nameof(max_players));
            RequireRange(login_log_days, 1, 3650, nameof(login_log_days));
            RequireRange(money_log_days, 1, 3650, nameof(money_log_days));
            RequireRange(admin_log_days, 1, 3650, nameof(admin_log_days));
            RequireRange(min_handling_level, 1, 5, nameof(min_handling_level));
            RequireRange(vehicle_warning_count, 1, 100000, nameof(vehicle_warning_count));
            RequireRange(admin_money_max_euros, 1, 1000000000, nameof(admin_money_max_euros));
            RequireRange(inviter_max_active_invites, 0, 1000, nameof(inviter_max_active_invites));
            RequireRange(inviter_max_uses_per_invite, 1, 1000, nameof(inviter_max_uses_per_invite));
            RequireRange(inviter_max_expiry_days, 1, 3650, nameof(inviter_max_expiry_days));
            RequireRange(invite_wrong_tries, 1, 1000, nameof(invite_wrong_tries));
            RequireRange(invite_wrong_window_minutes, 1, 1440, nameof(invite_wrong_window_minutes));
            RequireRange(invite_wrong_block_minutes, 1, 1440, nameof(invite_wrong_block_minutes));
            RequireRange(voice_max_talkers_per_listener, 1, 16, nameof(voice_max_talkers_per_listener));
            RequireRange(voice_bitrate_cap, 8000, 128000, nameof(voice_bitrate_cap));
            RequireRange(group_call_max, 2, 32, nameof(group_call_max));
            RequireRange(dead_connection_seconds, 5, 120, nameof(dead_connection_seconds));
            RequireRange(takeover_silence_seconds, 2, 10, nameof(takeover_silence_seconds));
            RequireRange(warn_move_euros, 1, 1000000000, nameof(warn_move_euros));
            RequireRange(warn_hour_euros, 1, 1000000000, nameof(warn_hour_euros));
            if (!(voice_range_m >= 3f && voice_range_m <= 100f))
            {
                throw new FormatException("voice_range_m must be between 3 and 100.");
            }
            AuthEndPoint();
            List<string> proxies = new List<string>();
            for (int i = 0; trusted_proxy_ips != null && i < trusted_proxy_ips.Length; i++)
            {
                string normal = ClientAddress.Normalize(trusted_proxy_ips[i]);
                if (normal == null)
                {
                    throw new FormatException("trusted_proxy_ips has an entry that is not an IP address.");
                }
                proxies.Add(normal);
            }
            trusted_proxy_ips = proxies.ToArray();
        }

        /// <summary>The command reloadconfig: takes over the invite settings. Everything else in the file needs a restart.</summary>
        public void TakeInviteSettings(ServerConfig other)
        {
            inviter_max_active_invites = other.inviter_max_active_invites;
            inviter_max_uses_per_invite = other.inviter_max_uses_per_invite;
            inviter_max_expiry_days = other.inviter_max_expiry_days;
            invite_wrong_tries = other.invite_wrong_tries;
            invite_wrong_window_minutes = other.invite_wrong_window_minutes;
            invite_wrong_block_minutes = other.invite_wrong_block_minutes;
            voice_enabled = other.voice_enabled;
            voice_range_m = other.voice_range_m;
            voice_max_talkers_per_listener = other.voice_max_talkers_per_listener;
            voice_bitrate_cap = other.voice_bitrate_cap;
            group_call_max = other.group_call_max;
        }

        public IPEndPoint AuthEndPoint()
        {
            string text = (auth_bind ?? string.Empty).Trim();
            int colon = text.LastIndexOf(':');
            if (colon > 0 && int.TryParse(text.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
                && port >= 1 && port <= 65535 && IPAddress.TryParse(text.Substring(0, colon).Trim('[', ']'), out IPAddress address))
            {
                return new IPEndPoint(address, port);
            }
            throw new FormatException("auth_bind must look like 0.0.0.0:8080.");
        }

        private static void RequireRange(int value, int min, int max, string name)
        {
            if (value < min || value > max)
            {
                throw new FormatException(name + " must be between " + min + " and " + max + ".");
            }
        }
    }
}
