using System;
using System.Collections.Generic;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>Where a driver is, as the server knows it.</summary>
    public struct RaceCar
    {
        public ulong client;
        public long car;
        public string name;
        public Vector2 at;
        public float kmh;
    }

    /// <summary>
    /// The drag strip: whoever stands still before the line for two seconds starts the lights, alone or two side by side. The time runs from the line to the
    /// finish; who comes first wins.
    /// </summary>
    public sealed class DragStrip
    {
        public const byte Off = 0;
        public const byte Green = 4;
        public const byte Red = 5;
        private const double Stage = 2d;
        private const double Amber = 0.7d;
        private const double RunMost = 45d;

        private sealed class Lane
        {
            public ulong client = ulong.MaxValue;
            public string car;
            public double stillSince = -1d;
            public Vector2 last;
            public bool known;
            public bool running;
            public double left = -1d;
            public bool seen;
        }

        private readonly Lane[] lanes = { new Lane(), new Lane() };
        private double greenAt = -1d;
        private bool someoneIn;

        /// <summary>Client, seconds, car. And: client, text.</summary>
        public Action<ulong, double, string> Finished = (client, seconds, car) => { };
        public Action<ulong, string> Say = (client, text) => { };

        public byte Lights { get; private set; }

        private static int LaneOf(Vector2 at)
        {
            CoastData d = CoastData.Current;
            float side = at.y - d.stripZ;
            return Mathf.Abs(side) > d.stripWidth * 0.5f + 1f || at.x < d.stripX0 || at.x > d.stripX1 ? -1 : side < 0f ? 0 : 1;
        }

        public void Step(List<RaceCar> cars, double before, double now)
        {
            lanes[0].seen = lanes[1].seen = false;
            for (int i = 0; i < cars.Count; i++)
            {
                RaceCar c = cars[i];
                int at = LaneOf(c.at);
                Lane mine = lanes[0].client == c.client ? lanes[0] : lanes[1].client == c.client ? lanes[1] : null;
                if (mine == null && at >= 0 && greenAt < 0d && lanes[at].client == ulong.MaxValue && Staging(c))
                {
                    mine = lanes[at];
                    mine.client = c.client;
                    mine.car = c.name;
                    mine.stillSince = now;
                    mine.known = false;
                }
                if (mine != null && at >= 0)
                {
                    mine.seen = true;
                    Follow(mine, c, before, now);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                if (lanes[i].client != ulong.MaxValue && !lanes[i].seen)
                {
                    Clear(lanes[i]);
                }
            }
            Tree(now);
        }

        private static bool Staging(RaceCar c)
        {
            float back = CoastData.Current.stripStart - c.at.x;
            return c.kmh < 2f && back > 1f && back < 10f;
        }

        private void Follow(Lane lane, RaceCar c, double before, double now)
        {
            CoastData d = CoastData.Current;
            Vector2 from = lane.known ? lane.last : c.at;
            lane.last = c.at;
            lane.known = true;
            if (greenAt < 0d && !Staging(c))
            {
                Clear(lane);
                return;
            }
            if (lane.left < 0d && from.x < d.stripStart && c.at.x >= d.stripStart)
            {
                lane.left = before + (now - before) * (d.stripStart - from.x) / (c.at.x - from.x);
                if (lane.left < greenAt)
                {
                    Say(c.client, "False start! No time for this run.");
                    Lights = Red;
                    Clear(lane);
                    return;
                }
                lane.running = true;
            }
            if (lane.running && from.x < d.stripFinish && c.at.x >= d.stripFinish)
            {
                double end = before + (now - before) * (d.stripFinish - from.x) / (c.at.x - from.x);
                double seconds = end - lane.left;
                Lane other = lane == lanes[0] ? lanes[1] : lanes[0];
                bool alone = !someoneIn && other.client == ulong.MaxValue;
                string place = alone ? string.Empty : someoneIn ? " The other was first." : " You won!";
                someoneIn = true;
                Say(c.client, "Drag strip: " + RaceText.Time(seconds) + ", " + Mathf.RoundToInt(c.kmh) + " km/h at the finish, " + RaceText.Time(lane.left - greenAt) + " to react." + place);
                Finished(c.client, seconds, lane.car);
                Clear(lane);
            }
        }

        private void Tree(double now)
        {
            bool any = lanes[0].client != ulong.MaxValue || lanes[1].client != ulong.MaxValue;
            if (greenAt < 0d)
            {
                double still = Mathf.Max((float)lanes[0].stillSince, (float)lanes[1].stillSince);
                bool ready = any && now - still >= Stage;
                if (ready)
                {
                    greenAt = now + Amber * 3d;
                    someoneIn = false;
                }
                Lights = Off;
                return;
            }
            if (now >= greenAt)
            {
                Lights = Lights == Red ? Red : Green;
            }
            else if (Lights != Red)
            {
                Lights = (byte)Mathf.Clamp(3 - Mathf.FloorToInt((float)((greenAt - now) / Amber)), 1, 3);
            }
            if (!any && now > greenAt + 3d || now > greenAt + RunMost)
            {
                greenAt = -1d;
                Clear(lanes[0]);
                Clear(lanes[1]);
            }
        }

        private static void Clear(Lane lane)
        {
            lane.client = ulong.MaxValue;
            lane.stillSince = -1d;
            lane.running = false;
            lane.left = -1d;
            lane.known = false;
        }
    }

    public static class RaceText
    {
        /// <summary>1:02.345</summary>
        public static string Time(double seconds)
        {
            long ms = (long)Math.Round(Math.Max(0d, seconds) * 1000d);
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return ms >= 60000 ? (ms / 60000).ToString(c) + ":" + (ms / 1000 % 60).ToString("00", c) + "." + (ms % 1000).ToString("000", c) : (ms / 1000).ToString(c) + "." + (ms % 1000).ToString("000", c) + " s";
        }
    }
}
