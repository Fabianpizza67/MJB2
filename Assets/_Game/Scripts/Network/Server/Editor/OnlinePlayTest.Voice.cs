using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CityGame.Player;
using CityGame.Server;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Voice with two real client programs: A talks with a test tone (open microphone), B listens (push to talk, so B stays quiet). B writes what it
    /// hears: close by it is loud and clear, 30 metres away nothing arrives, a wall makes it dull on Medium, and on Low a voice behind a wall is not heard.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task VoicePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Va_" + tag;
            string b = "Vb_" + tag;
            string logA = Path.GetFullPath("Temp/online-voice-a.log");
            string logB = Path.GetFullPath("Temp/online-voice-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            Process clientA = null;
            Process clientB = null;
            try
            {
                clientA = StartClient("register " + a + " password1;login " + a + " password1;voicemode open;wait 150;quit", logA, "-voicetone 300");
                await Until(() => InWorld(host, a), "A in the world");
                clientB = StartClient("register " + b + " password1;login " + b + " password1;voicemode ptt;quality medium;wait 7;hear near;wait 7;hear far;wait 7;hear clear;wall;wait 5;hear wall;quality low;wait 5;hear low;wait 3;quit", logB, "-voicetone 300 -voicequiet");
                await Until(() => InWorld(host, b), "B in the world");
                Vector3 home = L.World(new Vector3(-110f, 0.1f, 0f));
                PlayerController playerA = Player(host, a).GetComponent<PlayerController>();
                PlayerController playerB = Player(host, b).GetComponent<PlayerController>();
                playerB.ServerTeleport(home, 0f);
                playerA.ServerTeleport(home + new Vector3(5f, 0f, 0f), 0f);
                await Until(() => AutoLines(logB).Contains("[auto] hear near"), "B hears A close by", 60f);
                playerA.ServerTeleport(home + new Vector3(32f, 0f, 0f), 0f);
                await Until(() => AutoLines(logB).Contains("[auto] hear far"), "B listens with A far away", 60f);
                playerA.ServerTeleport(home + new Vector3(0f, 0f, 14f), 0f);
                await Until(() => AutoLines(logB).Contains("[auto] hear clear"), "B hears A at 14 m", 60f);
                await Until(() => AutoLines(logB).Contains("[auto] hear low"), "B has heard everything", 60f);
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
            }
            string said = AutoLines(logB);
            Check(Heard(said, "near", out int n, out float dist, out float gain, out float cutoff, out bool blocked, out float level) && n == 1 && dist < 8f && gain > 0.99f && cutoff > 20000f && !blocked && level > 0.01f,
                "voice: B hears A clearly and loudly 5 metres away (" + Line(said, "near") + ")");
            Check(Heard(said, "far", out n, out dist, out gain, out cutoff, out blocked, out level) && n == 0, "voice: nothing arrives from 32 metres, the range is 25 (" + Line(said, "far") + ")");
            Check(Heard(said, "clear", out n, out dist, out gain, out cutoff, out blocked, out level) && n == 1 && dist > 10f && dist < 18f && gain > 0.99f && !blocked && level > 0.01f,
                "voice: B hears A at 14 metres (" + Line(said, "clear") + ")");
            Check(Heard(said, "wall", out n, out dist, out gain, out cutoff, out blocked, out level) && n == 1 && gain < 0.5f && cutoff < 2000f && !blocked,
                "voice: through a wall on Medium it is quieter and dull (" + Line(said, "wall") + ")");
            Check(Heard(said, "low", out n, out dist, out gain, out cutoff, out blocked, out level) && (n == 0 || blocked && gain <= 0.001f),
                "voice: through a wall on Low it is not heard (" + Line(said, "low") + ")");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Voice client B:\n" + said);
            }
            await StopServer(host);
        }

        private static string Line(string said, string which)
        {
            Match match = Regex.Match(said, @"\[auto\] hear " + which + @" [^\r\n]*");
            return match.Success ? match.Value : "no line";
        }

        private static bool Heard(string said, string which, out int count, out float distance, out float gain, out float cutoff, out bool blocked, out float level)
        {
            count = 0;
            distance = gain = cutoff = level = 0f;
            blocked = false;
            Match m = Regex.Match(said, @"hear " + which + @" n=(-?\d+) dist=([\d.]+) gain=([\d.]+) cutoff=(\d+) blocked=(\w+) level=([\d.]+) quality=\w+ age=([\d.]+)");
            if (!m.Success)
            {
                return false;
            }
            count = int.Parse(m.Groups[1].Value);
            distance = float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
            gain = float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
            cutoff = float.Parse(m.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture);
            blocked = m.Groups[5].Value == "True";
            level = float.Parse(m.Groups[6].Value, System.Globalization.CultureInfo.InvariantCulture);
            // A screenless test client has no audio thread, so a voice stays "active" for ever; what counts is whether packets still come.
            float age = float.Parse(m.Groups[7].Value, System.Globalization.CultureInfo.InvariantCulture);
            count = age > 1.5f ? 0 : count;
            return true;
        }
    }
}
