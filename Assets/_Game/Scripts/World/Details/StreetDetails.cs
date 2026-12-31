using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Details
{
    /// <summary>
    /// Street details derived from the actual street geometry (axis-aligned road, bike lane, pavement, quay wall
    /// and water strips), so they fit the original neighbourhood and the expansion alike:
    /// - Road lane marks: dashed centre lines on roads at least 4.5 m wide (Default layer, every level).
    /// - Kerbs along every pavement edge that meets a road or bike lane, a cobble border in the road gutter.
    /// - Manholes on the roads (DetailSmall), quay ladders on the canal walls (Detail).
    /// - Street furniture along the kerbs: bollard rows, bins, bike racks with bikes, planters (Detail).
    /// Furniture keeps clear of doors, lamps, trees, benches, bridges and quay steps.
    /// </summary>
    public static class StreetDetails
    {
        public struct Strip
        {
            public Bounds bounds;
            public bool asphalt;
            public float Top => bounds.max.y;
        }

        public struct KerbRun
        {
            public Vector3 start;
            public Vector3 end;
            /// <summary>Horizontal unit vector from the kerb into the pavement.</summary>
            public Vector3 inward;
            public float top;
            public float roadTop;
            public bool asphalt;
        }

        public const float DashLength = 3f;
        public const float DashGap = 3f;
        public const float FurnitureSpacing = 8f;

        /// <summary>Lane marks and manholes on every road strip.</summary>
        public static int RoadMarks(Transform output, List<Strip> roads, List<Bounds> avoid, CityPalette p)
        {
            Material paint = p.Get("Road_Paint");
            Material iron = p.Get("Iron_Dark");
            int count = 0;
            for (int r = 0; r < roads.Count; r++)
            {
                if (!roads[r].asphalt)
                {
                    continue;
                }
                Bounds b = roads[r].bounds;
                bool alongX = b.size.x >= b.size.z;
                float length = alongX ? b.size.x : b.size.z;
                float width = alongX ? b.size.z : b.size.x;
                if (width < 4.5f || length < 12f)
                {
                    continue;
                }
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                Vector3 start = b.center - axis * (length * 0.5f);
                for (float s = 2f + DashLength * 0.5f; s < length - 2f; s += DashLength + DashGap)
                {
                    Vector3 c = start + axis * s;
                    c.y = b.max.y + 0.005f;
                    if (InsideOther(roads, r, c) || Inside(avoid, c))
                    {
                        continue;
                    }
                    Vector3 size = alongX ? new Vector3(DashLength, 0.01f, 0.12f) : new Vector3(0.12f, 0.01f, DashLength);
                    DetailKit.Box(output, "LaneMark", c, size, paint, 0);
                    count++;
                }
                for (float s = 7f; s < length - 4f; s += 23f)
                {
                    Vector3 c = start + axis * s + across * 1.3f;
                    c.y = b.max.y + 0.01f;
                    if (InsideOther(roads, r, c) || Inside(avoid, c))
                    {
                        continue;
                    }
                    DetailKit.Disc(output, "Manhole", c, Quaternion.identity, 0.7f, 0.02f, iron, CityLayers.DetailSmall);
                    count++;
                }
            }
            return count;
        }

        /// <summary>Finds the pavement edges that border a road or bike lane, as runs of at least 2 m.</summary>
        public static void FindKerbs(List<Strip> walks, List<Strip> roads, List<KerbRun> runs)
        {
            for (int w = 0; w < walks.Count; w++)
            {
                Bounds b = walks[w].bounds;
                bool alongX = b.size.x >= b.size.z;
                float length = alongX ? b.size.x : b.size.z;
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                float halfWidth = (alongX ? b.size.z : b.size.x) * 0.5f;
                Vector3 start = b.center - axis * (length * 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 edge = start + across * (side * halfWidth);
                    float runStart = -1f;
                    int runRoad = -1;
                    for (float s = 0.5f; s <= length; s += 1f)
                    {
                        Vector3 probe = edge + axis * Mathf.Min(s, length - 0.01f) + across * (side * 0.3f);
                        int road = RoadAt(roads, probe, walks[w].Top);
                        bool adjacent = road >= 0;
                        if (adjacent && runStart < 0f)
                        {
                            runStart = s - 0.5f;
                            runRoad = road;
                        }
                        bool last = s + 1f > length;
                        if (runStart >= 0f && (!adjacent || last))
                        {
                            float runEnd = adjacent ? length : s - 0.5f;
                            if (runEnd - runStart >= 2f)
                            {
                                runs.Add(new KerbRun
                                {
                                    start = edge + axis * runStart,
                                    end = edge + axis * runEnd,
                                    inward = -across * side,
                                    top = walks[w].Top,
                                    roadTop = roads[runRoad].Top,
                                    asphalt = roads[runRoad].asphalt
                                });
                            }
                            runStart = -1f;
                        }
                    }
                }
            }
        }

        /// <summary>Kerb stones on each run and a cobble gutter strip where the road is asphalt.</summary>
        public static int Kerbs(Transform output, List<KerbRun> runs, CityPalette p)
        {
            Material kerb = p.Get("Kerb_Grey");
            Material cobble = p.Get("Cobble_Square");
            int count = 0;
            for (int i = 0; i < runs.Count; i++)
            {
                KerbRun run = runs[i];
                Vector3 along = run.end - run.start;
                float length = along.magnitude;
                Vector3 mid = (run.start + run.end) * 0.5f;
                bool alongX = Mathf.Abs(along.x) > Mathf.Abs(along.z);
                float roadTop = run.roadTop;
                Vector3 kerbCenter = mid + run.inward * 0.06f;
                kerbCenter.y = (roadTop + run.top + 0.012f) * 0.5f;
                Vector3 kerbSize = alongX ? new Vector3(length, run.top + 0.012f - roadTop, 0.16f) : new Vector3(0.16f, run.top + 0.012f - roadTop, length);
                DetailKit.Box(output, "Kerb", kerbCenter, kerbSize, kerb, CityLayers.Detail);
                count++;
                if (run.asphalt)
                {
                    Vector3 gutter = mid - run.inward * 0.2f;
                    gutter.y = roadTop + 0.004f;
                    Vector3 gutterSize = alongX ? new Vector3(length, 0.008f, 0.36f) : new Vector3(0.36f, 0.008f, length);
                    DetailKit.Box(output, "CobbleBorder", gutter, gutterSize, cobble, CityLayers.Detail);
                    count++;
                }
            }
            return count;
        }

        /// <summary>Bollard rows, bins, bike racks and planters along the kerbs, at least 8 m apart.</summary>
        public static int Furniture(Transform output, List<KerbRun> runs, List<Vector4> avoidPoints, List<Bounds> avoid, CityPalette p)
        {
            int count = 0;
            for (int i = 0; i < runs.Count; i++)
            {
                KerbRun run = runs[i];
                Vector3 along = run.end - run.start;
                float length = along.magnitude;
                if (length < 4f)
                {
                    continue;
                }
                Vector3 axis = along / length;
                for (float s = 3f; s < length - 2f; s += FurnitureSpacing)
                {
                    Vector3 spot = run.start + axis * s + run.inward * 0.55f;
                    spot.y = run.top;
                    float roll = DetailKit.Hash(spot, 31);
                    if (roll < 0.25f || Inside(avoid, spot) || Near(avoidPoints, spot))
                    {
                        continue;
                    }
                    // How far it reaches from the kerb: on a narrow pavement a rack would stick through the front of a house.
                    float reach = roll < 0.52f ? 0f : roll < 0.68f ? 0.45f : roll < 0.86f ? 1.1f : 0.7f;
                    float side = roll < 0.52f ? 1.4f : roll < 0.68f ? 0.3f : roll < 0.86f ? 1.1f : 0.6f;
                    if (!Fits(spot + run.inward * reach, axis * side))
                    {
                        continue;
                    }
                    Transform item = PropKit.Group(output, "StreetItem");
                    item.localPosition = spot;
                    item.localRotation = Quaternion.LookRotation(run.inward, Vector3.up);
                    if (roll < 0.52f)
                    {
                        Bollards(item, axis, p);
                    }
                    else if (roll < 0.68f)
                    {
                        Bin(item, p);
                    }
                    else if (roll < 0.86f)
                    {
                        BikeRack(item, spot, p);
                    }
                    else
                    {
                        Planter(item, p);
                    }
                    avoidPoints.Add(new Vector4(spot.x, spot.y, spot.z, 2f));
                    count++;
                }
            }
            return count;
        }

        private static bool Fits(Vector3 far, Vector3 side)
        {
            Island.IslandData town = Island.IslandData.Current;
            return town.BuildingAt(far - side, 0.05f) == null && town.BuildingAt(far, 0.05f) == null && town.BuildingAt(far + side, 0.05f) == null;
        }

        /// <summary>Iron ladders down the canal side of long quay walls, every 40 m.</summary>
        public static int Ladders(Transform output, List<Bounds> quayWalls, List<Bounds> water, List<Bounds> avoid, List<Vector4> avoidPoints, float waterLevel, CityPalette p)
        {
            Material iron = p.Get("Iron_Dark");
            int count = 0;
            for (int q = 0; q < quayWalls.Count; q++)
            {
                Bounds b = quayWalls[q];
                bool alongX = b.size.x >= b.size.z;
                float length = alongX ? b.size.x : b.size.z;
                if (length < 15f)
                {
                    continue;
                }
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                float halfWidth = (alongX ? b.size.z : b.size.x) * 0.5f;
                float side = 0f;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    if (Inside(water, b.center + across * (sgn * (halfWidth + 0.8f))))
                    {
                        side = sgn;
                    }
                }
                if (side == 0f)
                {
                    continue;
                }
                Vector3 start = b.center - axis * (length * 0.5f);
                for (float s = 12f; s < length - 6f; s += 40f)
                {
                    Vector3 face = start + axis * s + across * (side * (halfWidth + 0.12f));
                    Vector3 onQuay = face - across * (side * 1f);
                    onQuay.y = b.max.y;
                    if (Inside(avoid, face) || Near(avoidPoints, onQuay))
                    {
                        continue;
                    }
                    avoidPoints.Add(new Vector4(onQuay.x, onQuay.y, onQuay.z, 2f));
                    Ladder(output, face, axis, b.max.y, waterLevel - 1f, iron);
                    count++;
                }
            }
            return count;
        }

        private static void Ladder(Transform output, Vector3 face, Vector3 axis, float top, float bottom, Material iron)
        {
            Transform ladder = PropKit.Group(output, "QuayLadder");
            for (int r = -1; r <= 1; r += 2)
            {
                Vector3 rail = face + axis * (r * 0.22f);
                DetailKit.Bar(ladder, "Rail", new Vector3(rail.x, bottom, rail.z), new Vector3(rail.x, top + 0.6f, rail.z), 0.05f, iron, CityLayers.Detail);
            }
            for (float y = bottom + 0.3f; y < top + 0.1f; y += 0.3f)
            {
                DetailKit.Bar(ladder, "Rung", new Vector3(face.x, y, face.z) - axis * 0.22f, new Vector3(face.x, y, face.z) + axis * 0.22f, 0.03f, iron, CityLayers.Detail);
            }
        }

        private static void Bollards(Transform item, Vector3 axisWorld, CityPalette p)
        {
            Material red = p.Get("Bollard_RedBrown");
            for (int i = -1; i <= 1; i++)
            {
                Vector3 local = item.InverseTransformDirection(axisWorld) * (i * 1.3f) + new Vector3(0f, 0f, -0.25f);
                DetailKit.Cylinder(item, "Bollard", local, 0.09f, 0.85f, red, CityLayers.Detail, true);
                DetailKit.Sphere(item, "BollardTop", local + Vector3.up * 0.85f, Vector3.one * 0.2f, red, CityLayers.Detail);
            }
        }

        private static void Bin(Transform item, CityPalette p)
        {
            Material green = p.Get("Bin_Green");
            DetailKit.Cylinder(item, "Bin", new Vector3(0f, 0f, 0.1f), 0.26f, 0.85f, green, CityLayers.Detail, true);
            DetailKit.Cylinder(item, "BinLid", new Vector3(0f, 0.85f, 0.1f), 0.29f, 0.06f, p.Get("Iron_Dark"), CityLayers.Detail);
        }

        /// <summary>Three rack hoops across the pavement, most with a parked bike.</summary>
        private static void BikeRack(Transform item, Vector3 key, CityPalette p)
        {
            Material metal = p.Get("Metal_Grey");
            Material black = p.Get("Bike_Black");
            string[] frames = { "Bike_Black", "Awning_Red" };
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.8f;
                DetailKit.Bar(item, "RackPost", new Vector3(x, 0f, 0.1f), new Vector3(x, 0.75f, 0.1f), 0.04f, metal, CityLayers.Detail);
                DetailKit.Bar(item, "RackPost", new Vector3(x, 0f, 0.9f), new Vector3(x, 0.75f, 0.9f), 0.04f, metal, CityLayers.Detail);
                DetailKit.Bar(item, "RackTop", new Vector3(x, 0.75f, 0.1f), new Vector3(x, 0.75f, 0.9f), 0.04f, metal, CityLayers.Detail);
                if (DetailKit.Hash(key, 40 + i) < 0.7f)
                {
                    Bike(item, new Vector3(x + 0.18f, 0f, 0.5f), p.Get(frames[(int)(DetailKit.Hash(key, 50 + i) * frames.Length) % frames.Length]), black);
                }
            }
        }

        /// <summary>A bike along local Z: two wheels, a frame triangle, saddle and handlebar.</summary>
        private static void Bike(Transform parent, Vector3 center, Material frame, Material black)
        {
            Quaternion wheel = Quaternion.Euler(0f, 0f, 90f);
            Vector3 back = center + new Vector3(0f, 0.34f, -0.52f);
            Vector3 front = center + new Vector3(0f, 0.34f, 0.52f);
            DetailKit.Disc(parent, "Wheel", back, wheel, 0.68f, 0.04f, black, CityLayers.Detail);
            DetailKit.Disc(parent, "Wheel", front, wheel, 0.68f, 0.04f, black, CityLayers.Detail);
            Vector3 pedal = center + new Vector3(0f, 0.32f, -0.05f);
            Vector3 seat = center + new Vector3(0f, 0.85f, -0.25f);
            Vector3 head = center + new Vector3(0f, 0.85f, 0.38f);
            DetailKit.Bar(parent, "Frame", back, seat, 0.035f, frame, CityLayers.Detail);
            DetailKit.Bar(parent, "Frame", seat, pedal, 0.035f, frame, CityLayers.Detail);
            DetailKit.Bar(parent, "Frame", pedal, head, 0.035f, frame, CityLayers.Detail);
            DetailKit.Bar(parent, "Frame", seat, head, 0.035f, frame, CityLayers.Detail);
            DetailKit.Bar(parent, "Frame", head, front, 0.035f, frame, CityLayers.Detail);
            DetailKit.Bar(parent, "Frame", back, pedal, 0.03f, frame, CityLayers.Detail);
            DetailKit.Box(parent, "Saddle", seat + Vector3.up * 0.05f, new Vector3(0.12f, 0.05f, 0.24f), black, CityLayers.Detail);
            DetailKit.Bar(parent, "Handlebar", head + new Vector3(-0.28f, 0.12f, 0f), head + new Vector3(0.28f, 0.12f, 0f), 0.03f, black, CityLayers.Detail);
        }

        private static void Planter(Transform item, CityPalette p)
        {
            DetailKit.Box(item, "Planter", new Vector3(0f, 0.25f, 0.35f), new Vector3(1.2f, 0.5f, 0.6f), p.Get("Concrete_Planter"), CityLayers.Detail, true);
            DetailKit.Box(item, "PlanterSoil", new Vector3(0f, 0.49f, 0.35f), new Vector3(1.05f, 0.04f, 0.45f), p.Get("Soil_Dark"), CityLayers.Detail);
            DetailKit.Sphere(item, "Shrub", new Vector3(0f, 0.75f, 0.35f), new Vector3(1.0f, 0.6f, 0.5f), p.Get("Hedge_Green"), CityLayers.Detail);
        }

        /// <summary>Iron railings on the canal edge of quay walls, 5 m out from each bridge end (the quay edge already has an invisible blocker).</summary>
        public static int BridgeRailings(Transform output, List<Bounds> quayWalls, List<Bounds> water, List<Bounds> bridges, CityPalette p)
        {
            Material iron = p.Get("Railing_Metal");
            int count = 0;
            for (int q = 0; q < quayWalls.Count; q++)
            {
                Bounds b = quayWalls[q];
                bool alongX = b.size.x >= b.size.z;
                Vector3 across = alongX ? Vector3.forward : Vector3.right;
                float halfWidth = (alongX ? b.size.z : b.size.x) * 0.5f;
                float side = 0f;
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    if (Inside(water, b.center + across * (sgn * (halfWidth + 0.8f))))
                    {
                        side = sgn;
                    }
                }
                if (side == 0f)
                {
                    continue;
                }
                float lo = alongX ? b.min.x : b.min.z;
                float hi = alongX ? b.max.x : b.max.z;
                float edge = (alongX ? b.center.z : b.center.x) + side * (halfWidth - 0.08f);
                for (int i = 0; i < bridges.Count; i++)
                {
                    Bounds bridge = bridges[i];
                    bridge.Expand(1f);
                    if (!bridge.Intersects(b))
                    {
                        continue;
                    }
                    float bLo = alongX ? bridge.min.x : bridge.min.z;
                    float bHi = alongX ? bridge.max.x : bridge.max.z;
                    count += RailingRun(output, alongX, edge, Mathf.Max(lo, bLo - 5f), Mathf.Min(hi, bLo), b.max.y, iron);
                    count += RailingRun(output, alongX, edge, Mathf.Max(lo, bHi), Mathf.Min(hi, bHi + 5f), b.max.y, iron);
                }
            }
            return count;
        }

        private static int RailingRun(Transform output, bool alongX, float edge, float from, float to, float top, Material iron)
        {
            if (to - from < 1.5f)
            {
                return 0;
            }
            Transform railing = PropKit.Group(output, "QuayRailing");
            Vector3 Point(float s, float y) => alongX ? new Vector3(s, y, edge) : new Vector3(edge, y, s);
            DetailKit.Bar(railing, "Rail", Point(from, top + 0.95f), Point(to, top + 0.95f), 0.05f, iron, CityLayers.Detail);
            DetailKit.Bar(railing, "Rail", Point(from, top + 0.5f), Point(to, top + 0.5f), 0.03f, iron, CityLayers.Detail);
            int posts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 1.25f));
            for (int i = 0; i <= posts; i++)
            {
                float s = Mathf.Lerp(from, to, (float)i / posts);
                DetailKit.Bar(railing, "Post", Point(s, top), Point(s, top + 0.95f), 0.04f, iron, CityLayers.Detail);
            }
            return 1;
        }

        /// <summary>Sagging overhead cables between neighbouring lamps in the same row (8 to 30 m apart).</summary>
        public static int Cables(Transform output, IReadOnlyList<Vector3> lamps, CityPalette p)
        {
            Material black = p.Get("Bike_Black");
            int count = 0;
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 a = lamps[i];
                int best = -1;
                float bestDistance = 30f;
                for (int j = 0; j < lamps.Count; j++)
                {
                    Vector3 b = lamps[j];
                    bool sameRow = Mathf.Abs(b.y - a.y) < 0.3f && ((Mathf.Abs(b.z - a.z) < 0.3f && b.x > a.x) || (Mathf.Abs(b.x - a.x) < 0.3f && b.z > a.z));
                    float distance = Vector3.Distance(a, b);
                    if (j != i && sameRow && distance > 8f && distance < bestDistance)
                    {
                        best = j;
                        bestDistance = distance;
                    }
                }
                if (best < 0)
                {
                    continue;
                }
                Vector3 end = lamps[best];
                Vector3 previous = a;
                const int segments = 4;
                for (int s = 1; s <= segments; s++)
                {
                    float t = (float)s / segments;
                    Vector3 point = Vector3.Lerp(a, end, t) + Vector3.down * (4f * t * (1f - t) * bestDistance * 0.025f);
                    DetailKit.Bar(output, "Cable", previous, point, 0.025f, black, CityLayers.DetailSmall);
                    previous = point;
                }
                count++;
            }
            return count;
        }

        private static int RoadAt(List<Strip> roads, Vector3 point, float walkTop)
        {
            for (int i = 0; i < roads.Count; i++)
            {
                Bounds b = roads[i].bounds;
                if (roads[i].Top < walkTop - 0.05f && point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool InsideOther(List<Strip> roads, int self, Vector3 point)
        {
            for (int i = 0; i < roads.Count; i++)
            {
                Bounds b = roads[i].bounds;
                if (i != self && point.x > b.min.x && point.x < b.max.x && point.z > b.min.z && point.z < b.max.z)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool Inside(List<Bounds> boxes, Vector3 point)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                Bounds b = boxes[i];
                if (point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Near(List<Vector4> points, Vector3 spot)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Vector4 a = points[i];
                float dx = a.x - spot.x;
                float dz = a.z - spot.z;
                if (dx * dx + dz * dz < a.w * a.w)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
