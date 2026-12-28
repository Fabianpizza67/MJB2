using CityGame.Core.EditorTools;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>People on the road step aside for the horn of a player: one who walks, and a group that stands and talks.</summary>
    public static class SelfTestsTownHorn
    {
        private const float HalfWidth = 0.9f;

        public static void Run()
        {
            using (TownRig t = TownRig.Make())
            {
                if (t == null)
                {
                    return;
                }
                t.rig.Join(LifeRig.Ann);
                t.Town.Rules.people_percent = 0;
                t.Town.Rules.traffic_percent = 0;
                t.Town.Rules.police_percent = 0;
                t.Town.LookForPlayers = list => { };
                t.Town.Prepare();
                Vector3 road = OnRoad(t.Town, out float yaw);
                Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                t.Town.LookForPlayers = list => list.Add(TownRig.Eye(LifeRig.Ann, road - way * 9f, yaw, 16f / 9f));
                bool honks = false;
                t.Town.LookForMovers = list => list.Add(new TownMover
                {
                    at = road - way * 9f, velocity = Vector3.zero, speed = 0f, yaw = yaw, halfWidth = HalfWidth, halfLength = 2.2f, driver = LifeRig.Ann, honks = honks
                });
                TownAgent a = t.Town.PutAt(TownKind.Person, road);
                TownAgent b = t.Town.PutAt(TownKind.Person, road + way * 1.2f);
                SelfTests.Check(a != null && b != null, "horn: two people stand on the road");
                if (a == null || b == null)
                {
                    return;
                }
                TownGroup group = new TownGroup { middle = road + way * 0.6f, until = t.clock + 600d };
                Talk(a, group, road);
                Talk(b, group, road + way * 1.2f);
                Pass(t, 2f);
                SelfTests.Check(Aside(a, road, way) < HalfWidth && Aside(b, road, way) < HalfWidth, "horn: without a horn they go on talking on the road");
                honks = true;
                Pass(t, 0.3f);
                honks = false;
                Pass(t, 5f);
                float least = Mathf.Min(Aside(a, road, way), Aside(b, road, way));
                SelfTests.Check(least > HalfWidth + 0.4f, "horn: both are out of the way (" + least.ToString("0.0") + " m from the middle of the car)");
                SelfTests.Check(a.walk.state == WalkState.Chat && b.walk.state == WalkState.Chat && (a.now.at - b.now.at).magnitude < 3f, "horn: and they go on talking there");
            }
        }

        /// <summary>A straight piece of road, away from the crossings.</summary>
        private static Vector3 OnRoad(TownWorld town, out float yaw)
        {
            TownRoads roads = town.Roads;
            foreach (int lane in roads.all)
            {
                DrivePiece piece = roads.lanes[lane];
                Vector2 p = piece.At(piece.length * 0.5f);
                Vector2 way = (piece.At(piece.length * 0.5f + 1f) - p).normalized;
                if (piece.length > 60f && TownWalks.Stands(p, false, out Vector3 spot))
                {
                    yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                    return spot;
                }
            }
            yaw = 0f;
            return Vector3.zero;
        }

        private static void Talk(TownAgent a, TownGroup group, Vector3 spot)
        {
            a.now.at = spot;
            a.walk.floor = spot.y;
            a.walk.group = group;
            a.walk.spot = spot;
            a.walk.state = WalkState.Chat;
            a.walk.crossing = false;
            group.members.Add(a);
        }

        private static float Aside(TownAgent a, Vector3 road, Vector3 way)
        {
            Vector3 to = a.now.at - road;
            return Mathf.Abs(to.x * way.z - to.z * way.x);
        }

        private static void Pass(TownRig t, float seconds)
        {
            for (float s = 0f; s < seconds; s += TownRig.Step)
            {
                t.clock += TownRig.Step;
                t.Town.Frame(TownRig.Step);
            }
        }
    }
}
