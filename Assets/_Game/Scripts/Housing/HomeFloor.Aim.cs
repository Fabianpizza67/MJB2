using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>The place somebody points at with a piece: on the floor, on a wall, under the ceiling, or on a table or shelf.</summary>
    public static partial class HomeFloor
    {
        private const float Farthest = 5f;

        /// <param name="from">The eye, in the space of the building.</param>
        /// <param name="along">The way it looks, in the same space, one long.</param>
        /// <param name="self">The piece that is being moved: nothing is put on it.</param>
        /// <param name="turn">How it is turned. On a wall it always looks away from that wall.</param>
        public static Vector3 Aim(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, Vector3 from, Vector3 along, bool snap, long self, ref int turn)
        {
            if (d.OnWall)
            {
                return AimWall(spot, d, from, along, snap, ref turn);
            }
            if (d.OnCeiling)
            {
                float top = spot.inside.max.y;
                float up = along.y > 0.05f ? Mathf.Min(Farthest, (top - from.y) / along.y) : Farthest;
                // From a little lower, so that it does not go up to where the piece would be out of sight.
                return new Vector3(Round(from.x + along.x * up, snap), Steps(top - d.height) * Step, Round(from.z + along.z * up, snap));
            }
            float reach = along.y < -0.05f ? Mathf.Min(Farthest, -from.y / along.y) : Farthest;
            if (d.Small && AimTop(spot, others, d, from, along, snap, self, turn, ref reach, out Vector3 place))
            {
                return place;
            }
            return new Vector3(Round(from.x + along.x * reach, snap), 0f, Round(from.z + along.z * reach, snap));
        }

        private static Vector3 AimWall(HomeSpot spot, FurnitureDesign d, Vector3 from, Vector3 along, bool snap, ref int turn)
        {
            Vector2 eye = new Vector2(from.x, from.z);
            Vector2 way = new Vector2(along.x, along.z);
            Bounds room = spot.inside;
            float best = Mathf.Min(WallAhead(spot, from, along, out Vector2 side), 30f);
            Vector2 across = new Vector2(side.y, -side.x);
            Vector2 hit = eye + way * best;
            float shift = Vector2.Dot(hit, across);
            hit += across * (Round(shift, snap) - shift);
            Vector2 middle = hit + side * d.depth * 0.5f;
            float low = from.y + along.y * best - d.height * 0.5f;
            low = snap ? Mathf.Round(low * 10f) * 0.1f : low;
            low = Mathf.Clamp(low, 0f, Mathf.Max(0f, room.max.y - d.height));
            turn = (Mathf.RoundToInt(Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg / TurnStep) * TurnStep + 360) % 360;
            return new Vector3(Steps(middle.x) * Step, Steps(low) * Step, Steps(middle.y) * Step);
        }

        /// <summary>How far away the nearest wall in sight is, and the way it looks. Very far when somebody looks straight down.</summary>
        private static float WallAhead(HomeSpot spot, Vector3 from, Vector3 along, out Vector2 side)
        {
            Vector2 eye = new Vector2(from.x, from.z);
            Vector2 way = new Vector2(along.x, along.z);
            Bounds room = spot.inside;
            float best = float.MaxValue;
            side = Vector2.up;
            // The walls around the home, from the inside.
            if (Mathf.Abs(way.x) > 0.001f)
            {
                float far = ((way.x > 0f ? room.max.x : room.min.x) - eye.x) / way.x;
                best = far;
                side = new Vector2(-Mathf.Sign(way.x), 0f);
            }
            if (Mathf.Abs(way.y) > 0.001f)
            {
                float far = ((way.y > 0f ? room.max.z : room.min.z) - eye.y) / way.y;
                if (far < best)
                {
                    best = far;
                    side = new Vector2(0f, -Mathf.Sign(way.y));
                }
            }
            Shell shell = ShellOf(spot);
            for (int i = 0; i < shell.boxes.Count; i++)
            {
                if (shell.heights[i].y > 1.8f && shell.boxes[i].Hit(eye, way, out float far, out Vector2 face) && far < best)
                {
                    float y = from.y + along.y * far;
                    if (y >= shell.heights[i].x && y <= shell.heights[i].y)
                    {
                        best = far;
                        side = face;
                    }
                }
            }
            return best;
        }

        /// <summary>The nearest top or shelf on the line of sight.</summary>
        private static bool AimTop(HomeSpot spot, IReadOnlyList<HomePiece> others, FurnitureDesign d, Vector3 from, Vector3 along, bool snap, long self, int turn, ref float reach, out Vector3 place)
        {
            bool found = false;
            place = default;
            for (int i = 0; i < others.Count; i++)
            {
                HomePiece o = others[i];
                if (o.state != PieceState.Placed || o.id == self)
                {
                    continue;
                }
                FurnitureDesign od = FurnitureBook.Of(o.item);
                int levels = LevelsOf(od);
                if (levels == 0)
                {
                    continue;
                }
                FloorBox top = Foot(o, od);
                int level = levels - 1;
                // From above on its highest top, else between the shelves.
                if (!Above(top, from, along, o.y + LevelOf(od, level), reach, out float far, out Vector2 point))
                {
                    if (levels == 1 || !top.Hit(new Vector2(from.x, from.z), new Vector2(along.x, along.z), out far, out _) || far >= reach)
                    {
                        continue;
                    }
                    float y = from.y + along.y * far - o.y;
                    while (level > 0 && LevelOf(od, level) > y + 0.04f)
                    {
                        level--;
                    }
                    if (y < LevelOf(od, 0) - 0.15f)
                    {
                        continue;
                    }
                    point = new Vector2(from.x + along.x * far, from.z + along.z * far);
                }
                reach = far;
                found = true;
                place = Put(top, point, d, turn, o.y + LevelOf(od, level), snap);
            }
            Shell shell = ShellOf(spot);
            for (int i = 0; i < shell.boxes.Count; i++)
            {
                if (IsCounter(shell.heights[i]) && Above(shell.boxes[i], from, along, shell.heights[i].y, reach, out float far, out Vector2 point))
                {
                    reach = far;
                    found = true;
                    place = Put(shell.boxes[i], point, d, turn, shell.heights[i].y, snap);
                }
            }
            for (int i = 0; i < FittingsIn(spot); i++)
            {
                Fitting f = spot.fittings[i];
                float high = f.placed && ShopFloor.Stands(f.kind) ? WorkRooms.TopOf(f.kind) : 0f;
                if (high > 0f && Above(Foot(f), from, along, high, reach, out float far, out Vector2 point))
                {
                    reach = far;
                    found = true;
                    place = Put(Foot(f), point, d, turn, high, snap);
                }
            }
            return found;
        }

        private static bool Above(FloorBox top, Vector3 from, Vector3 along, float y, float reach, out float far, out Vector2 point)
        {
            far = along.y < -0.02f && from.y > y ? (y - from.y) / along.y : float.MaxValue;
            point = new Vector2(from.x + along.x * far, from.z + along.z * far);
            return far < reach && top.Holds(point);
        }

        /// <summary>Pushed inwards so that it does not stick out.</summary>
        private static Vector3 Put(FloorBox top, Vector2 point, FurnitureDesign d, int turn, float y, bool snap)
        {
            Vector2 own = top.To(point);
            FloorBox foot = new FloorBox(0f, 0f, d.width, d.depth, turn - top.turn);
            Vector2 room = new Vector2(Mathf.Max(0f, top.half.x - foot.ReachX), Mathf.Max(0f, top.half.y - foot.ReachZ));
            float step = snap ? 0.05f : Step;
            own.x = Mathf.Clamp(Mathf.Round(own.x / step) * step, -room.x, room.x);
            own.y = Mathf.Clamp(Mathf.Round(own.y / step) * step, -room.y, room.y);
            Vector2 at = top.From(own);
            return new Vector3(Steps(at.x) * Step, Steps(y) * Step, Steps(at.y) * Step);
        }
    }
}
