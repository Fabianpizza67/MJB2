using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>Checks of the big part of the map, with everything built: no holes, no way into the sea, nothing in the way on streets and parking places.</summary>
    public static class SelfTestsMainland
    {
        public static void Run()
        {
            Size();
            Ground();
            Edges();
            Overlaps();
            Parking();
            Bridges();
        }

        private static void Size()
        {
            int land = 0;
            int old = 0;
            for (float x = -170f; x < 1180f; x += 5f)
            {
                for (float z = -372f; z < 112f; z += 5f)
                {
                    bool inside = MapLayout.InPlayArea(new Vector3(x, 0f, z)) && !MapLayout.OverCanal(x, z);
                    land += inside ? 25 : 0;
                    old += inside && x < MapLayout.IslandEastX && Mathf.Abs(z) < MapLayout.PlayHalfZ ? 25 : 0;
                }
            }
            SelfTests.Check(land > old * 4.5f, "mainland: the land is " + ((float)land / old).ToString("0.0") + " times as big as before (" + land + " square metres)");
            IslandData d = IslandData.Current;
            int homes = 0;
            foreach (IslandBuilding b in d.buildings)
            {
                homes += b.InTown ? 1 : 0;
            }
            SelfTests.Check(homes > 250, "mainland: " + homes + " new buildings");
        }

        private static void Ground()
        {
            int misses = 0;
            int samples = 0;
            string first = string.Empty;
            for (float x = MapLayout.MainWestX + 1.3f; x < MapLayout.PrisonEastX; x += 5f)
            {
                for (float z = MapLayout.MainSouthZ + 1.1f; z < MapLayout.MainNorthZ; z += 5f)
                {
                    if (!MapLayout.OnMainland(x, z) && !MapLayout.OnPrisonIsland(x, z) && !MapLayout.OnEastCrossing(x, z) && !MapLayout.OnSouthCrossing(x, z))
                    {
                        continue;
                    }
                    samples++;
                    float lowest = MapLayout.OverCanal(x, z) ? -2.6f : -0.05f;
                    if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y < lowest)
                    {
                        misses++;
                        first = " first at " + x + ", " + z;
                    }
                }
            }
            SelfTests.Check(misses == 0 && samples > 10000, "mainland: no holes in the ground (" + misses + " of " + samples + ")" + first);
        }

        /// <summary>From everywhere just inside the edge a ray outwards must meet a wall.</summary>
        private static void Edges()
        {
            int misses = 0;
            string first = string.Empty;
            for (float t = 0.005f; t < 1f; t += 0.01f)
            {
                float z = Mathf.Lerp(MapLayout.MainSouthZ, MapLayout.MainNorthZ, t);
                bool gate = Mathf.Abs(z - MapLayout.PrisonBridgeZ) < MapLayout.PrisonBridgeHalf;
                if (!gate)
                {
                    SelfTestsIsland.Probe(new Vector3(MapLayout.MainEastX - 3f, 2.5f, z), Vector3.right, ref misses, ref first);
                }
                SelfTestsIsland.Probe(new Vector3(Mathf.Lerp(MapLayout.MainWestX, MapLayout.MainEastX, t), 2.5f, MapLayout.MainSouthZ + 3f), Vector3.back, ref misses, ref first);
                SelfTestsIsland.Probe(new Vector3(Mathf.Lerp(MapLayout.EastWorldX + 1f, MapLayout.MainEastX, t), 2.5f, MapLayout.MainNorthZ - 3f), Vector3.forward, ref misses, ref first);
                if (z < -MapLayout.WorldHalfZ)
                {
                    SelfTestsIsland.Probe(new Vector3(MapLayout.MainWestX + 3f, 2.5f, z), Vector3.left, ref misses, ref first);
                }
                else if (!MapLayout.OnEastCrossing(MapLayout.EastWorldX, z))
                {
                    SelfTestsIsland.Probe(new Vector3(MapLayout.EastWorldX + 3f, 0.4f, z), Vector3.left, ref misses, ref first);
                }
                float ring = Mathf.Lerp(MapLayout.MainWestX, MapLayout.EastWorldX, t);
                if (!MapLayout.OnSouthCrossing(ring, -MapLayout.WorldHalfZ))
                {
                    SelfTestsIsland.Probe(new Vector3(ring, 2.5f, -MapLayout.WorldHalfZ - 3f), Vector3.forward, ref misses, ref first);
                }
                float px = Mathf.Lerp(MapLayout.PrisonWestX, MapLayout.PrisonEastX, t);
                float pz = Mathf.Lerp(MapLayout.PrisonSouthZ, MapLayout.PrisonNorthZ, t);
                SelfTestsIsland.Probe(new Vector3(px, 2.5f, MapLayout.PrisonNorthZ - 3f), Vector3.forward, ref misses, ref first);
                SelfTestsIsland.Probe(new Vector3(px, 2.5f, MapLayout.PrisonSouthZ + 3f), Vector3.back, ref misses, ref first);
                SelfTestsIsland.Probe(new Vector3(MapLayout.PrisonEastX - 3f, 2.5f, pz), Vector3.right, ref misses, ref first);
                if (Mathf.Abs(pz - MapLayout.PrisonBridgeZ) > MapLayout.PrisonBridgeHalf)
                {
                    SelfTestsIsland.Probe(new Vector3(MapLayout.PrisonWestX + 3f, 2.5f, pz), Vector3.left, ref misses, ref first);
                }
                float bx = Mathf.Lerp(MapLayout.MainEastX, MapLayout.PrisonWestX, t);
                SelfTestsIsland.Probe(new Vector3(bx, 1.5f, MapLayout.PrisonBridgeZ), Vector3.forward, ref misses, ref first);
                SelfTestsIsland.Probe(new Vector3(bx, 1.5f, MapLayout.PrisonBridgeZ), Vector3.back, ref misses, ref first);
            }
            SelfTests.Check(misses == 0, "mainland: nobody can fall or drive into the sea (" + misses + " open)" + first);
        }

        private static void Overlaps()
        {
            string bad = string.Empty;
            List<Rect> all = new List<Rect>();
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                Vector3 a = b.World(new Vector3(-b.width * 0.5f, 0f, 0f));
                Vector3 c = b.World(new Vector3(b.width * 0.5f, 0f, -b.depth));
                Rect r = Rect.MinMaxRect(Mathf.Min(a.x, c.x) + 0.05f, Mathf.Min(a.z, c.z) + 0.05f, Mathf.Max(a.x, c.x) - 0.05f, Mathf.Max(a.z, c.z) - 0.05f);
                foreach (Rect o in all)
                {
                    bad += r.Overlaps(o) ? " " + b.kind + " at " + b.x + ", " + b.z : string.Empty;
                }
                all.Add(r);
                foreach (StreetLine s in IslandData.Current.streets)
                {
                    if (b.InTown && s.points.Length == 4)
                    {
                        Rect road = Rect.MinMaxRect(Mathf.Min(s.points[0], s.points[2]) - 0.5f, Mathf.Min(s.points[1], s.points[3]) - 0.5f, Mathf.Max(s.points[0], s.points[2]) + 0.5f, Mathf.Max(s.points[1], s.points[3]) + 0.5f);
                        bad += r.Overlaps(road) ? " " + b.kind + " at " + b.x + ", " + b.z + " on " + s.name : string.Empty;
                    }
                }
            }
            SelfTests.Check(bad.Length == 0, "mainland: no building stands in another one or on a street" + bad);
        }

        private static void Parking()
        {
            float[] s = MainlandData.Current.spots;
            string blocked = string.Empty;
            string onRoad = string.Empty;
            string outside = string.Empty;
            for (int i = 0; i + 6 <= s.Length; i += 6)
            {
                Vector3 at = new Vector3(s[i], s[i + 5], s[i + 1]);
                string where = " " + at.x.ToString("0") + "," + at.z.ToString("0");
                if (!Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - at.y) > 0.04f)
                {
                    blocked += where + " (height " + hit.point.y.ToString("0.00") + ")";
                }
                foreach (Collider c in Physics.OverlapBox(at + Vector3.up * 0.95f, new Vector3(0.95f, 0.6f, 2.2f), Quaternion.Euler(0f, s[i + 2], 0f), ~0, QueryTriggerInteraction.Ignore))
                {
                    blocked += where + " (" + c.transform.parent?.name + "/" + c.name + ")";
                    break;
                }
                // A car in it stands beside the driving lanes, not on them.
                float room = 1.0f;
                onRoad += Roads.RoadGraph.City.Nearest(new Vector2(at.x, at.z)).distance < 3f + room ? where : string.Empty;
                outside += ParkingZones.Current.At(at.x, at.z) == null ? where : string.Empty;
            }
            SelfTests.Check(blocked.Length == 0, "parking: a car fits in every one of the " + s.Length / 6 + " marked places" + blocked);
            SelfTests.Check(onRoad.Length == 0, "parking: no marked place is on a road" + onRoad);
            SelfTests.Check(outside.Length == 0 && ParkingZones.Current.zones.Length >= 40, "parking: every place is in one of the " + ParkingZones.Current.zones.Length + " zones of the data file" + outside);
        }

        private static void Bridges()
        {
            bool open = true;
            string shut = string.Empty;
            foreach (float x in MapLayout.SouthBridges)
            {
                bool free = SelfTestsIsland.Free(new Vector3(x + 1.5f, 0.2f, -58f), new Vector3(x + 1.5f, 0.2f, -156f));
                open &= free;
                shut += free ? string.Empty : " lane at " + x;
            }
            bool prison = SelfTestsIsland.Free(new Vector3(1005f, 0.2f, MapLayout.PrisonBridgeZ + 1.5f), new Vector3(1100f, 0.2f, MapLayout.PrisonBridgeZ + 1.5f));
            shut += prison ? string.Empty : " prison bridge";
            SelfTests.Check(open && prison, "mainland: the lanes to the farmland and the bridge to the prison are free" + shut);
        }
    }
}
