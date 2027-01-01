using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Floors, walls, door holes, windows and stairs.</summary>
    public sealed partial class RoomKit
    {
        private const float SkirtHigh = 0.11f;
        private const float SkirtThick = 0.02f;
        private const float CrownHigh = 0.07f;

        /// <summary>Floor, ceiling and the inner faces of the four outer walls of one storey. A part is one storey or a piece of one.</summary>
        public void Room(float x0, float x1, float z0, float z1, float y0, float y1, Look floor, Look wall, Look ceiling, bool solidFloor, bool left = true, bool right = true, bool back = true, bool front = true,
            Rect? floorHole = null, Rect? ceilingHole = null)
        {
            roomMin = new Vector3(x0, y0, z0);
            roomMax = new Vector3(x1, y1, z1);
            hasRoom = true;
            roomFloor = floor;
            FloorAgain();
            float f = y0 + FloorLift;
            Use(floor);
            Plane(x0, x1, z0, z1, f, Vector3.up, floor.colour, floorHole);
            Use(ceiling);
            Plane(x0, x1, z0, z1, y1, Vector3.down, ceiling.colour, ceilingHole);
            Use(wall);
            if (back) mesh.Face(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.forward, wall.colour);
            if (front) mesh.Face(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.back, wall.colour);
            if (left) mesh.Face(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.right, wall.colour);
            if (right) mesh.Face(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.left, wall.colour);
            if (Skirting)
            {
                if (back) { AlongX(x0, x1, y0, y1, z0, 1f, Trim); }
                if (front) { AlongX(x0, x1, y0, y1, z1, -1f, Trim); }
                if (left) { AlongZ(z0, z1, y0, y1, x0, 1f, Trim); }
                if (right) { AlongZ(z0, z1, y0, y1, x1, -1f, Trim); }
            }
            if (solidFloor)
            {
                mesh.Solid(new Vector3(x0, y0 - 0.25f, z0), new Vector3(x1, y0, z1));
            }
        }

        /// <summary>A flat piece of floor or ceiling, with a hole for stairs (x and z in the rectangle).</summary>
        private void Plane(float x0, float x1, float z0, float z1, float y, Vector3 way, Color32 colour, Rect? hole)
        {
            if (!hole.HasValue)
            {
                mesh.Face(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), way, colour);
                return;
            }
            Rect h = hole.Value;
            Plane(x0, h.xMin, z0, z1, y, way, colour, null);
            Plane(h.xMax, x1, z0, z1, y, way, colour, null);
            Plane(h.xMin, h.xMax, z0, h.yMin, y, way, colour, null);
            Plane(h.xMin, h.xMax, h.yMax, z1, y, way, colour, null);
        }

        private void AlongX(float x0, float x1, float y0, float y1, float z, float inward, Look look)
        {
            float a = z + inward * SkirtThick;
            Box(x0, x1, y0, y0 + SkirtHigh, Mathf.Min(z, a), Mathf.Max(z, a), look, false, Faces.Bottom | Faces.Left | Faces.Right | (inward > 0f ? Faces.Back : Faces.Front));
            float b = z + inward * 0.045f;
            Box(x0, x1, y1 - CrownHigh, y1, Mathf.Min(z, b), Mathf.Max(z, b), look, false, Faces.Top | Faces.Left | Faces.Right | (inward > 0f ? Faces.Back : Faces.Front));
        }

        private void AlongZ(float z0, float z1, float y0, float y1, float x, float inward, Look look)
        {
            float a = x + inward * SkirtThick;
            Box(Mathf.Min(x, a), Mathf.Max(x, a), y0, y0 + SkirtHigh, z0, z1, look, false, Faces.Bottom | Faces.Front | Faces.Back | (inward > 0f ? Faces.Left : Faces.Right));
            float b = x + inward * 0.045f;
            Box(Mathf.Min(x, b), Mathf.Max(x, b), y1 - CrownHigh, y1, z0, z1, look, false, Faces.Top | Faces.Front | Faces.Back | (inward > 0f ? Faces.Left : Faces.Right));
        }

        /// <summary>Panels or tiles on the lower part of a wall along x, with a rail on top.</summary>
        public void LowerX(float x0, float x1, float y, float height, float z, float inward, Look look, bool panels = true)
        {
            float a = z + inward * 0.03f;
            Box(x0, x1, y, y + height, Mathf.Min(z, a), Mathf.Max(z, a), look, false, Faces.Bottom);
            float r = z + inward * 0.05f;
            Box(x0, x1, y + height, y + height + 0.05f, Mathf.Min(z, r), Mathf.Max(z, r), look.Shade(0.86f));
            int count = panels ? Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.75f)) : 0;
            float step = (x1 - x0) / Mathf.Max(count, 1);
            float p = z + inward * 0.042f;
            for (int i = 0; i < count; i++)
            {
                Box(x0 + step * i + 0.09f, x0 + step * (i + 1) - 0.09f, y + 0.2f, y + height - 0.12f, Mathf.Min(z, p), Mathf.Max(z, p), look.Shade(0.93f), false, Faces.Bottom);
            }
        }

        public void LowerZ(float z0, float z1, float y, float height, float x, float inward, Look look, bool panels = true)
        {
            Begin(x, y, inward > 0f ? z1 : z0, inward > 0f ? 90f : 270f);
            LowerX(0f, z1 - z0, 0f, height, 0f, 1f, look, panels);
            End();
        }

        /// <summary>The front wall of a room seen from inside, with the hole of the entrance.</summary>
        public void FrontInside(float x0, float x1, float y0, float y1, float z, float door, float doorWidth, float doorHeight, Look wall)
        {
            float a = door - doorWidth * 0.5f;
            float b = door + doorWidth * 0.5f;
            Flat(x0, a, y0, y1, z, wall, y0);
            Flat(b, x1, y0, y1, z, wall, y0);
            Flat(a, b, y0 + doorHeight, y1, z, wall, y0);
            // The sides of the hole.
            Use(Trim);
            float h = y0 + doorHeight;
            Color32 c = Trim.colour;
            mesh.Face(new Vector3(a, y0, z), new Vector3(a, y0, z + 0.3f), new Vector3(a, h, z + 0.3f), new Vector3(a, h, z), Vector3.right, c);
            mesh.Face(new Vector3(b, y0, z), new Vector3(b, y0, z + 0.3f), new Vector3(b, h, z + 0.3f), new Vector3(b, h, z), Vector3.left, c);
            mesh.Face(new Vector3(a, h, z), new Vector3(b, h, z), new Vector3(b, h, z + 0.3f), new Vector3(a, h, z + 0.3f), Vector3.down, c);
            Box(a - 0.09f, a, y0, h + 0.09f, z - 0.035f, z, Trim, false, Faces.Bottom | Faces.Front);
            Box(b, b + 0.09f, y0, h + 0.09f, z - 0.035f, z, Trim, false, Faces.Bottom | Faces.Front);
            Box(a, b, h, h + 0.09f, z - 0.035f, z, Trim, false, Faces.Front);
            Use(DarkWood);
            mesh.Face(new Vector3(a, y0 + FloorLift, z), new Vector3(b, y0 + FloorLift, z), new Vector3(b, y0 + FloorLift, z + 0.3f), new Vector3(a, y0 + FloorLift, z + 0.3f), Vector3.up, DarkWood.colour);
            // A door mat.
            Box(a + 0.1f, b - 0.1f, y0 + FloorLift, y0 + 0.024f, z - 0.85f, z - 0.15f, new Look(92, 82, 70, RoomSkin.Carpet), false, Faces.Bottom);
        }

        private void Flat(float x0, float x1, float y0, float y1, float z, Look wall, float floor)
        {
            if (x1 - x0 > 0.02f)
            {
                Use(wall);
                mesh.Face(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.back, wall.colour);
                if (Skirting)
                {
                    float s = z - 0.045f;
                    Box(x0, x1, y1 - CrownHigh, y1, s, z, Trim, false, Faces.Top | Faces.Front | Faces.Left | Faces.Right);
                    if (y0 <= floor)
                    {
                        Box(x0, x1, y0, y0 + SkirtHigh, z - SkirtThick, z, Trim, false, Faces.Bottom | Faces.Front);
                    }
                }
            }
        }

        /// <summary>A wall inside the building along x with holes for doors (middle x of each hole).</summary>
        public void WallAlongX(float x0, float x1, float y0, float y1, float z, float thick, Look look, float hole, float holeHeight, params float[] doors)
        {
            float from = x0;
            float t = thick * 0.5f;
            for (int i = 0; i <= doors.Length; i++)
            {
                float to = i < doors.Length ? doors[i] - hole * 0.5f : x1;
                if (to - from > 0.01f)
                {
                    Box(from, to, y0, y1, z - t, z + t, look, true, Faces.Top | Faces.Bottom);
                    if (Skirting)
                    {
                        AlongX(from, to, y0, y1, z + t, 1f, Trim);
                        AlongX(from, to, y0, y1, z - t, -1f, Trim);
                    }
                }
                if (i < doors.Length)
                {
                    from = doors[i] + hole * 0.5f;
                    Box(to, from, y0 + holeHeight, y1, z - t, z + t, look, true, Faces.Top);
                    Frame(doors[i], y0, z, hole, holeHeight, thick, false);
                }
            }
        }

        public void WallAlongZ(float z0, float z1, float y0, float y1, float x, float thick, Look look, float hole, float holeHeight, params float[] doors)
        {
            float from = z0;
            float t = thick * 0.5f;
            for (int i = 0; i <= doors.Length; i++)
            {
                float to = i < doors.Length ? doors[i] - hole * 0.5f : z1;
                if (to - from > 0.01f)
                {
                    Box(x - t, x + t, y0, y1, from, to, look, true, Faces.Top | Faces.Bottom);
                    if (Skirting)
                    {
                        AlongZ(from, to, y0, y1, x + t, 1f, Trim);
                        AlongZ(from, to, y0, y1, x - t, -1f, Trim);
                    }
                }
                if (i < doors.Length)
                {
                    from = doors[i] + hole * 0.5f;
                    Box(x - t, x + t, y0 + holeHeight, y1, to, from, look, true, Faces.Top);
                    Frame(doors[i], y0, x, hole, holeHeight, thick, true);
                }
            }
        }

        private void Frame(float at, float y, float wall, float hole, float height, float thick, bool alongZ)
        {
            float h = hole * 0.5f;
            float t = thick * 0.5f + 0.025f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = at + s * (h + 0.03f) - 0.05f;
                float b = at + s * (h + 0.03f) + 0.05f;
                if (alongZ) Box(wall - t, wall + t, y, y + height + 0.08f, a, b, Trim, false, Faces.Bottom);
                else Box(a, b, y, y + height + 0.08f, wall - t, wall + t, Trim, false, Faces.Bottom);
            }
            if (alongZ) Box(wall - t, wall + t, y + height, y + height + 0.08f, at - h, at + h, Trim);
            else Box(at - h, at + h, y + height, y + height + 0.08f, wall - t, wall + t, Trim);
        }

        /// <summary>
        /// A window seen from inside: on Low the sky behind frosted glass, on the other levels a hole to look through. A window in the front or the
        /// back stands where the outer wall has one. <paramref name="inward"/> is the way into the room.
        /// </summary>
        public void Window(float x, float y, float z, float width, float height, bool alongZ, float inward, bool curtains = true, Look? cloth = null, bool blind = false)
        {
            if (!alongZ && spots.Count == 0)
            {
                WindowPlan.Snap(building, inward < 0f, ref x, ref y, ref width, ref height);
            }
            Begin(x, y, z, alongZ ? inward > 0f ? 90f : 270f : inward > 0f ? 0f : 180f);
            float w = width * 0.5f;
            mesh.WindowAt(new Vector3(-w, 0f, 0f), new Vector3(w, height, 0.2f));
            mesh.Kind = SurfaceKind.InsideWindow;
            mesh.Open = true;
            mesh.Box(new Vector3(-w, 0f, 0f), new Vector3(w, height, 0.03f), new Color32(255, 255, 255, 0), false, Faces.Back | Faces.Left | Faces.Right | Faces.Top | Faces.Bottom);
            mesh.Open = false;
            Box(-w - 0.07f, -w + 0.02f, 0f, height + 0.07f, 0f, 0.08f, Trim, false, Faces.Back | Faces.Bottom);
            Box(w - 0.02f, w + 0.07f, 0f, height + 0.07f, 0f, 0.08f, Trim, false, Faces.Back | Faces.Bottom);
            Box(-w, w, height - 0.01f, height + 0.07f, 0f, 0.08f, Trim, false, Faces.Back);
            Box(-0.03f, 0.03f, 0f, height, 0f, 0.06f, Trim, false, Faces.Back | Faces.Bottom);
            if (height > 1.0f)
            {
                Box(-w, w, height * 0.68f - 0.02f, height * 0.68f + 0.02f, 0f, 0.055f, Trim, false, Faces.Back);
            }
            Soft(-w - 0.14f, w + 0.14f, -0.06f, 0f, 0f, 0.22f, 0.02f, Trim);
            if (blind)
            {
                Look strip = new Look(232, 226, 212);
                for (int i = 0; i < 7; i++)
                {
                    float at = height - 0.06f - i * 0.075f;
                    Box(-w + 0.02f, w - 0.02f, at, at + 0.012f, 0.085f, 0.125f, strip, false, Faces.Back);
                }
                Box(-w, w, height - 0.01f, height + 0.06f, 0.075f, 0.14f, strip.Shade(0.9f));
            }
            if (curtains)
            {
                Look c = cloth ?? new Look(196, 96, 68, RoomSkin.Fabric);
                Box(-w - 0.42f, w + 0.42f, height + 0.17f, height + 0.195f, 0.1f, 0.125f, DarkWood);
                for (int s = -1; s <= 1; s += 2)
                {
                    // Four folds, each a bit nearer or further.
                    for (int f = 0; f < 4; f++)
                    {
                        float a = s * (w + 0.02f + f * 0.085f);
                        float b = a + s * 0.085f;
                        float d = f % 2 == 0 ? 0.14f : 0.105f;
                        Box(Mathf.Min(a, b), Mathf.Max(a, b), -0.25f, height + 0.18f, 0.06f, d, f % 2 == 0 ? c : c.Shade(0.88f), false, Faces.Top);
                    }
                }
            }
            End();
        }

        /// <summary>A flight of stairs up along z, one sloping box to walk on. Goes from (z0, y0) to (z1, y1).</summary>
        public void Stairs(float x0, float x1, float z0, float y0, float z1, float y1, Look look, bool railing = false)
        {
            const int steps = 14;
            float run = (z1 - z0) / steps;
            float rise = (y1 - y0) / steps;
            Look nose = look.Shade(0.82f);
            for (int i = 0; i < steps; i++)
            {
                float a = z0 + run * i;
                float b = a + run;
                float top = y0 + rise * (i + 1);
                Box(x0, x1, y0 + rise * i - 0.02f, top, Mathf.Min(a, b), Mathf.Max(a, b), look, false, Faces.Bottom);
                float lip = a - Mathf.Sign(run) * 0.02f;
                Box(x0 - 0.01f, x1 + 0.01f, top - 0.035f, top + 0.004f, Mathf.Min(lip, a + run * 0.2f), Mathf.Max(lip, a + run * 0.2f), nose, false, Faces.Bottom);
                if (railing)
                {
                    Round(x1 - 0.04f, top, (a + b) * 0.5f, 0.012f, 0.012f, 0.9f, Black, 5, false);
                }
            }
            float length = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (y1 - y0) * (y1 - y0));
            float angle = Mathf.Atan2(y1 - y0, Mathf.Abs(z1 - z0)) * Mathf.Rad2Deg;
            Vector3 middle = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            if (railing)
            {
                Use(DarkWood);
                Vector3 p = new Vector3(x1 - 0.065f, y0 + rise + 0.88f, z0);
                Vector3 q = new Vector3(x1 - 0.065f, y1 + rise + 0.88f, z1);
                Vector3 wide = Vector3.right * 0.05f;
                Vector3 thick = Vector3.up * 0.05f;
                mesh.Face(p + thick, p + thick + wide, q + thick + wide, q + thick, Vector3.up, DarkWood.colour);
                mesh.Face(p, p + thick, q + thick, q, Vector3.left, DarkWood.colour);
                mesh.Face(p + wide, p + thick + wide, q + thick + wide, q + wide, Vector3.right, DarkWood.colour);
            }
            // The top of the slope is on the front edges of the steps.
            float turn = z1 > z0 ? 0f : 180f;
            Vector3 normal = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(-angle, 0f, 0f) * Vector3.up;
            mesh.SolidSlope(middle - normal * 0.1f + Vector3.up * rise * 0.5f, new Vector3(x1 - x0, 0.2f, length + 0.3f), turn, -angle);
        }

        /// <summary>A railing along z with thin bars, solid.</summary>
        public void Rail(float x, float y, float z0, float z1)
        {
            Soft(x - 0.025f, x + 0.03f, y + 0.95f, y + 1.0f, z0, z1, 0.015f, DarkWood);
            for (float z = z0; z <= z1; z += 0.16f)
            {
                Round(x, y, z, 0.011f, 0.011f, 0.95f, Black, 5, false);
            }
            mesh.Solid(new Vector3(x - 0.03f, y, z0), new Vector3(x + 0.03f, y + 1.0f, z1));
        }
    }
}
