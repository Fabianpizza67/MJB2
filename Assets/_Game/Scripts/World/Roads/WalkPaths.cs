using System.Collections.Generic;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Roads
{
    /// <summary>
    /// Where somebody on foot can go, as a graph: all streets of the cars, and the paths, alleys, squares, footbridges and piers from the same data as the
    /// map. Made once, the first time a walking route is asked for.
    /// </summary>
    public static class WalkPaths
    {
        private const float JoinMetres = 30f;
        private const float FarJoinMetres = 160f;
        /// <summary>The foot of a jetty can stand in the shallows.</summary>
        private const float WadeMetres = 0.7f;
        private const float Touching = 0.4f;
        private const float BikeBridgeHalf = 9f;

        private struct Piece
        {
            public Vector2 a;
            public Vector2 b;
            public string name;
        }

        private static RoadGraph graph;

        public static RoadGraph Graph => graph ?? (graph = Make());

        private static RoadGraph Make()
        {
            List<Piece> pieces = new List<Piece>(600);
            RoadGraph roads = RoadGraph.City;
            HashSet<string> known = new HashSet<string>();
            foreach (RoadEdge e in roads.edges)
            {
                pieces.Add(new Piece { a = roads.nodes[e.a].At, b = roads.nodes[e.b].At, name = e.street });
                known.Add(e.street);
            }
            int firstPath = pieces.Count;
            foreach (StreetLine s in IslandData.Current.streets)
            {
                for (int p = 0; p + 3 < s.points.Length && !known.Contains(s.name); p += 2)
                {
                    pieces.Add(new Piece { a = new Vector2(s.points[p], s.points[p + 1]), b = new Vector2(s.points[p + 2], s.points[p + 3]), name = s.name });
                }
            }
            foreach (BridgeSpot bridge in MapLayout.NewBridges)
            {
                if (bridge.type == BridgeType.Bike)
                {
                    pieces.Add(new Piece { a = new Vector2(bridge.x, bridge.canalZ - BikeBridgeHalf), b = new Vector2(bridge.x, bridge.canalZ + BikeBridgeHalf), name = "the footbridge" });
                }
            }
            float[] piers = CoastData.Current.piers;
            for (int i = 0; i + 3 <= piers.Length; i += 3)
            {
                pieces.Add(new Piece { a = new Vector2(piers[i], piers[i + 2]), b = new Vector2(piers[i + 1], piers[i + 2]), name = "the pier" });
            }
            int count = pieces.Count;
            for (int i = firstPath; i < count; i++)
            {
                Join(pieces, i, count, pieces[i].a);
                Join(pieces, i, count, pieces[i].b);
            }
            RoadGraph made = Cut(pieces);
            // Jetties and a square by the sea can lie further from the streets: they get a link over the open ground.
            for (int round = 0; round < 4 && LinkLoose(made, pieces); round++)
            {
                made = Cut(pieces);
            }
            return made;
        }

        /// <summary>Links every group of paths that does not hang together with the streets to the nearest one that does. False when there was none to link.</summary>
        private static bool LinkLoose(RoadGraph g, List<Piece> pieces)
        {
            int[] group = new int[g.nodes.Length];
            for (int i = 0; i < group.Length; i++)
            {
                group[i] = i;
            }
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 0; i < g.edges.Length; i++)
                {
                    int a = g.edges[i].a;
                    int b = g.edges[i].b;
                    if (group[a] != group[b])
                    {
                        group[a] = group[b] = Mathf.Min(group[a], group[b]);
                        changed = true;
                    }
                }
            }
            // The first node is one of a street.
            int main = group[0];
            Dictionary<int, Piece> links = new Dictionary<int, Piece>();
            for (int n = 0; n < group.Length; n++)
            {
                if (group[n] == main)
                {
                    continue;
                }
                float least = links.TryGetValue(group[n], out Piece known) ? Vector2.Distance(known.a, known.b) : FarJoinMetres;
                Vector2 from = g.nodes[n].At;
                for (int i = 0; i < g.edges.Length; i++)
                {
                    Vector2 a = g.nodes[g.edges[i].a].At;
                    Vector2 b = g.nodes[g.edges[i].b].At;
                    float nearest = RoadGraph.Along(a, b, from);
                    for (int k = -1; k <= 4 && group[g.edges[i].a] == main; k++)
                    {
                        // The nearest point can lie behind water: then another point of the same street may do.
                        Vector2 to = Vector2.Lerp(a, b, k < 0 ? nearest : k * 0.25f);
                        float distance = Vector2.Distance(from, to);
                        if (distance < least && Free(from, to, WadeMetres))
                        {
                            least = distance;
                            links[group[n]] = new Piece { a = from, b = to, name = "the open ground" };
                        }
                    }
                }
            }
            pieces.AddRange(links.Values);
            return links.Count > 0;
        }

        /// <summary>An end that touches nothing gets a short link to the nearest street or path that can be walked to in a straight line.</summary>
        private static void Join(List<Piece> pieces, int mine, int count, Vector2 end)
        {
            float best = JoinMetres;
            Vector2 to = end;
            for (int i = 0; i < count; i++)
            {
                if (i == mine)
                {
                    continue;
                }
                Vector2 at = Vector2.Lerp(pieces[i].a, pieces[i].b, RoadGraph.Along(pieces[i].a, pieces[i].b, end));
                float distance = Vector2.Distance(at, end);
                if (distance <= Touching)
                {
                    return;
                }
                if (distance < best && Free(end, at))
                {
                    best = distance;
                    to = at;
                }
            }
            if (to != end)
            {
                pieces.Add(new Piece { a = end, b = to, name = pieces[mine].name });
            }
        }

        /// <summary>Cuts every piece where another one crosses or touches it, so that a route can turn there.</summary>
        private static RoadGraph Cut(List<Piece> pieces)
        {
            List<RoadNode> nodes = new List<RoadNode>(600);
            List<RoadEdge> edges = new List<RoadEdge>(900);
            Dictionary<Vector2Int, string> ids = new Dictionary<Vector2Int, string>();
            HashSet<string> made = new HashSet<string>();
            List<float> cuts = new List<float>(16);
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece p = pieces[i];
                cuts.Clear();
                cuts.Add(0f);
                cuts.Add(1f);
                for (int k = 0; k < pieces.Count; k++)
                {
                    Piece o = pieces[k];
                    if (k == i || Mathf.Max(o.a.x, o.b.x) < Mathf.Min(p.a.x, p.b.x) - 1f || Mathf.Min(o.a.x, o.b.x) > Mathf.Max(p.a.x, p.b.x) + 1f
                        || Mathf.Max(o.a.y, o.b.y) < Mathf.Min(p.a.y, p.b.y) - 1f || Mathf.Min(o.a.y, o.b.y) > Mathf.Max(p.a.y, p.b.y) + 1f)
                    {
                        continue;
                    }
                    Touch(p, o.a, cuts);
                    Touch(p, o.b, cuts);
                    Vector2 r = p.b - p.a;
                    Vector2 s = o.b - o.a;
                    float cross = r.x * s.y - r.y * s.x;
                    if (Mathf.Abs(cross) > 0.01f)
                    {
                        Vector2 d = o.a - p.a;
                        float t = (d.x * s.y - d.y * s.x) / cross;
                        float u = (d.x * r.y - d.y * r.x) / cross;
                        if (t > 0f && t < 1f && u > 0f && u < 1f)
                        {
                            cuts.Add(t);
                        }
                    }
                }
                cuts.Sort();
                string from = Node(nodes, ids, p.a);
                for (int c = 1; c < cuts.Count; c++)
                {
                    string to = Node(nodes, ids, Vector2.Lerp(p.a, p.b, cuts[c]));
                    if (to != from && made.Add(string.CompareOrdinal(from, to) < 0 ? from + ">" + to : to + ">" + from))
                    {
                        edges.Add(new RoadEdge { from = from, to = to, street = p.name });
                    }
                    from = to;
                }
            }
            return new RoadGraph(nodes.ToArray(), edges.ToArray(), RoadGraph.City.places);
        }

        private static void Touch(Piece p, Vector2 end, List<float> cuts)
        {
            float t = RoadGraph.Along(p.a, p.b, end);
            if ((Vector2.Lerp(p.a, p.b, t) - end).sqrMagnitude < Touching * Touching)
            {
                cuts.Add(t);
            }
        }

        /// <summary>The node at a place; places closer than half a metre are the same one.</summary>
        private static string Node(List<RoadNode> nodes, Dictionary<Vector2Int, string> ids, Vector2 at)
        {
            Vector2Int key = new Vector2Int(Mathf.RoundToInt(at.x * 2f), Mathf.RoundToInt(at.y * 2f));
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    if (ids.TryGetValue(key + new Vector2Int(x, y), out string near))
                    {
                        return near;
                    }
                }
            }
            string id = "w" + nodes.Count;
            ids.Add(key, id);
            nodes.Add(new RoadNode { id = id, x = at.x, z = at.y });
            return id;
        }

        /// <summary>Nothing but ground between two points: no water (or only shallow sea, up to <paramref name="wade"/> metres deep) and no building. The last two metres do not count, because a place can be a front door.</summary>
        public static bool Free(Vector2 from, Vector2 to, float wade = 0f)
        {
            float length = Vector2.Distance(from, to);
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (float d = 0f; d < length - 2f; d += 1f)
            {
                Vector2 p = Vector2.Lerp(from, to, d / length);
                if (Water(p.x, p.y) && !(wade > 0f && !CoastData.IsOld(p.x, p.y) && CoastData.SeaDepth(p.x, p.y) < wade))
                {
                    return false;
                }
                for (int i = 0; i < buildings.Length; i++)
                {
                    if (Mathf.Abs(buildings[i].x - p.x) < 80f && Mathf.Abs(buildings[i].z - p.y) < 80f && Inside(buildings[i], p, -0.4f))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public static bool Inside(IslandBuilding b, Vector2 p, float room)
        {
            Vector3 local = b.Local(new Vector3(p.x, 0f, p.y));
            return Mathf.Abs(local.x) < b.width * 0.5f + room && local.z < room && local.z > -b.depth - room;
        }

        public static bool Water(float x, float z)
        {
            return !MapLayout.InPlayArea(new Vector3(x, 0f, z)) || CoastData.IsOld(x, z) && MapLayout.OverCanal(x, z);
        }
    }
}
