using System;
using System.Collections.Generic;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// Where a truck with a trailer can drive: the lanes and the turns that were worked out beforehand (City > Traffic > Work out the routes of semis, kept in
    /// Resources/World/SemiRoutes.json). A turn is only in it when no part of the truck or trailer comes over a kerb or against something, and a lane only when
    /// there is a way on from it that never ends. Everything else is too tight, and no semi goes there.
    /// </summary>
    public sealed class SemiRoads
    {
        public const string Resource = "World/SemiRoutes";

        /// <summary>This much room stays between a semi and another car on the crossing.</summary>
        private const float Between = 0.35f;

        [Serializable]
        public struct Turn
        {
            /// <summary>Lanes, by the crossings they run between: "n_mid>n_east".</summary>
            public string from;
            public string to;
            /// <summary>How far into the next lane the turn ends.</summary>
            public float skip;
            /// <summary>So many metres of the lane that comes the other way it needs for a moment, or 0.</summary>
            public float clear;
            /// <summary>x and z of every point, or nothing where the way of the cars is good.</summary>
            public float[] line;
        }

        [Serializable]
        public sealed class File
        {
            public string truck = string.Empty;
            public string trailer = string.Empty;
            public Turn[] turns = new Turn[0];
        }

        public readonly TownRoads net;
        public readonly List<int> lanes = new List<int>();

        /// <summary>From nose to tail.</summary>
        public readonly float whole;
        private readonly List<DrivePiece>[] ways;

        public SemiRoads(TownRoads net, string json)
        {
            this.net = net;
            ways = new List<DrivePiece>[net.lanes.Length];
            File file = string.IsNullOrEmpty(json) ? new File() : JsonUtility.FromJson<File>(json);
            VehicleConfig config = VehicleConfigStore.Current;
            int truck = config.ModelIndex(file.truck);
            int trailer = config.ModelIndex(file.trailer);
            if (truck < 0 || trailer < 0 || !config.Model(truck).IsSemi || !config.Model(trailer).IsTrailer)
            {
                return;
            }
            SemiRig rig = SemiRig.Of(config.Model(truck), config.Model(trailer));
            whole = rig.Whole;
            Dictionary<string, int> names = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < net.all.Count; i++)
            {
                names[NameOf(net, net.all[i])] = net.all[i];
            }
            List<SemiPlace> places = new List<SemiPlace>(128);
            for (int i = 0; i < file.turns.Length; i++)
            {
                if (!names.TryGetValue(file.turns[i].from, out int from) || !names.TryGetValue(file.turns[i].to, out int to))
                {
                    continue;
                }
                DrivePiece bend = Bend(from, to, file.turns[i].line, file.turns[i].skip);
                if (bend == null)
                {
                    continue;
                }
                bend.clear = file.turns[i].clear;
                rig.Follow(new[] { net.lanes[from], bend, net.lanes[to] }, 1f, places);
                bend.swept = Swept(places, net.lanes[from]);
                (ways[from] = ways[from] ?? new List<DrivePiece>(2)).Add(bend);
            }
            Prune();
        }

        /// <summary>
        /// Between two crossings that are too near each other a semi does not fit: it would stand on the first while it waits for the second. It takes both
        /// at once or none.
        /// </summary>
        public static bool TooShort(TownRoads net, int lane, float whole)
        {
            return (net.crossing[net.lanes[lane].node] || net.arm[lane] >= 0) && net.lanes[lane].length < whole + 3f;
        }

        /// <summary>The routes of the city.</summary>
        public static SemiRoads OfCity(TownRoads net)
        {
            TextAsset file = Resources.Load<TextAsset>(Resource);
            return new SemiRoads(net, file != null ? file.text : null);
        }

        public static string NameOf(TownRoads net, int lane)
        {
            RoadEdge e = net.graph.edges[lane >> 1];
            return (lane & 1) == 0 ? e.from + ">" + e.to : e.to + ">" + e.from;
        }

        /// <summary>The turn as a line to drive, or null when the streets are not any more as they were when it was worked out.</summary>
        private DrivePiece Bend(int from, int to, float[] line, float skip)
        {
            DrivePiece usual = net.Bend(from, to);
            Vector2[] points = usual.points;
            if (line != null && line.Length >= 4)
            {
                points = new Vector2[line.Length / 2];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new Vector2(line[i * 2], line[i * 2 + 1]);
                }
                if ((points[0] - net.lanes[from].points[1]).sqrMagnitude > 0.01f || (points[points.Length - 1] - net.lanes[to].At(skip)).sqrMagnitude > 0.01f)
                {
                    return null;
                }
            }
            else
            {
                skip = 0f;
            }
            DrivePiece bend = DrivePiece.Of(points);
            bend.node = usual.node;
            bend.from = from;
            bend.to = to;
            bend.turn = usual.turn;
            bend.skip = skip;
            return bend;
        }

        /// <summary>Points along the middle of truck and trailer at every moment, from the stop line on.</summary>
        private static Vector2[] Swept(List<SemiPlace> places, DrivePiece before)
        {
            Vector2 line = before.points[before.points.Length - 1];
            Vector2 way = (line - before.points[0]).normalized;
            List<Vector2> all = new List<Vector2>(places.Count * 6);
            for (int i = 0; i < places.Count; i++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    all.Add(places[i].truck + SemiRig.Way(places[i].truckYaw) * (k * 1.8f));
                }
                for (int k = -2; k <= 2; k++)
                {
                    all.Add(places[i].trailer + SemiRig.Way(places[i].trailerYaw) * (k * 1.9f));
                }
            }
            all.RemoveAll(p => Vector2.Dot(p - line, way) < 0f);
            return all.ToArray();
        }

        /// <summary>Lanes from where there is no way on are not used, and so on back.</summary>
        private void Prune()
        {
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 0; i < ways.Length; i++)
                {
                    changed |= ways[i] != null && ways[i].RemoveAll(b => ways[b.to] == null || ways[b.to].Count == 0) > 0;
                }
            }
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] != null && ways[i].Count > 0)
                {
                    lanes.Add(i);
                }
            }
        }

        /// <summary>The turns a semi can take at the end of a lane; null when it does not belong there.</summary>
        public List<DrivePiece> Ways(int lane)
        {
            return ways[lane];
        }

        /// <summary>Two that drive these at once could touch. At least one of them is the turn of a semi.</summary>
        public static bool Touches(DrivePiece a, DrivePiece b, bool bike)
        {
            if (a.from == b.from && !bike)
            {
                return false;
            }
            float half = bike ? 0.35f : 1.05f;
            float metres = 1.25f + Between + (a.swept != null && b.swept != null ? 1.25f : half);
            Vector2[] mine = a.swept ?? a.points;
            Vector2[] other = b.swept ?? b.points;
            for (int i = 0; i < mine.Length; i++)
            {
                for (int k = 0; k < other.Length; k++)
                {
                    if ((mine[i] - other[k]).sqrMagnitude < metres * metres)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
