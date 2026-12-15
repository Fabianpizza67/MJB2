using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Characters.Seats;
using CityGame.Player;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// The sitting and animation part of the online play test, with two real test clients: A sits down and looks up;
    /// B joins later and must get A's seat and look pitch; B is refused A's seat and a seat far away; spamming emotes
    /// is rate limited by the server; A disconnects and its seat is freed, B sits there and logs out, which frees it again.
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task AnimationPlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "Pa_" + tag;
            string b = "Pb_" + tag;
            string logA = Path.GetFullPath("Temp/online-pose-a.log");
            string logB = Path.GetFullPath("Temp/online-pose-b.log");
            File.Delete(logA);
            File.Delete(logB);
            ServerHost host = await StartServer(settings, store);
            int seat = NearestSeat(new Vector3(-44f, 0f, 76f));
            int far = FarthestSeat(seat);
            SeatRegistry.TryGet(seat, out SeatInfo info);
            SeatRegistry.TryGet(seat ^ 1, out SeatInfo neighbour);
            Vector3 spotA = info.standSpot + Vector3.up * 0.05f;
            Vector3 spotB = neighbour.standSpot + (neighbour.standSpot - neighbour.position).normalized * 0.6f + Vector3.up * 0.05f;

            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;untilat " + Spot(spotA) + ";sit " + seat
                + ";pitch 30;wait 3;emote 1;wait 24;quit", logA);
            Process clientB = null;
            try
            {
                await Until(() => Player(host, a) != null && Entry(host, a) != null && Entry(host, a).inWorld, "A in the world");
                PlayerPose poseA = Player(host, a).GetComponent<PlayerPose>();
                Player(host, a).GetComponent<PlayerController>().ServerTeleport(spotA, info.yaw);
                await Until(() => poseA.Seat == seat, "A sits down");
                Check(SeatService.OccupantOf(seat) == Entry(host, a).clientId, "seat: the server holds the seat for A");
                await Until(() => Mathf.Abs(Player(host, a).GetComponent<PlayerController>().LookPitch - 30f) < 1f, "A looks up");
                await Until(() => poseA.Emote == 1, "A waves");

                // B joins while A sits.
                clientB = StartClient("register " + b + " password1;login " + b + " password1;untilat " + Spot(spotB) + ";wait 3;poses;sit " + seat
                    + ";sit " + far + ";emotespam 6;untilfree " + seat + ";sit " + seat + ";wait 1;poses;logout;quit", logB);
                await Until(() => Player(host, b) != null && Entry(host, b) != null && Entry(host, b).inWorld, "B in the world");
                Player(host, b).GetComponent<PlayerController>().ServerTeleport(spotB, info.yaw);
                PlayerPose poseB = Player(host, b).GetComponent<PlayerPose>();
                await Until(() => poseB.RefusedEmotes > 0, "B spams emotes");
                // The six requests take 0.6 s; give the last ones time to arrive before counting.
                await Task.Delay(2000);
                Check(poseA.Seat == seat && SeatService.OccupantOf(seat) == Entry(host, a).clientId, "seat: one player per seat (B was refused)");
                Check(poseB.Seat < 0, "seat: B was refused the far seat too");
                Check(poseB.RefusedEmotes >= 3, "emotes: the server refused most of the spam (" + poseB.RefusedEmotes + " refused)");

                // A disconnects: the seat is freed and B takes it.
                await Until(() => Entry(host, a) == null, "A disconnects");
                Check(SeatService.OccupantOf(seat) != Entry(host, b)?.clientId || poseB.Seat == seat, "seat: freed when A disconnected");
                await Until(() => poseB.Seat == seat, "B sits on the freed seat");
                ulong idB = Entry(host, b).clientId;
                await Until(() => Entry(host, b) == null, "B logs out");
                Check(SeatService.IsFree(seat) && SeatService.SeatOfPlayer(idB) < 0, "seat: freed when B logged out");
            }
            finally
            {
                await Exited(clientA);
                await Exited(clientB);
            }
            CheckPoseLogs(logA, logB, seat, far);
            await StopServer(host);
        }

        private static void CheckPoseLogs(string logA, string logB, int seat, int far)
        {
            string a = AutoLines(logA);
            string b = AutoLines(logB);
            Check(a.Contains("sit " + seat + " ok"), "client: A sat down");
            Check(a.Contains("emote 1 sent") && a.Contains("emote playing 1"), "client: A's wave came back from the server");
            Check(b.Contains("poses 1 [seat " + seat + " emote ") && b.Contains(" pitch 30 grounded True]"),
                "late joiner: B gets A's seat and A's look up (30 degrees), standing on the ground");
            Check(b.Contains("sit " + seat + " refused"), "client: B is refused the occupied seat");
            Check(b.Contains("sit " + far + " refused"), "client: B is refused a seat far away");
            Check(b.Contains("seat " + seat + " free True") && b.Contains("sit " + seat + " ok"), "client: B sees the seat freed and sits");
            if (Failures.Count > 0)
            {
                UnityEngine.Debug.Log("Pose client A:\n" + a + "\nPose client B:\n" + b);
            }
        }

        private static int NearestSeat(Vector3 point)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < SeatRegistry.Count; i += 2)
            {
                SeatRegistry.TryGet(i, out SeatInfo s);
                float d = (s.position - point).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        private static int FarthestSeat(int from)
        {
            SeatRegistry.TryGet(from, out SeatInfo origin);
            int best = from;
            float bestDistance = 0f;
            for (int i = 0; i < SeatRegistry.Count; i++)
            {
                SeatRegistry.TryGet(i, out SeatInfo s);
                float d = (s.position - origin.position).sqrMagnitude;
                if (d > bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }
    }
}
