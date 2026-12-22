using System;
using System.Collections.Generic;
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
    /// Voice with two real client programs and the real server, with a bad network in between (a test-only UDP proxy): A talks continuously with a
    /// speech-like sound, B listens and measures for 30 seconds per network: how much of the time sound was playing, the longest hole, packets
    /// lost, late and made up. A screenless client has no audio thread, so it drains its voice at the pace of the clock (what the audio thread would do).
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static int ProxyPort => 17797 + PortOffset;
        private static int clientGamePort = GamePort;
        public static string ImpairedReport { get; private set; } = string.Empty;

        private sealed class Net
        {
            public string name;
            public int latency, jitter, loss, reorder;
        }

        private static async Task VoiceImpairedPlayThrough(ServerConfig settings, IGameStore store)
        {
            Net[] nets =
            {
                new Net { name = "clean", latency = 0, jitter = 0, loss = 0, reorder = 0 },
                new Net { name = "50 ms, jitter 20", latency = 50, jitter = 20, loss = 0, reorder = 0 },
                new Net { name = "150 ms, jitter 40, loss 2 %", latency = 150, jitter = 40, loss = 2, reorder = 0 },
                new Net { name = "150 ms, jitter 40, loss 5 %, reordering", latency = 150, jitter = 40, loss = 5, reorder = 5 }
            };
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Ia_" + tag;
            string b = "Ib_" + tag;
            string logA = Path.GetFullPath("Temp/online-impaired-a.log");
            string logB = Path.GetFullPath("Temp/online-impaired-b.log");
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
                script += ";wait 3;voicestats s" + i + ";wait 30;voicestats e" + i;
            }
            script += ";quit";
            try
            {
                clientA = StartClient("register " + a + " password1;login " + a + " password1;voicemode open;wait 220;quit", logA, "-voicetone 300 -voicespeech");
                await Until(() => InWorld(host, a), "A in the world");
                clientB = StartClient("register " + b + " password1;login " + b + " password1;" + script, logB, "-voicetone 300 -voicequiet");
                await Until(() => InWorld(host, b), "B in the world");
                Vector3 home = L.World(new Vector3(-110f, 0.1f, 0f));
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(home, 0f);
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(home + new Vector3(5f, 0f, 0f), 0f);
                for (int i = 0; i < nets.Length; i++)
                {
                    int n = i;
                    await Until(() => AutoLines(logB).Contains("voicestats s" + n), "B starts measuring " + nets[n].name, 90f);
                    proxy.latencyMs = nets[n].latency;
                    proxy.jitterMs = nets[n].jitter;
                    proxy.lossPercent = nets[n].loss;
                    proxy.reorderPercent = nets[n].reorder;
                    await Until(() => AutoLines(logB).Contains("voicestats e" + n), "B has measured " + nets[n].name, 90f);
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
            ImpairedReport = string.Empty;
            for (int i = 0; i < nets.Length; i++)
            {
                bool ok = Measured(said, i, out double voiced, out double gapMs, out string detail);
                string line = nets[i].name + ": voiced " + voiced.ToString("0.0", CultureInfo.InvariantCulture) + " %, longest hole " + gapMs.ToString("0", CultureInfo.InvariantCulture) + " ms, " + detail;
                ImpairedReport += line + "\n";
                UnityEngine.Debug.Log("VOICE-IMPAIRED " + line);
                Check(ok && voiced >= 95d && gapMs <= 150d, "voice over a bad network (real clients, 30 s): " + line);
            }
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Voice client B:\n" + said);
            }
            await StopServer(host);
        }

        private static bool Measured(string said, int index, out double voiced, out double gapMs, out string detail)
        {
            voiced = 0d;
            gapMs = 0d;
            detail = "no numbers";
            Match start = Regex.Match(said, @"voicestats s" + index + @" played=(\d+) dry=(\d+) gap=(\d+) rx=(\d+) lost=(\d+) late=(\d+) concealed=(\d+) trimmed=(\d+) starved=(\d+) depthMs=(\d+) jitterMs=([\d.]+) decoded=(\d+)");
            Match end = Regex.Match(said, @"voicestats e" + index + @" played=(\d+) dry=(\d+) gap=(\d+) rx=(\d+) lost=(\d+) late=(\d+) concealed=(\d+) trimmed=(\d+) starved=(\d+) depthMs=(\d+) jitterMs=([\d.]+) decoded=(\d+)");
            if (!start.Success || !end.Success)
            {
                return false;
            }
            long Delta(int group)
            {
                return long.Parse(end.Groups[group].Value) - long.Parse(start.Groups[group].Value);
            }
            long played = Delta(1);
            long dry = Delta(2);
            voiced = played + dry > 0 ? 100d * played / (played + dry) : 0d;
            gapMs = long.Parse(end.Groups[3].Value) * 1000d / 16000d;
            detail = "packets " + Delta(4) + " (" + Delta(4) / 30d + "/s), lost " + Delta(5) + ", late " + Delta(6) + ", concealed " + Delta(7) + ", trimmed " + Delta(8) + ", dry " + Delta(9) + ", buffer "
                + end.Groups[10].Value + " ms, jitter " + end.Groups[11].Value + " ms";
            return played > 16000 * 20;
        }
    }
}
