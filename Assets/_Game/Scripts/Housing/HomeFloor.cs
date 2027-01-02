using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>
    /// Where furniture may stand or hang in a home. The same sums on the server and on every client, so the ghost shows what the server will say. Places are
    /// in whole centimetres and turns in steps of 5 degrees. HomeFloor.Aim.cs: where somebody points at.
    /// </summary>
    public static partial class HomeFloor
    {
        public const float Step = 0.01f;
        public const int TurnStep = 5;

        /// <summary>With snapping on.</summary>
        public const float SnapStep = 0.25f;
        public const int SnapTurn = 45;

        private const float FrontDoorDeep = 1.2f;
        private const float DoorDeep = 0.45f;
        private const float Person = 0.32f;
        private const float LeastDeep = 0.04f;

        /// <summary>People walk under what hangs higher than this.</summary>
        private const float OverHead = 1.95f;

        /// <summary>What belongs to the house itself: walls, the kitchen, the stairs.</summary>
        private sealed class Shell
        {
            public readonly List<FloorBox> boxes = new List<FloorBox>();
            public readonly List<Vector2> heights = new List<Vector2>();
            public readonly List<FloorBox> doors = new List<FloorBox>();

            /// <summary>Only the doors themselves, for what hangs on a wall.</summary>
            public readonly List<FloorBox> openings = new List<FloorBox>();
            public readonly List<FloorBox> windows = new List<FloorBox>();
            public readonly List<Vector2> windowHeights = new List<Vector2>();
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
            for (int i = 0; i < mesh.roomWindows.Count; i++)
            {
                SolidBox s = mesh.roomWindows[i];
                Vector3 at = b.Local(s.centre);
                shell.windows.Add(new FloorBox(at.x, at.z, s.size.x, s.size.z, s.yaw - b.yaw));
                shell.windowHeights.Add(new Vector2(at.y - s.size.y * 0.5f, at.y + s.size.y * 0.5f));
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
                    bool wide = all[i] == front || spot.type == HomeType.Work && all[i].kind == DoorKind.Entrance;
                    shell.doors.Add(new FloorBox(all[i].local.x, all[i].local.z, all[i].width + 0.1f, 2f * (wide ? FrontDoorDeep : DoorDeep), all[i].turn));
                    shell.openings.Add(new FloorBox(all[i].local.x, all[i].local.z, all[i].width + 0.1f, 0.3f, all[i].turn));
                }
            }
            // While nobody lives or works there the furniture of the town is in the way: that answer is not kept.
            if (spot.type == HomeType.Work ? RentedRooms.Has(b) : HomeLooks.Of(spot.number).lived)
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

        /// <summary>A place and a turn as the two numbers of a request, and back.</summary>
        public static void Pack(float x, float y, float z, int turn, out int b, out int c)
        {
            b = Steps(x) & 0xFFFF | Steps(y) << 16;
            c = Steps(z) * 128 + turn / TurnStep;
        }

        public static void Unpack(int b, int c, out float x, out float y, out float z, out int turn)
        {
            x = (short)(b & 0xFFFF) * Step;
            y = (b >> 16) * Step;
            z = (c >> 7) * Step;
            turn = (c & 127) * TurnStep;
        }

        public static FloorBox Foot(FurnitureDesign d, float x, float z, int turn)
        {
            return new FloorBox(x, z, d.FootWide, d.FootDeep, turn);
        }

        /// <summary>The same for what is in the way of what. A poster is thinner than what counts as touching, so on a wall everything takes a few centimetres.</summary>
        private static FloorBox Around(FurnitureDesign d, float x, float z, int turn)
        {
            return new FloorBox(x, z, d.FootWide, d.OnWall ? Mathf.Max(d.FootDeep, LeastDeep) : d.FootDeep, turn);
        }

        private static FloorBox Foot(HomePiece p, FurnitureDesign d)
        {
            return Foot(d, p.x, p.z, p.turn);
        }

        /// <summary>For something on the floor.</summary>
        public static string WhyNot(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, float x, float z, int turn, long self)
        {
            return WhyNot(spot, others, d, x, 0f, z, turn, self);
        }

        /// <summary>Null when a piece may stand, hang or lie there, else why not. The one with the number <paramref name="self"/> is left out, with what stands on it.</summary>
        public static string WhyNot(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, float x, float y, float z, int turn, long self)
        {
            if (spot == null || d == null || !(Mathf.Abs(x) < 100f) || !(Mathf.Abs(z) < 100f) || !(y >= 0f && y < 20f) || turn < 0 || turn >= 360 || turn % TurnStep != 0)
            {
                return "That is not a place on the floor.";
            }
            FloorBox foot = Foot(d, x, z, turn);
            if (!foot.Within(spot.inside))
            {
                return "It must stay inside.";
            }
            // What is only wide high up still has to fit between the walls.
            FloorBox wide = d.foot > 0f ? new FloorBox(x, z, d.width, d.depth, turn) : foot;
            if (!wide.Within(spot.inside))
            {
                return "There is no room for it above there.";
            }
            float ceiling = spot.inside.max.y;
            float high = y + d.height;
            Shell shell = ShellOf(spot);
            if (high > ceiling + 0.02f)
            {
                return "It is too high for this room.";
            }
            if (d.OnWall && !Held(spot, shell, d, x, y, z, turn))
            {
                return "It needs a wall behind it.";
            }
            if (d.OnCeiling && high < ceiling - 0.03f)
            {
                return "It hangs from the ceiling.";
            }
            HomePiece own = null;
            for (int i = 0; self != 0 && i < others.Count; i++)
            {
                own = others[i].id == self && others[i].state == PieceState.Placed ? others[i] : own;
            }
            bool carried = d.OnWall || d.OnCeiling || y < 0.005f;
            FloorBox around = Around(d, x, z, turn);
            List<FloorBox> doors = d.OnWall ? shell.openings : shell.doors;
            for (int i = 0; !d.Flat && y < 2.1f && i < doors.Count; i++)
            {
                if (around.Cuts(doors[i]))
                {
                    return "Keep the doors free.";
                }
            }
            for (int i = 0; d.OnWall && !d.Covers && i < shell.windows.Count; i++)
            {
                if (shell.windowHeights[i].x < high - 0.02f && shell.windowHeights[i].y > y + 0.02f && around.Cuts(shell.windows[i]))
                {
                    return "It would hang in front of the window.";
                }
            }
            for (int i = 0; i < shell.boxes.Count; i++)
            {
                Vector2 tall = shell.heights[i];
                carried |= d.Small && IsCounter(tall) && Mathf.Abs(tall.y - y) < 0.011f && foot.On(shell.boxes[i], 0.03f);
                if (tall.x < high - 0.01f && tall.y > y + 0.011f && (foot.Cuts(shell.boxes[i]) || d.foot > 0f && tall.y > high - 0.5f && wide.Cuts(shell.boxes[i])))
                {
                    return "The house is in the way there.";
                }
            }
            if (InFitting(spot, d, foot, y, high, ref carried))
            {
                return "A fitting of the shop is in the way.";
            }
            for (int i = 0; i < others.Count; i++)
            {
                HomePiece o = others[i];
                if (o.state != PieceState.Placed || o.id == self || own != null && StandsOn(o, own))
                {
                    continue;
                }
                FurnitureDesign od = FurnitureBook.Of(o.item);
                if (StandsOn(d, x, y, z, turn, o))
                {
                    carried = true;
                    continue;
                }
                if (d.Flat == od.Flat && o.y < high - 0.01f && o.y + od.height > y + 0.01f && around.Cuts(Around(od, o.x, o.z, o.turn)))
                {
                    return d.Flat ? "There is a rug already." : "Something else is in the way.";
                }
            }
            if (!d.Flat && InCrate(spot, around, y, high))
            {
                return "A crate is in the way.";
            }
            return carried ? null : "It needs something to stand on.";
        }

        /// <summary>A worktop of the house: small things stand on it.</summary>
        private static bool IsCounter(Vector2 tall)
        {
            return tall.y > 0.3f && tall.y < 1.4f;
        }

        /// <summary>There is a wall behind all of it.</summary>
        private static bool Held(HomeSpot spot, Shell shell, FurnitureDesign d, float x, float y, float z, int turn)
        {
            float a = turn * Mathf.Deg2Rad;
            Vector2 ahead = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            Vector2 across = new Vector2(ahead.y, -ahead.x);
            // At the sides and in the middle, low and high: not half in front of a doorway.
            float edge = Mathf.Min(0.04f, d.height * 0.5f);
            for (int n = 0; n < 9; n++)
            {
                int s = n % 3 - 1;
                float middle = Mathf.Lerp(y + edge, y + d.height - edge, n / 3 * 0.5f);
                Vector2 p = new Vector2(x, z) - ahead * (d.depth * 0.5f + 0.03f) + across * s * Mathf.Max(0f, d.width * 0.5f - 0.04f);
                bool wall = p.x < spot.inside.min.x || p.x > spot.inside.max.x || p.y < spot.inside.min.z || p.y > spot.inside.max.z;
                for (int i = 0; !wall && i < shell.boxes.Count; i++)
                {
                    wall = shell.heights[i].y > 1.8f && shell.heights[i].x <= middle && shell.heights[i].y >= middle && shell.boxes[i].Holds(p);
                }
                if (!wall)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- on tables and shelves

        /// <summary>The heights above its foot on which small things can stand: its shelves and its top.</summary>
        public static int LevelsOf(FurnitureDesign d)
        {
            return d.levels.Length > 0 ? d.levels.Length : d.top > 0f ? 1 : 0;
        }

        public static float LevelOf(FurnitureDesign d, int level)
        {
            return d.levels.Length > 0 ? d.levels[level] : d.top;
        }

        /// <summary>This piece stands on that one.</summary>
        public static bool StandsOn(HomePiece p, HomePiece host)
        {
            return p.state == PieceState.Placed && host.state == PieceState.Placed && StandsOn(FurnitureBook.Of(p.item), p.x, p.y, p.z, p.turn, host);
        }

        private static bool StandsOn(FurnitureDesign d, float x, float y, float z, int turn, HomePiece host)
        {
            FurnitureDesign hd = FurnitureBook.Of(host.item);
            int levels = d.Small ? LevelsOf(hd) : 0;
            for (int i = 0; i < levels; i++)
            {
                if (Mathf.Abs(host.y + LevelOf(hd, i) - y) < 0.011f)
                {
                    return (i + 1 == levels || LevelOf(hd, i + 1) - LevelOf(hd, i) >= d.height - 0.005f) && Foot(d, x, z, turn).On(Foot(host, hd), 0.03f);
                }
            }
            return false;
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
            for (int i = 0; i < FittingsIn(spot); i++)
            {
                if (spot.fittings[i].placed && ShopFloor.Stands(spot.fittings[i].kind) && body.Cuts(Foot(spot.fittings[i])))
                {
                    return false;
                }
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                FurnitureDesign d = FurnitureBook.Of(pieces[i].item);
                if (pieces[i].state == PieceState.Placed && !d.Flat && pieces[i].y < OverHead && body.Cuts(Foot(pieces[i], d)))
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
