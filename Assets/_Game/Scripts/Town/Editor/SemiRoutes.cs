using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>
    /// Works out where a truck with a trailer can drive, and writes Resources/World/SemiRoutes.json. SemiTurns looks for the best way through every turn; here
    /// the turns are put together to rounds that never end. Run it again when streets or crossings change; the test "Semis" says when that is needed.
    /// </summary>
    public static class SemiRoutes
    {
        /// <summary>A round shorter than this is not worth it.</summary>
        private const float LeastRound = 700f;

        private sealed class Found
        {
            public int from;
            public int to;
            public DrivePiece bend;
            public bool usual;

            /// <summary>So many metres of the other lane it needs because of the turn after it.</summary>
            public float clear;
        }

        private static TownRoads net;
        private static SemiRig rig;
        private static SemiGround ground;

        [MenuItem("City/Traffic/Work out the routes of semis", priority = 320)]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Neighbourhood.unity");
            using (TownRig town = TownRig.Make())
            {
                town.Town.Prepare();
                net = town.Town.Roads;
                VehicleConfig config = VehicleConfigStore.Current;
                VehicleModelConfig truck = System.Array.Find(config.models, m => m.IsSemi);
                VehicleModelConfig trailer = config.models[0];
                foreach (VehicleModelConfig m in config.models)
                {
                    trailer = m.IsTrailer && (!trailer.IsTrailer || m.length > trailer.length) ? m : trailer;
                }
                rig = SemiRig.Of(truck, trailer);
                List<Found> all = Turns();
                int could = all.Count;
                Pairs(all);
                KeepRounds(all);
                Save(truck.id, trailer.id, all);
                Debug.Log("[Semis] " + could + " turns fit, " + all.Count + " are on a round that never ends. " + (all.Count == 0 ? "Semis do not drive." : "Saved."));
            }
        }

        private static bool Short(int lane)
        {
            return SemiRoads.TooShort(net, lane, rig.Whole);
        }

        private static List<Found> Turns()
        {
            bool[] wide = new bool[net.lanes.Length];
            ground = new SemiGround();
            HashSet<int> nodes = new HashSet<int>();
            foreach (int lane in net.all)
            {
                wide[lane] = LaneFits(net.lanes[lane]) && !Double(lane);
                if (nodes.Add(net.lanes[lane].node))
                {
                    ground.Add(net.graph.nodes[net.lanes[lane].node].At);
                }
            }
            List<Found> all = new List<Found>();
            foreach (int from in net.all)
            {
                for (int k = 0; wide[from] && k < net.Choices(from); k++)
                {
                    int to = net.Next(from, k);
                    // Two short lanes after each other: never room to wait.
                    if (wide[to] && !(Short(from) && Short(to)))
                    {
                        all.Add(new Found { from = from, to = to, bend = net.Bend(from, to), usual = true });
                    }
                }
            }
            Parallel.For(0, all.Count, i =>
            {
                Found f = all[i];
                SemiTurns turns = new SemiTurns(rig, ground, net.lanes[f.from].points[1], net.crossing[net.lanes[f.from].node]);
                DrivePiece a = net.lanes[f.from];
                DrivePiece b = net.lanes[f.to];
                if (Mathf.Abs(f.bend.turn) < 20f)
                {
                    f.bend = turns.Try(a, f.bend, b) ? f.bend : null;
                }
                else
                {
                    f.usual = false;
                    f.bend = turns.Best(new[] { new[] { a } }, b, Deepest(f.to), i);
                }
            });
            all.RemoveAll(f => f.bend == null);
            return all;
        }

        /// <summary>At the side roads of the polder two lanes lie over each other for a part: there only the straight one is used.</summary>
        private static bool Double(int lane)
        {
            string name = SemiRoads.NameOf(net, lane);
            return name[0] == 'c' || name.Contains(">c");
        }

        private static float Deepest(int to)
        {
            DrivePiece b = net.lanes[to];
            return Short(to) ? b.length * 0.6f : Mathf.Clamp(b.length - rig.Whole - 3f, 0f, 12f);
        }

        /// <summary>
        /// Two turns with a short lane in between: the trailer is not straight yet when the second begins. They are worked out together, and what does not go
        /// well with the others is left out.
        /// </summary>
        private static void Pairs(List<Found> all)
        {
            foreach (int lane in net.all)
            {
                if (!Short(lane))
                {
                    continue;
                }
                List<Found> ins = all.FindAll(f => f.to == lane);
                List<Found> outs = all.FindAll(f => f.from == lane);
                all.RemoveAll(f => f.to == lane || f.from == lane);
                // The turns first: straight on is easy, but one that keeps a turn from being possible has to go.
                ins.Sort((x, y) => x.usual.CompareTo(y.usual));
                List<Found> good = new List<Found>();
                List<Found> then = new List<Found>();
                foreach (Found one in ins)
                {
                    good.Add(one);
                    List<Found> made = After(good, outs, lane);
                    if (made.Count > 0 && made.Count >= then.Count)
                    {
                        then = made;
                    }
                    else
                    {
                        good.Remove(one);
                    }
                }
                if (then.Count > 0)
                {
                    Between(good, then, lane);
                    all.AddRange(good);
                    all.AddRange(then);
                }
            }
        }

        /// <summary>With the second turn after it the trailer may need more of the other lane than for the first alone.</summary>
        private static void Between(List<Found> ins, List<Found> outs, int lane)
        {
            foreach (Found a in ins)
            {
                foreach (Found b in outs)
                {
                    SemiTurns turns = new SemiTurns(rig, ground, net.lanes[lane].points[0], true);
                    turns.Cost(new[] { net.lanes[a.from], a.bend, net.lanes[lane], b.bend, net.lanes[b.to] });
                    if (turns.DeepBetween > 0f)
                    {
                        a.clear = Mathf.Max(a.clear, Mathf.Min(turns.DeepBetween + 1.5f, net.lanes[lane].length));
                    }
                }
            }
        }

        private static List<Found> After(List<Found> ins, List<Found> outs, int lane)
        {
            List<DrivePiece[]> comes = ins.ConvertAll(f => new[] { net.lanes[f.from], f.bend, net.lanes[lane] });
            Found[] made = new Found[outs.Count];
            Parallel.For(0, outs.Count, i =>
            {
                Found f = outs[i];
                SemiTurns turns = new SemiTurns(rig, ground, net.lanes[f.from].points[1], net.crossing[net.lanes[f.from].node]);
                DrivePiece bend = f.bend;
                if (f.usual)
                {
                    foreach (DrivePiece[] come in comes)
                    {
                        turns.Cost(new[] { come[0], come[1], come[2], f.bend, net.lanes[f.to] });
                        bend = turns.Fits ? bend : null;
                    }
                }
                else
                {
                    bend = turns.Best(comes, net.lanes[f.to], Deepest(f.to), i);
                }
                made[i] = bend != null ? new Found { from = f.from, to = f.to, bend = bend, usual = f.usual } : null;
            });
            return new List<Found>(System.Array.FindAll(made, f => f != null));
        }

        public static bool LaneFits(DrivePiece lane)
        {
            Vector2 along = (lane.points[1] - lane.points[0]).normalized;
            Vector2 right = new Vector2(along.y, -along.x);
            for (float d = 0f; d <= lane.length; d += 0.75f)
            {
                for (int i = -2; i <= 2; i++)
                {
                    if (SemiGround.At(lane.points[0] + along * d + right * (i * 0.665f)) != SemiGround.Road)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- only rounds

        /// <summary>Keeps the lanes from where one can come back to the same lane, for ever: the parts of the map that hang together both ways.</summary>
        private static void KeepRounds(List<Found> all)
        {
            int[] part = new int[net.lanes.Length];
            int parts = 0;
            foreach (int lane in net.all)
            {
                if (part[lane] != 0)
                {
                    continue;
                }
                bool[] onwards = Reach(all, lane, true);
                bool[] back = Reach(all, lane, false);
                float metres = 0f;
                for (int i = 0; i < part.Length; i++)
                {
                    metres += onwards[i] && back[i] ? net.lanes[i].length : 0f;
                }
                parts++;
                for (int i = 0; i < part.Length; i++)
                {
                    part[i] = onwards[i] && back[i] ? metres >= LeastRound ? parts : -1 : part[i];
                }
                if (metres >= LeastRound)
                {
                    Debug.Log("[Semis] A round of " + Mathf.RoundToInt(metres) + " m of lanes, through " + SemiRoads.NameOf(net, lane));
                }
            }
            all.RemoveAll(f => part[f.from] <= 0 || part[f.from] != part[f.to]);
        }

        private static bool[] Reach(List<Found> all, int lane, bool onwards)
        {
            bool[] had = new bool[net.lanes.Length];
            Stack<int> open = new Stack<int>();
            open.Push(lane);
            while (open.Count > 0)
            {
                int at = open.Pop();
                foreach (Found f in all)
                {
                    int next = onwards ? f.to : f.from;
                    if ((onwards ? f.from : f.to) == at && !had[next])
                    {
                        had[next] = true;
                        open.Push(next);
                    }
                }
            }
            return had;
        }

        private static void Save(string truck, string trailer, List<Found> all)
        {
            SemiRoads.File file = new SemiRoads.File { truck = truck, trailer = trailer, turns = new SemiRoads.Turn[all.Count] };
            for (int i = 0; i < all.Count; i++)
            {
                Found f = all[i];
                SemiRoads.Turn turn = new SemiRoads.Turn { from = SemiRoads.NameOf(net, f.from), to = SemiRoads.NameOf(net, f.to), line = new float[0] };
                turn.clear = Neat(Mathf.Max(f.clear, f.usual ? 0f : f.bend.clear));
                if (!f.usual)
                {
                    turn.skip = Neat(f.bend.skip);
                    turn.line = new float[f.bend.points.Length * 2];
                    for (int k = 0; k < f.bend.points.Length; k++)
                    {
                        turn.line[k * 2] = Neat(f.bend.points[k].x);
                        turn.line[k * 2 + 1] = Neat(f.bend.points[k].y);
                    }
                    Debug.Log("[SemiTurn] " + turn.from + " to " + turn.to + ", " + Mathf.RoundToInt(net.Bend(f.from, f.to).turn) + " degrees, radius " + SemiTurns.Radius(f.bend).ToString("0.0") + ", needs " + turn.clear + " m of the other lane");
                }
                file.turns[i] = turn;
            }
            System.IO.File.WriteAllText("Assets/_Game/Resources/" + SemiRoads.Resource + ".json", JsonUtility.ToJson(file, true));
            AssetDatabase.Refresh();
        }

        private static float Neat(float value)
        {
            return Mathf.Round(value * 1000f) / 1000f;
        }
    }
}
