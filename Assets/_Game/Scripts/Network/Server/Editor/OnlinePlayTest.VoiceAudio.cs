using System;
using System.Diagnostics;
using System.Globalization;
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
    /// Two real client programs and the real server. Part 1: the listener (B) runs with REAL audio (-voiceaudio) and measures what comes out of its
    /// audio thread for 30 seconds on a clean network and on a bad one. Part 2: open microphone and voice activation, both with the noise gate on,
    /// send continuously from the first second (the listener counts the packets).
    /// </summary>
    public static partial class OnlinePlayTest
    {
        public static string RealAudioReport { get; private set; } = string.Empty;

        private static async Task VoiceRealAudioPlayThrough(ServerConfig settings, IGameStore store)
        {
            Net[] nets =
            {
                new Net { name = "clean", latency = 0, jitter = 0, loss = 0, reorder = 0 },
                new Net { name = "150 ms, jitter 40, loss 2 %", latency = 150, jitter = 40, loss = 2, reorder = 0 }
            };
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ra_" + tag;
            string b = "Rb_" + tag;
            string logA = Path.GetFullPath("Temp/online-realaudio-a.log");
            string logB = Path.GetFullPath("Temp/online-realaudio-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            UdpImpairmentProxy proxy = new UdpImpairmentProxy(ProxyPort, GamePort);
            clientGamePort = ProxyPort;
            Process clientA = null;
            Process clientB = null;
            string script = "voicemode ptt;wait 6";
            for (int i = 0; i < nets.Length; i++)
            {
                script += ";wait 3;voiceaudio s" + i + ";wait 30;voiceaudio e" + i;
            }
            script += ";quit";
            try
            {
                clientA = StartClient("register " + a + " password1;login " + a + " password1;voicemode open;wait 120;quit", logA, "-voicetone 300 -voicespeech");
                await Until(() => InWorld(host, a), "A in the world");
                clientB = StartClient("register " + b + " password1;login " + b + " password1;" + script, logB, "-voicetone 300 -voicequiet -voiceaudio");
                await Until(() => InWorld(host, b), "B in the world");
                Vector3 home = L.World(new Vector3(-110f, 0.1f, 0f));
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(home, 0f);
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(home + new Vector3(3f, 0f, 0f), 0f);
                for (int i = 0; i < nets.Length; i++)
                {
                    int n = i;
                    await Until(() => AutoLines(logB).Contains("voiceaudio s" + n), "B starts measuring " + nets[n].name, 90f);
                    proxy.latencyMs = nets[n].latency;
                    proxy.jitterMs = nets[n].jitter;
                    proxy.lossPercent = nets[n].loss;
                    proxy.reorderPercent = nets[n].reorder;
                    await Until(() => AutoLines(logB).Contains("voiceaudio e" + n), "B has measured " + nets[n].name, 90f);
                    proxy.latencyMs = proxy.jitterMs = proxy.lossPercent = proxy.reorderPercent = 0;
                }
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
                clientGamePort = GamePort;
                proxy.Dispose();
            }
            string said = AutoLines(logB);
            RealAudioReport = string.Empty;
            for (int i = 0; i < nets.Length; i++)
            {
                Match m = Regex.Match(said, @"voiceaudio e" + i + @" frames=(\d+) dropoutframes=(\d+) longest=(\d+) dropouts=(\d+) rate=(\d+) calls=(\d+) underruns=(\d+) missing=(\d+) rx=(\d+)");
                bool found = m.Success;
                long frames = found ? long.Parse(m.Groups[1].Value) : 0;
                long dropped = found ? long.Parse(m.Groups[2].Value) : 0;
                long longest = found ? long.Parse(m.Groups[3].Value) : 0;
                int rate = found ? int.Parse(m.Groups[5].Value) : 48000;
                double seconds = frames / (double)rate;
                double voiced = frames > 0 ? 100d * (frames - dropped) / frames : 0d;
                double gapMs = longest * 1000d / rate;
                string line = nets[i].name + ": real output " + rate + " Hz, " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s measured, voiced " + voiced.ToString("0.0", CultureInfo.InvariantCulture)
                    + " %, longest gap " + gapMs.ToString("0", CultureInfo.InvariantCulture) + " ms" + (found ? ", dropouts " + m.Groups[4].Value + ", underruns " + m.Groups[7].Value + ", packets " + m.Groups[9].Value : ", no numbers");
                RealAudioReport += line + "\n";
                UnityEngine.Debug.Log("VOICE-REALAUDIO " + line);
                double limit = i == 0 ? 60d : 150d;
                Check(found && seconds > 25d && voiced >= 95d && gapMs <= limit, "voice through the real audio thread (two real clients, 30 s): " + line);
            }
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Voice client B (real audio):\n" + said);
            }
            await StopServer(host);
        }

        private static async Task VoiceModesPlayThrough(ServerConfig settings, IGameStore store)
        {
            string[] modes = { "open", "act" };
            string[] names = { "open microphone (noise gate on)", "voice activation (noise gate on)" };
            for (int m = 0; m < modes.Length; m++)
            {
                // A new server for each mode: the server limits how many accounts one address may register in a short time.
                ServerHost host = await StartServer(settings, store);
                string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
                string a = "Ma" + m + "_" + tag;
                string b = "Mb" + m + "_" + tag;
                string logA = Path.GetFullPath("Temp/online-modes-a" + m + ".log");
                string logB = Path.GetFullPath("Temp/online-modes-b" + m + ".log");
                File.Delete(logA);
                File.Delete(logB);
                Process clientA = null;
                Process clientB = null;
                try
                {
                    // A talks with the default noise gate in this mode, B only listens and counts what arrives.
                    clientA = StartClient("register " + a + " password1;login " + a + " password1;voicemode " + modes[m] + " gate;wait 60;quit", logA, "-voicetone 300 -voicespeech");
                    await Until(() => InWorld(host, a), "A in the world");
                    clientB = StartClient("register " + b + " password1;login " + b + " password1;voicemode ptt;wait 3;voicestats s" + m + ";wait 10;voicestats e" + m + ";quit", logB, "-voicetone 300 -voicequiet");
                    await Until(() => InWorld(host, b), "B in the world");
                    Vector3 home = L.World(new Vector3(-110f, 0.1f, 0f));
                    Player(host, b).GetComponent<PlayerController>().ServerTeleport(home, 0f);
                    Player(host, a).GetComponent<PlayerController>().ServerTeleport(home + new Vector3(4f, 0f, 0f), 0f);
                    await Until(() => AutoLines(logB).Contains("voicestats e" + m), "B has counted " + names[m], 90f);
                }
                finally
                {
                    Stop(clientA);
                    Stop(clientB);
                }
                CheckPackets(AutoLines(logB), "s" + m, "e" + m, names[m]);
                await StopServer(host);
            }
        }

        private static void CheckPackets(string said, string start, string end, string what)
        {
            Match s = Regex.Match(said, @"voicestats " + start + @" played=\d+ dry=\d+ gap=\d+ rx=(\d+)");
            Match e = Regex.Match(said, @"voicestats " + end + @" played=\d+ dry=\d+ gap=\d+ rx=(\d+)");
            long packets = s.Success && e.Success ? long.Parse(e.Groups[1].Value) - long.Parse(s.Groups[1].Value) : -1;
            Check(packets >= 10 * 50 * 0.9d, "voice: " + what + " sends continuously, B received " + packets + " packets in 10 s (50 a second is complete)");
        }
    }
}
