using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>
    /// Makes the place that somebody points at fit: never through a wall, out of what stands next to it, and with snapping on exactly against walls and other
    /// things, with their edges in line. Used by the preview only: the server just checks the place that comes out.
    /// </summary>
    public static partial class HomeFloor
    {
        /// <summary>From so close a side jumps to a wall or to the side of something else.</summary>
        private const float Pull = 0.14f;

        /// <summary>Edges this far out of line come in line.</summary>
        private const float Level = 0.09f;

        /// <summary>Further than this, and half its own size, from where somebody points nothing is moved by itself.</summary>
        private const float MostShift = 0.55f;
        private const float GridStep = 0.05f;

        /// <summary>A wall this close turns furniture with its back to it, until somebody turns it by hand.</summary>
        private const float BackTo = 0.4f;

        private static readonly List<FloorBox> Around4 = new List<FloorBox>(4) { default, default, default, default };
        private static readonly List<FloorBox> InTheWay = new List<FloorBox>(96);

        /// <summary>What a thing needs to know about itself to find its place.</summary>
        private struct Thing
        {
            public float wide;
            public float deep;
            public float low;
            public float high;
            public bool flat;
            public bool onWall;
            public bool covers;

            /// <summary>The number of the piece or the fitting that is being moved.</summary>
            public long piece;
            public long fitting;
        }

        /// <summary>The same as <see cref="Aim(HomeSpot, IReadOnlyList{HomePiece}, FurnitureDesign, Vector3, Vector3, bool, long, ref int)"/>, made to fit.</summary>
        /// <param name="free">Nobody turned it by hand yet: its back goes to a wall that is close.</param>
        public static Vector3 Fit(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, Vector3 from, Vector3 along, bool snap, long self, bool free, ref int turn)
        {
            if (d.OnCeiling)
            {
                return Aim(spot, others, d, from, along, snap, self, ref turn);
            }
            Thing t = new Thing { wide = d.FootWide, deep = d.FootDeep, high = d.height, flat = d.Flat, onWall = d.OnWall, covers = d.Covers, piece = self };
            if (d.OnWall)
            {
                Vector3 wall = AimWall(spot, d, from, along, false, ref turn);
                wall.y = snap ? LevelWith(others, d, wall, turn, self) : wall.y;
                t.low = wall.y;
                t.high += wall.y;
                return Settle(spot, others, t, spot.inside, wall, turn, snap);
            }
            Reach(spot, from, along, out Vector3 at);
            if (d.Small)
            {
                float far = new Vector2(at.x - from.x, at.z - from.z).magnitude;
                float flat = new Vector2(along.x, along.z).magnitude;
                float reach = flat > 0.01f ? far / flat : Farthest;
                if (AimTop(spot, others, d, from, along, snap, self, turn, ref reach, out Vector3 top))
                {
                    return OnTop(spot, others, d, t, top, turn, snap, self);
                }
            }
            else if (free && !d.Flat)
            {
                turn = BackToWall(spot.inside, at, d.depth, turn);
            }
            return Settle(spot, others, t, spot.inside, at, turn, snap);
        }

        /// <summary>The same for a fitting of a shop.</summary>
        public static Vector3 Fit(HomeSpot spot, IReadOnlyList<HomePiece> others, FittingKind kind, Vector3 from, Vector3 along, bool snap, long self, bool free, ref int turn)
        {
            Vector2 size = ShopFloor.Size(kind);
            Bounds inside = ShopFloor.Inside(spot.building);
            Reach(spot, from, along, out Vector3 at);
            turn = free ? BackToWall(inside, at, size.y, turn) : turn;
            return Settle(spot, others, new Thing { wide = size.x, deep = size.y, high = WorkRooms.HeightOf(kind), fitting = self }, inside, at, turn, snap);
        }

        /// <summary>The place on the floor that somebody looks at, never behind a wall.</summary>
        private static void Reach(HomeSpot spot, Vector3 from, Vector3 along, out Vector3 at)
        {
            float reach = along.y < -0.05f ? Mathf.Min(Farthest, -from.y / along.y) : Farthest;
            float wall = WallAhead(spot, from, along, out _);
            reach = Mathf.Min(reach, Mathf.Max(0f, wall - 0.01f));
            at = new Vector3(from.x + along.x * reach, 0f, from.z + along.z * reach);
        }

        /// <summary>With its back to the nearest of the four walls when that is close.</summary>
        private static int BackToWall(Bounds room, Vector3 at, float deep, int turn)
        {
            float near = deep * 0.5f + BackTo;
            float right = room.max.x - at.x;
            float left = at.x - room.min.x;
            float front = room.max.z - at.z;
            float back = at.z - room.min.z;
            float least = Mathf.Min(Mathf.Min(right, left), Mathf.Min(front, back));
            return least > near ? turn : least == back ? 0 : least == left ? 90 : least == front ? 180 : 270;
        }

        /// <summary>The height of something else on a wall that is nearly the same: their middles, tops or undersides come in line.</summary>
        private static float LevelWith(IReadOnlyList<HomePiece> others, FurnitureDesign d, Vector3 at, int turn, long self)
        {
            float best = Level;
            float y = Steps(Mathf.Round(at.y / GridStep) * GridStep) * Step;
            for (int i = 0; i < others.Count; i++)
            {
                HomePiece o = others[i];
                FurnitureDesign od = FurnitureBook.Of(o.item);
                if (o.id == self || o.state != PieceState.Placed || !od.OnWall || o.turn != turn || (new Vector2(o.x - at.x, o.z - at.z)).sqrMagnitude > 9f)
                {
                    continue;
                }
                for (int s = 0; s < 3; s++)
                {
                    float there = o.y + (od.height - d.height) * 0.5f * s;
                    if (there >= 0f && Mathf.Abs(there - at.y) < best)
                    {
                        best = Mathf.Abs(there - at.y);
                        y = Steps(there) * Step;
                    }
                }
            }
            return y;
        }

        /// <summary>A small thing on a table or shelf: beside what stands there already, and never over the edge.</summary>
        private static Vector3 OnTop(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, Thing t, Vector3 top, int turn, bool snap, long self)
        {
            t.low = top.y;
            t.high += top.y;
            Vector3 place = Settle(spot, others, t, spot.inside, top, turn, false);
            return place == top || WhyNot(spot, others, d, place.x, place.y, place.z, turn, self) != null ? top : place;
        }

        // ---------------------------------------------------------------- the sums

        private static Vector3 Settle(HomeSpot spot, IReadOnlyList<HomePiece> others, in Thing t, Bounds room, Vector3 at, int turn, bool snap)
        {
            FloorBox box = new FloorBox(at.x, at.z, t.wide, t.onWall ? Mathf.Max(t.deep, LeastDeep) : t.deep, turn);
            Keep(ref box, room);
            Vector2 start = box.at;
            Gather(spot, others, t);
            if (snap)
            {
                if (!t.onWall)
                {
                    box.at = new Vector2(Mathf.Round(box.at.x / GridStep) * GridStep, Mathf.Round(box.at.y / GridStep) * GridStep);
                    Keep(ref box, room);
                    Around4[0] = new FloorBox(room.max.x + 5f, room.center.z, 10f, 200f, 0f);
                    Around4[1] = new FloorBox(room.min.x - 5f, room.center.z, 10f, 200f, 0f);
                    Around4[2] = new FloorBox(room.center.x, room.max.z + 5f, 200f, 10f, 0f);
                    Around4[3] = new FloorBox(room.center.x, room.min.z - 5f, 200f, 10f, 0f);
                }
                int last = t.onWall ? 1 : 2;
                bool touchX = Touch(ref box, 0, !t.onWall);
                bool touchZ = last > 1 && Touch(ref box, 1, true);
                if (!touchX)
                {
                    InLine(ref box, 0);
                }
                if (last > 1 && !touchZ)
                {
                    InLine(ref box, 1);
                }
                Keep(ref box, room);
            }
            for (int round = 0; round < 8; round++)
            {
                bool moved = false;
                for (int i = 0; i < InTheWay.Count; i++)
                {
                    if (!box.Cuts(InTheWay[i]))
                    {
                        continue;
                    }
                    Vector2 way = box.Out(InTheWay[i]);
                    if (t.onWall)
                    {
                        // Only along the wall.
                        Vector2 across = box.Way(0);
                        float side = Vector2.Dot(box.at - InTheWay[i].at, across);
                        box.Square(InTheWay[i], out Vector2 half);
                        way = across * ((side < 0f ? -1f : 1f) * (box.half.x + half.x - Mathf.Abs(side)));
                    }
                    box.at += way;
                    moved = true;
                }
                Keep(ref box, room);
                if (!moved)
                {
                    break;
                }
            }
            if ((box.at - start).magnitude > MostShift + Mathf.Max(box.half.x, box.half.y))
            {
                box.at = start;
            }
            return new Vector3(Steps(box.at.x) * Step, at.y, Steps(box.at.y) * Step);
        }

        /// <summary>Within the walls.</summary>
        private static void Keep(ref FloorBox box, Bounds room)
        {
            float x = box.ReachX;
            float z = box.ReachZ;
            if (room.size.x >= 2f * x)
            {
                box.at.x = Mathf.Clamp(box.at.x, Mathf.Ceil((room.min.x + x) * 100f - 0.4f) * 0.01f, Mathf.Floor((room.max.x - x) * 100f + 0.4f) * 0.01f);
            }
            if (room.size.z >= 2f * z)
            {
                box.at.y = Mathf.Clamp(box.at.y, Mathf.Ceil((room.min.z + z) * 100f - 0.4f) * 0.01f, Mathf.Floor((room.max.z - z) * 100f + 0.4f) * 0.01f);
            }
        }

        /// <summary>The nearest side that faces it along one of its ways: against it. True when there was one.</summary>
        private static bool Touch(ref FloorBox box, int axis, bool walls)
        {
            float best = Pull;
            float move = 0f;
            bool found = false;
            for (int i = 0; i < InTheWay.Count + (walls ? 4 : 0); i++)
            {
                FloorBox o = i < InTheWay.Count ? InTheWay[i] : Around4[i - InTheWay.Count];
                if (!box.Square(o, out Vector2 half))
                {
                    continue;
                }
                Vector2 c = box.To(o.at);
                float beside = Mathf.Abs(c[1 - axis]) - box.half[1 - axis] - half[1 - axis];
                float gap = Mathf.Abs(c[axis]) - box.half[axis] - half[axis];
                if (beside < -0.03f && Mathf.Abs(gap) < best)
                {
                    best = Mathf.Abs(gap);
                    move = Mathf.Sign(c[axis]) * gap;
                    found = true;
                }
            }
            box.at += box.Way(axis) * move;
            return found;
        }

        /// <summary>Something stands right beside it: their edges or their middles in one line.</summary>
        private static void InLine(ref FloorBox box, int axis)
        {
            float best = Level;
            float move = 0f;
            for (int i = 0; i < InTheWay.Count; i++)
            {
                FloorBox o = InTheWay[i];
                if (!box.Square(o, out Vector2 half))
                {
                    continue;
                }
                Vector2 c = box.To(o.at);
                float beside = Mathf.Abs(c[1 - axis]) - box.half[1 - axis] - half[1 - axis];
                for (int s = -1; s <= 1 && beside < 0.4f && beside > -0.03f; s++)
                {
                    float off = c[axis] + s * (half[axis] - box.half[axis]);
                    if (Mathf.Abs(off) < best)
                    {
                        best = Mathf.Abs(off);
                        move = off;
                    }
                }
            }
            box.at += box.Way(axis) * move;
        }

        /// <summary>Everything that the thing may not stand in, at the height where it is.</summary>
        private static void Gather(HomeSpot spot, IReadOnlyList<HomePiece> others, in Thing t)
        {
            InTheWay.Clear();
            Shell shell = ShellOf(spot);
            for (int i = 0; t.fitting == 0 && i < shell.boxes.Count; i++)
            {
                // What hangs on a wall has that wall behind it, and only cares for what sticks out of it.
                if (shell.heights[i].x < t.high - 0.01f && shell.heights[i].y > t.low + 0.011f && !(t.onWall && shell.heights[i].y > 1.8f))
                {
                    InTheWay.Add(shell.boxes[i]);
                }
            }
            for (int i = 0; t.onWall && i < shell.openings.Count && t.low < 2.1f; i++)
            {
                InTheWay.Add(shell.openings[i]);
            }
            for (int i = 0; t.onWall && !t.covers && i < shell.windows.Count; i++)
            {
                if (shell.windowHeights[i].x < t.high - 0.02f && shell.windowHeights[i].y > t.low + 0.02f)
                {
                    InTheWay.Add(shell.windows[i]);
                }
            }
            for (int i = 0; !t.flat && i < FittingsIn(spot); i++)
            {
                Fitting f = spot.fittings[i];
                if (f.placed && f.id != t.fitting && ShopFloor.Stands(f.kind) && t.low < WorkRooms.HeightOf(f.kind) - 0.011f)
                {
                    InTheWay.Add(Foot(f));
                }
            }
            for (int i = 0; !t.flat && spot.crates != null && i < spot.crates.Count; i++)
            {
                if (spot.crates[i].low < t.high - 0.01f && spot.crates[i].high > t.low + 0.011f)
                {
                    InTheWay.Add(spot.crates[i].box);
                }
            }
            HomePiece own = null;
            for (int i = 0; t.piece > 0 && i < others.Count; i++)
            {
                own = others[i].id == t.piece ? others[i] : own;
            }
            for (int i = 0; i < others.Count; i++)
            {
                HomePiece o = others[i];
                FurnitureDesign od = FurnitureBook.Of(o.item);
                if (o.state == PieceState.Placed && o.id != t.piece && od.Flat == t.flat && o.y < t.high - 0.01f && o.y + od.height > t.low + 0.01f && !(own != null && StandsOn(o, own)) && !(t.fitting != 0 && od.Small && o.y > 0.005f))
                {
                    InTheWay.Add(Around(od, o.x, o.z, o.turn));
                }
            }
        }
    }
}
