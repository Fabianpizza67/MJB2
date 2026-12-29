using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Homes.UI;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>The building of the hospital: from the stairs you can walk to every room, bed, desk and lift on every floor, and there is a floor under all of it.</summary>
    public static class SelfTestsHospital
    {
        private const float Step = 0.1f;

        /// <summary>Half as wide as somebody who walks.</summary>
        private const float Body = 0.27f;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "hospital: " + what);
        }

        public static void Run()
        {
            IslandBuilding b = HospitalPlaces.Building;
            Check(b != null && b.floors == HospitalPlaces.Floors && Mathf.Approximately(b.floorHeight, HospitalPlaces.FloorHigh), "the building has the floors that the rooms are made for");
            if (b == null)
            {
                return;
            }
            Check(DoorPlan.All.Count <= DoorPlan.MaxDoors, "all doors of the map fit in the state of the doors (" + DoorPlan.All.Count + ")");
            CityMesh outside = new CityMesh();
            HomeBuilder.Build(outside, b);
            HashSet<DeskKind> desks = new HashSet<DeskKind>();
            for (int floor = 0; floor < b.floors; floor++)
            {
                Storey(b, floor, outside, desks);
            }
            DeskKind[] wanted = { DeskKind.HospitalDesk, DeskKind.Pharmacy, DeskKind.HospitalLocker, DeskKind.HospitalChief, DeskKind.HospitalBed, DeskKind.Lift };
            for (int i = 0; i < wanted.Length; i++)
            {
                Check(desks.Contains(wanted[i]) && CityDeskUse.PageOf(wanted[i]) != null, "there is a " + wanted[i] + " with a page");
            }
            Lifts(b);
        }

        private static void Storey(IslandBuilding b, int floor, CityMesh outside, HashSet<DeskKind> kinds)
        {
            List<DeskSpec> desks = new List<DeskSpec>();
            InteriorPart part = new List<InteriorPart>(InteriorPlans.Parts).Find(p => p.building == b && p.number == floor);
            CityMesh mesh = InteriorPlans.Build(part, desks, true);
            List<SolidBox> solids = new List<SolidBox>(mesh.solids);
            solids.AddRange(outside.solids);
            int wide = Mathf.CeilToInt(b.width / Step);
            int deep = Mathf.CeilToInt(b.depth / Step);
            bool[] shut = new bool[wide * deep];
            bool[] ground = new bool[wide * deep];
            float y = floor * b.floorHeight;
            for (int i = 0; i < solids.Count; i++)
            {
                SolidBox s = solids[i];
                Vector3 c = b.Local(s.centre);
                float turn = s.yaw - b.yaw;
                bool across = Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)) > 0.7f;
                float x = (across ? s.size.z : s.size.x) * 0.5f;
                float z = (across ? s.size.x : s.size.z) * 0.5f;
                float low = c.y - s.size.y * 0.5f - y;
                float high = c.y + s.size.y * 0.5f - y;
                if (Mathf.Abs(s.pitch) > 0.1f)
                {
                    // The stairs: they start and end on this floor, so they are no wall here.
                    continue;
                }
                bool isFloor = high > -0.05f && high < 0.05f;
                bool blocks = low < 1.7f && high > 0.35f;
                float grow = isFloor ? 0f : Body;
                for (int gx = Mathf.Max(0, Cell(c.x - x - grow, b.width * 0.5f)); (isFloor || blocks) && gx <= Mathf.Min(wide - 1, Cell(c.x + x + grow, b.width * 0.5f)); gx++)
                {
                    for (int gz = Mathf.Max(0, Cell(c.z - z - grow, b.depth)); gz <= Mathf.Min(deep - 1, Cell(c.z + z + grow, b.depth)); gz++)
                    {
                        ground[gz * wide + gx] |= isFloor;
                        shut[gz * wide + gx] |= blocks;
                    }
                }
            }
            // Doors are open here; whoever may not go through is asked by the server.
            bool[] seen = new bool[wide * deep];
            Queue<int> open = new Queue<int>();
            int start = Cell(-10.5f, b.depth) * wide + Cell(-1.5f, b.width * 0.5f);
            open.Enqueue(start);
            seen[start] = true;
            int hollow = 0;
            while (open.Count > 0)
            {
                int at = open.Dequeue();
                int gx = at % wide;
                int gz = at / wide;
                float lx = (gx + 0.5f) * Step - b.width * 0.5f;
                float lz = (gz + 0.5f) * Step - b.depth;
                bool stairs = lx > HospitalPlaces.StairLeft - 0.1f && lx < HospitalPlaces.StairRight + 0.1f && lz > HospitalPlaces.StairHead - 0.1f && lz < HospitalPlaces.StairFoot + 0.1f;
                hollow += ground[at] || stairs ? 0 : 1;
                for (int d = 0; d < 4; d++)
                {
                    int nx = gx + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int nz = gz + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    int n = nz * wide + nx;
                    if (nx >= 0 && nz >= 0 && nx < wide && nz < deep && !seen[n] && !shut[n])
                    {
                        seen[n] = true;
                        open.Enqueue(n);
                    }
                }
            }
            Check(hollow == 0, "floor " + floor + " is solid wherever you can walk (" + hollow + " holes)");
            for (int bed = 0; bed < HospitalPlaces.Beds; bed++)
            {
                if (HospitalPlaces.FloorOf(bed) == floor)
                {
                    Vector3 beside = b.Local(HospitalPlaces.BesideBed(bed, out _));
                    Check(Near(seen, wide, deep, b, beside, 0.25f), "you can stand beside bed " + bed + " (" + HospitalPlaces.KindOf(bed) + ") on floor " + floor);
                }
            }
            for (int i = 0; i < desks.Count; i++)
            {
                kinds.Add(desks[i].kind);
                Vector3 middle = (desks[i].min + desks[i].max) * 0.5f;
                Vector3 half = (desks[i].max - desks[i].min) * 0.5f;
                Check(Near(seen, wide, deep, b, middle, Mathf.Max(half.x, half.z) + 0.9f), "you can walk up to the " + desks[i].kind + " at " + middle.x.ToString("0.0") + ", " + middle.z.ToString("0.0") + " on floor " + floor);
                Check(middle.y > y && middle.y < y + 3f, "the " + desks[i].kind + " is on its own floor");
            }
            foreach (HospitalWay way in HospitalPlan.Ways)
            {
                if (way.floor == floor)
                {
                    float z = way.front ? HospitalPlaces.HallZ : HospitalPlaces.BackZ;
                    float beyond = way.front ? 1f : -1f;
                    Check(Near(seen, wide, deep, b, new Vector3(way.x, 0f, z + beyond), way.open ? way.width * 0.5f : 0.2f), "the way " + (way.sign ?? way.kind.ToString()) + " at " + way.x.ToString("0.0") + " on floor " + floor + " leads into a room");
                }
            }
            // The foot of the flight up and the end of the flight that comes from below.
            Check(floor == b.floors - 1 || Near(seen, wide, deep, b, new Vector3(-2.3f, 0f, HospitalPlaces.StairFoot + 0.5f), 0.2f), "the stairs up can be reached on floor " + floor);
            Check(floor == 0 || Near(seen, wide, deep, b, new Vector3(-2.3f, 0f, HospitalPlaces.StairHead - 0.6f), 0.2f), "the stairs from below end on floor " + floor);
        }

        private static int Cell(float at, float from)
        {
            return Mathf.FloorToInt((at + from) / Step);
        }

        private static bool Near(bool[] seen, int wide, int deep, IslandBuilding b, Vector3 local, float metres)
        {
            int around = Mathf.CeilToInt(metres / Step);
            int cx = Cell(local.x, b.width * 0.5f);
            int cz = Cell(local.z, b.depth);
            for (int x = Mathf.Max(0, cx - around); x <= Mathf.Min(wide - 1, cx + around); x++)
            {
                for (int z = Mathf.Max(0, cz - around); z <= Mathf.Min(deep - 1, cz + around); z++)
                {
                    if (seen[z * wide + x])
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void Lifts(IslandBuilding b)
        {
            int doors = 0;
            for (int i = 0; i < DoorPlan.All.Count; i++)
            {
                DoorSpec d = DoorPlan.All[i];
                if (d.kind == DoorKind.Lift)
                {
                    doors++;
                    Vector3 inside = b.World(d.local + new Vector3(0f, 0.1f, -1.2f));
                    Check(HospitalPlaces.LiftOf(inside) == HospitalLifts.LiftOf(d) && HospitalPlaces.StoreyOf(inside) == HospitalLifts.FloorOf(d) && HospitalPlaces.LiftOf(b.World(d.local + Vector3.forward * 0.6f)) < 0,
                        "the cabin behind door " + d.index + " is lift " + d.cell + " on floor " + HospitalLifts.FloorOf(d));
                }
            }
            Check(doors == HospitalPlaces.Lifts * HospitalPlaces.Floors, "every lift has a door on every floor");
        }
    }
}
