using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.World.Expansion;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>Edit-mode checks of the island: names, numbers, doors that are free, rooms that can be walked through, and no way off the map.</summary>
    public static class SelfTestsIsland
    {
        public static void Run()
        {
            Names();
            Doors();
            DoorState();
            Distances();
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion == null)
            {
                SelfTests.Check(false, "island: the scene has a CityExpansion");
                return;
            }
            if (expansion.Generated == null)
            {
                expansion.Build(true);
            }
            // The painted doors of the town hall and the old bank stand where the real doors are; the game takes them away at load.
            Transform painted = IslandWorld.FindDeep(IslandWorld.FindDeep(expansion.transform, "TownHallBuilding"), "Door");
            GameObject bank = OldBank(expansion);
            painted?.gameObject.SetActive(false);
            bank?.SetActive(false);
            GameObject all = IslandWorld.BuildAll(null);
            try
            {
                Physics.SyncTransforms();
                Ground();
                Edges();
                SelfTestsMainland.Run();
                Doorways();
                Flats();
                Walk();
            }
            finally
            {
                IslandWorld.Free(all);
                painted?.gameObject.SetActive(true);
                bank?.SetActive(true);
                Physics.SyncTransforms();
            }
        }

        private static GameObject OldBank(CityExpansion expansion)
        {
            foreach (GameObject root in expansion.gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "City_Buildings")
                {
                    Transform found = IslandWorld.FindDeep(root.transform, "Bank");
                    return found != null ? found.gameObject : null;
                }
            }
            return null;
        }

        private static void Names()
        {
            IslandData d = IslandData.Current;
            HashSet<string> streets = new HashSet<string>();
            bool known = true;
            foreach (StreetLine s in d.streets)
            {
                streets.Add(s.name);
            }
            foreach (Roads.RoadEdge e in Roads.RoadGraph.City.edges)
            {
                known &= streets.Contains(e.street);
            }
            SelfTests.Check(streets.Count >= 30 && streets.Count >= 110 && d.districts.Length >= 10 && d.districts.Length <= 13, "island: " + streets.Count + " street names in " + d.districts.Length + " districts");
            SelfTests.Check(known, "island: the navigation uses only street names that are on the signs");
            HashSet<string> signed = new HashSet<string>();
            foreach (StreetSign s in d.signs)
            {
                signed.Add(s.street);
            }
            HashSet<string> addresses = new HashSet<string>();
            string twice = string.Empty;
            bool all = true;
            foreach (IslandBuilding b in d.buildings)
            {
                all &= streets.Contains(b.street) && int.TryParse(b.number, out int n) && n > 0;
                if (b.kind != "bank" && b.kind != "hall" && !addresses.Add(b.street + " " + b.number))
                {
                    twice += " " + b.street + " " + b.number;
                }
            }
            foreach (NumberPlate p in d.plates)
            {
                all &= streets.Contains(p.street);
                if (!addresses.Add(p.street + " " + p.number))
                {
                    twice += " " + p.street + " " + p.number;
                }
            }
            SelfTests.Check(all && twice.Length == 0, "island: " + addresses.Count + " homes and buildings have a street and their own number" + twice);
            string inTheWay = string.Empty;
            for (int i = 0; i < d.signs.Length; i++)
            {
                foreach (StreetLine s in d.streets)
                {
                    inTheWay += s.DistanceTo(d.signs[i].x, d.signs[i].z) < s.width * 0.5f + 0.5f ? " " + d.signs[i].street + " on " + s.name : string.Empty;
                }
                for (int j = 0; j < i; j++)
                {
                    inTheWay += (new Vector2(d.signs[i].x, d.signs[i].z) - new Vector2(d.signs[j].x, d.signs[j].z)).magnitude < 1.5f ? " " + d.signs[i].street + " in " + d.signs[j].street : string.Empty;
                }
            }
            SelfTests.Check(inTheWay.Length == 0, "island: no street sign stands on a street or in another sign" + inTheWay);
            SelfTests.Check(signed.Count >= 30, "island: " + signed.Count + " streets have a sign");
            foreach (string place in new[] { "Town hall", "Bank", "Cafe", "Apartment block", "Locksmith" })
            {
                bool found = false;
                foreach (NamedPlace p in d.places)
                {
                    found |= p.name == place && MapLayout.InPlayArea(new Vector3(p.x, 0f, p.z));
                }
                SelfTests.Check(found, "island: the map has the place " + place);
            }
            SelfTests.Check(d.DistrictAt(231f, 20f) == "Lindeneiland" && d.StreetAt(231f, 19f, 6f)?.name == "Lindenkade", "island: a place knows its street and district");
        }

        private static void Doors()
        {
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            int entrances = 0;
            bool order = true;
            for (int i = 0; i < doors.Count; i++)
            {
                entrances += doors[i].kind == DoorKind.Entrance ? 1 : 0;
                order &= doors[i].index == i;
            }
            List<int> flats = DoorPlan.FlatNumbers();
            SelfTests.Check(entrances > 250 && doors[0].building.kind == IslandData.Current.buildings[FirstEntered()].kind && order && doors.Count <= DoorPlan.MaxDoors, "doors: " + entrances + " front doors, " + doors.Count + " doors in all, in order");
            SelfTests.Check(flats.Count == 72 && new HashSet<int>(flats).Count == 72 && flats[0] == 101 && flats[71] == 324, "doors: 72 apartments, 101 to 324, every number once");
            SelfTests.Check(DoorPlan.Flat(205) != null && DoorPlan.Flat(205).flat == 205 && DoorPlan.Flat(125) == null && DoorPlan.Flat(0) == null, "doors: an apartment is found by its number");
        }

        private static int FirstEntered()
        {
            IslandBuilding[] all = IslandData.Current.buildings;
            int i = 0;
            while (!all[i].CanEnter)
            {
                i++;
            }
            return i;
        }

        private static void DoorState()
        {
            DoorBits bits = default;
            bool right = true;
            foreach (int i in new[] { 0, 63, 64, 79, 127, 128, 191, 192, 300, 450, 511 })
            {
                bits = bits.With(i, true);
                right &= bits.Get(i);
            }
            right &= !bits.Get(1) && !bits.Get(65) && !bits.Get(190);
            foreach (int i in new[] { 0, 63, 64, 79, 127, 128, 191, 192, 300, 450, 511 })
            {
                bits = bits.With(i, false);
            }
            SelfTests.Check(right && bits.Equals(default), "doors: the state of every door is its own bit");
            DoorSpec door = DoorPlan.Flat(101);
            Vector3 along = Quaternion.Euler(0f, door.Yaw, 0f) * Vector3.right;
            Vector3 through = Quaternion.Euler(0f, door.Yaw, 0f) * Vector3.forward;
            SelfTests.Check(CityDoorsNet.InDoorway(door, door.World) && CityDoorsNet.InDoorway(door, door.World + along * 0.3f) && !CityDoorsNet.InDoorway(door, door.World + through * 0.7f)
                && !CityDoorsNet.InDoorway(door, door.World + Vector3.up * 2.7f), "doors: somebody in the doorway is seen, somebody beside or above it is not");
        }

        /// <summary>Loading has a wide gap between coming and going, so nothing flickers at the edge.</summary>
        private static void Distances()
        {
            SelfTests.Check(!Vehicles.VehicleVisibility.ShouldSee(false, false, 380f) && Vehicles.VehicleVisibility.ShouldSee(true, false, 380f) && !Vehicles.VehicleVisibility.ShouldSee(true, false, 430f)
                && Vehicles.VehicleVisibility.ShouldSee(false, true, 900f), "far cars: sent inside 350 m, kept to 420 m, always when somebody is in them");
            IslandCell cell = new IslandCell(2, 0);
            SelfTests.Check(cell.Distance(new Vector3(80f, 5f, 10f)) == 0f && Mathf.Abs(cell.Distance(new Vector3(130f, 0f, 0f)) - 30f) < 0.01f && IslandWorld.Slack >= 20f && InteriorPlans.Slack >= 4f,
                "cells: the distance is measured to the edge of the cell, with a gap before it goes");
        }

        private static void Ground()
        {
            int misses = 0;
            int samples = 0;
            string first = string.Empty;
            for (float x = MapLayout.PlayHalfX + 0.3f; x < MapLayout.IslandEastX; x += 2f)
            {
                for (float z = -MapLayout.PlayHalfZ + 1f; z < MapLayout.PlayHalfZ; z += 2f)
                {
                    samples++;
                    if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y < -2.6f)
                    {
                        misses++;
                        first = " first at " + x + ", " + z;
                    }
                }
            }
            SelfTests.Check(misses == 0, "island: no holes in the ground (" + misses + " of " + samples + ")" + first);
        }

        private static void Edges()
        {
            int misses = 0;
            string first = string.Empty;
            for (float t = 0.01f; t < 1f; t += 0.02f)
            {
                float x = Mathf.Lerp(MapLayout.IslandWestX, MapLayout.IslandEastX, t);
                float z = Mathf.Lerp(-MapLayout.PlayHalfZ, MapLayout.PlayHalfZ, t);
                Probe(new Vector3(x, 1f, MapLayout.PlayHalfZ - 3f), Vector3.forward, ref misses, ref first);
                if (!MapLayout.OnSouthCrossing(x, -MapLayout.PlayHalfZ))
                {
                    Probe(new Vector3(x, 1f, -MapLayout.PlayHalfZ + 3f), Vector3.back, ref misses, ref first);
                }
                if (!MapLayout.OnEastCrossing(MapLayout.IslandEastX, z))
                {
                    Probe(new Vector3(MapLayout.IslandEastX - 3f, 1f, z), Vector3.right, ref misses, ref first);
                }
                if (!MapLayout.OnCrossing(MapLayout.IslandWestX, z))
                {
                    Probe(new Vector3(MapLayout.IslandWestX + 3f, -0.2f, z), Vector3.left, ref misses, ref first);
                }
                float c = Mathf.Lerp(MapLayout.PlayHalfX, MapLayout.IslandWestX, t);
                foreach (float side in new[] { -1f, 1f })
                {
                    Probe(new Vector3(c, 1.5f, side * 13f), Vector3.forward, ref misses, ref first);
                    Probe(new Vector3(c, 1.5f, side * 13f), Vector3.back, ref misses, ref first);
                }
            }
            SelfTests.Check(misses == 0, "island: nobody can leave it into the outer water (" + misses + " open)" + first);
            bool open = true;
            foreach (float z in new[] { 9f, 13f, 17f })
            {
                open &= Free(new Vector3(147f, 0.2f, z), new Vector3(166f, 0.2f, z)) && Free(new Vector3(147f, 0.2f, -z), new Vector3(166f, 0.2f, -z));
                open &= Free(new Vector3(359f, 0.2f, z), new Vector3(376f, 0.2f, z)) && Free(new Vector3(359f, 0.2f, -z), new Vector3(376f, 0.2f, -z));
            }
            SelfTests.Check(open, "island: the bridges to the old city and to the new town are free on the road and both cycle paths");
        }

        internal static void Probe(Vector3 origin, Vector3 direction, ref int misses, ref string first)
        {
            if (!Physics.Raycast(origin, direction, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                misses++;
                first = " at " + origin.ToString("F0") + " " + direction.ToString("F0");
            }
        }

        /// <summary>A body of a person fits all the way from one point to the other.</summary>
        internal static bool Free(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            Vector3 low = from + Vector3.up * 0.55f;
            return !Physics.CapsuleCast(low, from + Vector3.up * 1.5f, 0.28f, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
        }

        private static void Doorways()
        {
            List<string> blocked = new List<string>();
            foreach (DoorSpec d in DoorPlan.All)
            {
                Vector3 through = Quaternion.Euler(0f, d.Yaw, 0f) * Vector3.forward * 0.75f;
                if (!Free(d.World - through, d.World + through))
                {
                    blocked.Add(d.building.kind + " " + d.index + (d.flat > 0 ? " (" + d.flat + ")" : string.Empty));
                }
            }
            SelfTests.Check(blocked.Count == 0, "doors: a person fits through every doorway" + (blocked.Count > 0 ? ", not: " + string.Join(", ", blocked) : string.Empty));
        }

        private static void Flats()
        {
            bool inside = true;
            string bad = string.Empty;
            foreach (int number in DoorPlan.FlatNumbers())
            {
                DoorSpec door = DoorPlan.Flat(number);
                bool has = FlatRooms.BedSpot(number, out Vector3 bed, out _);
                Vector3 way = Quaternion.Euler(0f, door.Yaw, 0f) * Vector3.forward;
                inside &= FlatRooms.At(door.World - way * 0.7f) == number && FlatRooms.At(door.World + way * 0.7f) == 0;
                if (!has || FlatRooms.At(bed) != number || !Network.SpawnRules.IsValid(bed) || !Free(bed, door.World - way * 0.6f + Vector3.up * 0.05f))
                {
                    bad += " " + number;
                }
            }
            SelfTests.Check(inside, "apartments: a point behind a door is in that apartment, a point before it is not");
            SelfTests.Check(bad.Length == 0, "apartments: the place beside the bed is free and there is a way to the door" + bad);
        }

        /// <summary>A person really walks: from the street up to the top storey, and into every public building.</summary>
        private static void Walk()
        {
            IslandBuilding flats = IslandData.Current.Find("flats");
            float mid = -flats.depth * 0.5f;
            float high = flats.floorHeight;
            float back = mid - 0.9f - 0.2f;
            List<Vector3> way = new List<Vector3> { new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -2f), new Vector3(-1.1f, 0f, back + 0.8f), new Vector3(-1.1f, high, back - 4.7f) };
            // Back along the landing to the next flight, which starts above the first.
            way.Add(new Vector3(1.1f, high, back - 4.7f));
            way.Add(new Vector3(1.1f, high, back + 0.9f));
            way.Add(new Vector3(-1.1f, high, back + 0.8f));
            way.Add(new Vector3(-1.1f, high * 2f, back - 4.7f));
            way.Add(new Vector3(1.1f, high * 2f, back - 4.7f));
            way.Add(new Vector3(1.1f, high * 2f, mid));
            way.Add(new Vector3(20f, high * 2f, mid));
            SelfTests.Check(Goes(flats, way, out string stuck), "apartments: somebody can walk from the street to the end of the top corridor" + stuck);
            SelfTests.Check(Goes(IslandData.Current.Find("cafe"), new List<Vector3> { new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -6.4f), new Vector3(0.4f, 0f, -6.4f), new Vector3(0.4f, 0f, -8.6f) }, out stuck),
                "cafe: from the street into the kitchen" + stuck);
            SelfTests.Check(Goes(IslandData.Current.Find("bank"), new List<Vector3> { new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, -4f), new Vector3(-3.5f, 0f, -4.8f) }, out stuck), "bank: from the street to the machines" + stuck);
            SelfTests.Check(Goes(IslandData.Current.Find("keys"), new List<Vector3> { new Vector3(-2.2f, 0f, 2f), new Vector3(-2.2f, 0f, -4.2f), new Vector3(2f, 0f, -4.2f) }, out stuck), "locksmith: from the street to the counter" + stuck);
            SelfTests.Check(Goes(IslandData.Current.Find("hall"), new List<Vector3> { new Vector3(0f, -0.5f, 4.4f), new Vector3(0f, 0f, -4.5f), new Vector3(3f, 0f, -4.5f), new Vector3(4.4f, 0f, -4.5f) }, out stuck),
                "town hall: from the square into the council room" + stuck);
            IslandBuilding hall = IslandData.Current.Find("hall");
            const float up = PublicRooms.BalconyY;
            SelfTests.Check(Goes(hall, new List<Vector3> { new Vector3(3f, 0f, -4.5f), new Vector3(4.3f, 0f, -4.5f), new Vector3(4.3f, 0f, -0.9f), new Vector3(9.6f, up, -0.9f), new Vector3(9.8f, up, -2.1f), new Vector3(14f, up, -2.1f) }, out stuck),
                "town hall: up the stairs and along the public balcony" + stuck);
            SelfTests.Check(Goes(hall, new List<Vector3> { new Vector3(4.3f, 0f, -4.7f), new Vector3(4.6f, 0f, -5.05f), new Vector3(9.4f, 0f, -5.05f), new Vector3(9.6f, 0f, -6.0f), new Vector3(12f, 0f, -6.1f), new Vector3(13.5f, 0.28f, -6.1f) }, out stuck),
                "town hall: down the aisle past the lectern to the speaker" + stuck);
            SelfTests.Check(PublicRooms.CouncilSeats == 20 && PublicRooms.InCouncilRoom(hall.World(new Vector3(13f, up + 1.6f, -2f))) && PublicRooms.InCouncilRoom(hall.World(new Vector3(6f, 1.6f, -5f)))
                && !PublicRooms.InCouncilRoom(hall.World(new Vector3(0f, 1.6f, -5f))) && !PublicRooms.InCouncilRoom(hall.World(new Vector3(8f, 1.6f, 3f))), "town hall: the chamber and its balcony are one room to hear in, the hall and the square are not");
            SelfTests.Check(Goes(IslandData.Current.Find("hall"), new List<Vector3> { new Vector3(0f, -0.5f, 4.4f), new Vector3(0f, 0f, -4.5f), new Vector3(-8f, 0f, -4.9f) }, out stuck), "town hall: from the square to the ID desk" + stuck);
        }

        private static bool Goes(IslandBuilding b, List<Vector3> way, out string stuck)
        {
            GameObject go = new GameObject("Walker");
            CharacterController body = go.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.slopeLimit = 50f;
            body.stepOffset = 0.3f;
            go.transform.position = b.World(way[0]) + Vector3.up * 0.2f;
            Physics.SyncTransforms();
            stuck = string.Empty;
            try
            {
                for (int i = 1; i < way.Count; i++)
                {
                    Vector3 goal = b.World(way[i]);
                    int steps = 0;
                    for (; steps < 900; steps++)
                    {
                        Vector3 to = goal - go.transform.position;
                        to.y = 0f;
                        if (to.magnitude < 0.12f)
                        {
                            break;
                        }
                        body.Move(to.normalized * 0.06f + Vector3.down * 0.08f);
                    }
                    if (steps == 900 || Mathf.Abs(go.transform.position.y - goal.y) > 0.45f)
                    {
                        stuck = ": stuck on the way to point " + i + " at " + b.Local(go.transform.position).ToString("F1");
                        return false;
                    }
                }
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
