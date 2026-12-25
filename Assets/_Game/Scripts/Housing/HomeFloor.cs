using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>A rectangle on the floor that can be turned, in the space of a building.</summary>
    public struct FloorBox
    {
        public Vector2 at;
        public Vector2 half;
        public float turn;

        public FloorBox(float x, float z, float width, float depth, float turn)
        {
            at = new Vector2(x, z);
            half = new Vector2(width * 0.5f, depth * 0.5f);
            this.turn = turn;
        }

        /// <summary>The way of its width; the depth is square to it. Like Quaternion.Euler(0, turn, 0).</summary>
        private Vector2 Across
        {
            get
            {
                float a = turn * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
            }
        }

        private float Reach(Vector2 way)
        {
            Vector2 x = Across;
            Vector2 z = new Vector2(-x.y, x.x);
            return half.x * Mathf.Abs(Vector2.Dot(x, way)) + half.y * Mathf.Abs(Vector2.Dot(z, way));
        }

        private bool Apart(FloorBox o, Vector2 way)
        {
            return Mathf.Abs(Vector2.Dot(o.at - at, way)) >= Reach(way) + o.Reach(way) - 0.015f;
        }

        public bool Cuts(FloorBox o)
        {
            Vector2 a = Across;
            Vector2 b = o.Across;
            return !Apart(o, a) && !Apart(o, new Vector2(-a.y, a.x)) && !Apart(o, b) && !Apart(o, new Vector2(-b.y, b.x));
        }

        public bool Within(Bounds room)
        {
            float x = Reach(Vector2.right);
            float z = Reach(Vector2.up);
            return at.x - x >= room.min.x - 0.005f && at.x + x <= room.max.x + 0.005f && at.y - z >= room.min.z - 0.005f && at.y + z <= room.max.z + 0.005f;
        }
    }

    /// <summary>
    /// Where furniture may stand in a home. The same sums on the server and on every client, so the ghost shows what the server will say. Places are in
    /// steps of 5 centimetres and turns in steps of 15 degrees.
    /// </summary>
    public static class HomeFloor
    {
        public const float Step = 0.05f;
        public const int TurnStep = 15;

        /// <summary>With snapping on.</summary>
        public const float SnapStep = 0.25f;
        public const int SnapTurn = 45;

        private const float FrontDoorDeep = 1.2f;
        private const float DoorDeep = 0.45f;
        private const float Person = 0.32f;

        /// <summary>What belongs to the house itself: walls, the kitchen, the stairs.</summary>
        private sealed class Shell
        {
            public readonly List<FloorBox> boxes = new List<FloorBox>();
            public readonly List<Vector2> heights = new List<Vector2>();
            public readonly List<FloorBox> doors = new List<FloorBox>();
            public readonly List<Vector3> lamps = new List<Vector3>();
        }

        private static readonly Dictionary<int, Shell> Shells = new Dictionary<int, Shell>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Shells.Clear();
        }

        private static Shell ShellOf(HomeSpot spot)
        {
            if (Shells.TryGetValue(spot.number, out Shell shell))
            {
                return shell;
            }
            shell = new Shell();
            IslandBuilding b = spot.building;
            List<InteriorPart> parts = new List<InteriorPart>(InteriorPlans.Parts);
            CityMesh mesh = InteriorPlans.Build(parts.Find(p => p.building == b), new List<DeskSpec>(), true);
            Bounds inside = spot.inside;
            inside.Expand(0.4f);
            for (int i = 0; i < mesh.solids.Count; i++)
            {
                SolidBox s = mesh.solids[i];
                Vector3 at = b.Local(s.centre);
                float low = at.y - s.size.y * 0.5f;
                float high = at.y + s.size.y * 0.5f;
                if (high > 0.08f && inside.SqrDistance(new Vector3(at.x, inside.center.y, at.z)) < 9f)
                {
                    shell.boxes.Add(new FloorBox(at.x, at.z, s.size.x, s.size.z, s.yaw - b.yaw));
                    shell.heights.Add(new Vector2(low, high));
                }
            }
            for (int i = 0; i < mesh.lamps.Count; i++)
            {
                Vector3 lamp = b.Local(mesh.lamps[i]);
                if (spot.inside.SqrDistance(lamp) < 1f)
                {
                    shell.lamps.Add(lamp);
                }
            }
            IReadOnlyList<DoorSpec> all = DoorPlan.All;
            DoorSpec front = DoorPlan.Flat(spot.number);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].building == b)
                {
                    shell.doors.Add(new FloorBox(all[i].local.x, all[i].local.z, all[i].width + 0.1f, 2f * (all[i] == front ? FrontDoorDeep : DoorDeep), all[i].turn));
                }
            }
            // While nobody lives there the furniture of the model home is in the way: that answer is not kept.
            if (HomeLooks.Of(spot.number).lived)
            {
                Shells[spot.number] = shell;
            }
            return shell;
        }

        public static IReadOnlyList<Vector3> LampsOf(HomeSpot spot)
        {
            return ShellOf(spot).lamps;
        }

        public static float Round(float v, bool snap)
        {
            float step = snap ? SnapStep : Step;
            return Steps(Mathf.Round(v / step) * step) * Step;
        }

        public static short Steps(float metres)
        {
            return (short)Mathf.RoundToInt(metres / Step);
        }

        public static FloorBox Foot(FurnitureDesign d, float x, float z, int turn)
        {
            return new FloorBox(x, z, d.width, d.depth, turn);
        }

        /// <summary>Null when a piece may stand there, else why not. The one with the number <paramref name="self"/> is left out.</summary>
        public static string WhyNot(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, float x, float z, int turn, long self)
        {
            if (spot == null || d == null || !(Mathf.Abs(x) < 100f) || !(Mathf.Abs(z) < 100f) || turn < 0 || turn >= 360 || turn % TurnStep != 0)
            {
                return "That is not a place on the floor.";
            }
            FloorBox foot = Foot(d, x, z, turn);
            if (!foot.Within(spot.inside))
            {
                return "It must stand inside your home.";
            }
            Shell shell = ShellOf(spot);
            for (int i = 0; i < shell.doors.Count; i++)
            {
                if (foot.Cuts(shell.doors[i]))
                {
                    return "Keep the doors free.";
                }
            }
            for (int i = 0; i < shell.boxes.Count; i++)
            {
                if (shell.heights[i].x < d.height && foot.Cuts(shell.boxes[i]))
                {
                    return "The house is in the way there.";
                }
            }
            for (int i = 0; i < others.Count; i++)
            {
                HomePiece o = others[i];
                if (o.state == PieceState.Placed && o.id != self && foot.Cuts(Foot(FurnitureBook.Of(o.item), o.x, o.z, o.turn)))
                {
                    return "Something else is in the way.";
                }
            }
            return null;
        }

        /// <summary>Somebody can stand there without being in a wall or in furniture.</summary>
        public static bool Free(HomeSpot spot, IReadOnlyList<HomePiece> pieces, float x, float z)
        {
            FloorBox body = new FloorBox(x, z, Person * 2f, Person * 2f, 0f);
            if (!body.Within(spot.inside))
            {
                return false;
            }
            Shell shell = ShellOf(spot);
            for (int i = 0; i < shell.boxes.Count; i++)
            {
                if (shell.heights[i].x < 1.8f && body.Cuts(shell.boxes[i]))
                {
                    return false;
                }
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].state == PieceState.Placed && body.Cuts(Foot(FurnitureBook.Of(pieces[i].item), pieces[i].x, pieces[i].z, pieces[i].turn)))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>A place of a home for a piece, looked for from its middle. For the tests and the test clients.</summary>
        public static bool Find(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, int turn, out float x, out float z)
        {
            float best = float.MaxValue;
            x = z = 0f;
            Vector3 middle = spot.inside.center;
            for (float a = spot.inside.min.x; a <= spot.inside.max.x; a += SnapStep)
            {
                for (float c = spot.inside.min.z; c <= spot.inside.max.z; c += SnapStep)
                {
                    float far = (a - middle.x) * (a - middle.x) + (c - middle.z) * (c - middle.z);
                    if (far < best && WhyNot(spot, others, d, Round(a, true), Round(c, true), turn, 0) == null)
                    {
                        best = far;
                        x = Round(a, true);
                        z = Round(c, true);
                    }
                }
            }
            return best < float.MaxValue;
        }
    }
}
