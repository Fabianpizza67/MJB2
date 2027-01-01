using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Tv.EditorTools
{
    /// <summary>What ten viewers of one busy show cost the connection of the server.</summary>
    public static partial class SelfTestsTv
    {
        private const int VoicePacket = 60;
        private const float MostForOne = 10f;

        /// <summary>Four people who walk around and a car, all in the picture.</summary>
        private static void Busy(TvWorld w, TvShow show)
        {
            if (show.scene == null)
            {
                Sample(w, show);
                return;
            }
            float t = (float)(w.Life.Clock() - show.began);
            TvStep step = new TvStep { serial = show.scene.serial, time = (uint)(t * 1000f), eye = new Vector3(0f, 1.6f + Mathf.Sin(t) * 0.05f, 0f), yaw = t * 20f };
            for (int i = 0; i < 4; i++)
            {
                step.people.Add(new TvPersonStep { id = show.NumberOf((long)Bob + i), at = new Vector3(Mathf.Sin(t + i) * 5f, 0f, 3f + i), yaw = t * 50f, anim = (uint)(t * 100f) });
            }
            step.vehicles.Add(new TvVehicleStep { id = 77, at = new Vector3(t, 0f, 9f), turn = Quaternion.Euler(0f, t, 0f) });
            TvWriter b = new TvWriter();
            step.Write(b);
            show.hub.Part(TvPart.Step, b.Copy());
        }

        private static float Busy(int viewers, out bool same)
        {
            Studio s = Make();
            s.tv.Sample = Busy;
            string key = "tvshow:" + s.channel.id;
            s.rig.Read(Ann, key);
            s.rig.Choose(Ann, key, "Video camera");
            for (ulong i = 0; i < (ulong)viewers; i++)
            {
                s.channel.hub.Watch(1000 + i, true);
            }
            s.rig.Choose(Ann, key, "Go live");
            Run(s, 3f);
            s.sent.Clear();
            byte[] packet = new byte[VoicePacket];
            for (int i = 0; i < 100; i++)
            {
                // Somebody talks all the time: 50 packets a second.
                Run(s, 0.05f);
                for (int k = 0; k < 5; k++)
                {
                    s.tv.Hear(Bob, 2, (ushort)(i * 5 + k), packet, packet.Length);
                }
            }
            Dictionary<ulong, long> each = new Dictionary<ulong, long>();
            long all = 0;
            foreach (Sent part in s.sent)
            {
                each.TryGetValue(part.client, out long n);
                each[part.client] = n + part.data.Length;
                all += part.data.Length;
            }
            same = each.Count == viewers;
            foreach (long n in each.Values)
            {
                same &= n == all / viewers;
            }
            float voice = s.sent.FindAll(p => p.part == TvPart.Voice).Count / (float)viewers;
            Debug.Log("Television, " + viewers + " viewers: " + (all / 5f / 1024f).ToString("F1") + " KB a second together, " + voice + " voice parts and " + s.Of(1000, TvPart.Step) + " steps for each in 5 seconds");
            Done(s);
            return all / 5f / 1024f;
        }

        private static void TenViewers()
        {
            float one = Busy(1, out bool good);
            float ten = Busy(10, out bool same);
            Check(good && same && Mathf.Abs(ten - 10f * one) < 1f, "every viewer gets the same and costs the same");
            Check(one > 2f && one < MostForOne, "a busy show costs one viewer less than " + MostForOne + " KB a second: " + one);
        }
    }
}
