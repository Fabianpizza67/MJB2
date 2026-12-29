using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The dashboard: the shelf under the windscreen, the instrument hood, vents, buttons, the screen's frame and the console.</summary>
    public sealed partial class InteriorMeshes
    {
        /// <summary>The dashboard seen from the side, from the windscreen over the edge down to the knees: height from the belt line and distance behind dashBack.</summary>
        private static readonly Vector2[] Profile =
        {
            new Vector2(0.012f, 9f), new Vector2(0.03f, 0.2f), new Vector2(0.026f, 0.13f), new Vector2(0.012f, 0.088f), new Vector2(-0.008f, 0.068f),
            new Vector2(-0.035f, 0.06f), new Vector2(-0.1f, 0.052f), new Vector2(-0.112f, 0.046f), new Vector2(-0.128f, 0.05f), new Vector2(-0.22f, 0.085f), new Vector2(-0.3f, 0.15f), new Vector2(-0.31f, 0.3f)
        };
        private const int FirstTrim = 5;
        private const int LastTrim = 6;

        private Vector3 DashPoint(int at, float x)
        {
            Vector2 p = Profile[at];
            float edge = Mathf.Abs(x) / cabin.sideX;
            // The ends come a little towards the people, so the dashboard wraps around them.
            float wrap = 0.05f * edge * edge * edge;
            float z = at == 0 ? cabin.dashFront : cabin.dashBack + p.y - wrap;
            float y = Mathf.Max(cabin.beltY + p.x, cabin.floorY + 0.2f);
            return V(x, y, z);
        }

        private void DashBand(int from, int to, in InteriorPaint paint)
        {
            int slices = detail > 0 ? 13 : 7;
            Vector3[][] rows = new Vector3[to - from + 1][];
            for (int j = from; j <= to; j++)
            {
                rows[j - from] = new Vector3[slices];
                for (int i = 0; i < slices; i++)
                {
                    rows[j - from][i] = DashPoint(j, Mathf.Lerp(-cabin.sideX, cabin.sideX, i / (slices - 1f)));
                }
            }
            b.Skin(rows, V(0f, cabin.beltY + 0.5f, cabin.dashBack - 0.6f), false, false, paint);
        }

        private void Dashboard()
        {
            DashBand(0, FirstTrim, m.dashTop);
            DashBand(FirstTrim, LastTrim, cheap ? m.dashLow : m.trim);
            DashBand(LastTrim, Profile.Length - 1, m.dashLow);
            float face = cabin.dashBack + 0.054f;
            float belt = cabin.beltY;
            if (detail > 0 && !cheap)
            {
                // A bright line along the trim; top cars have light under it.
                Vector3[] line = new Vector3[9];
                for (int i = 0; i < line.Length; i++)
                {
                    line[i] = DashPoint(LastTrim, Mathf.Lerp(-cabin.sideX, cabin.sideX, i / (line.Length - 1f))) + V(0f, -0.006f, -0.004f);
                }
                b.Tube(line, 0.0035f, 4, false, m.metal);
            }
            if (cabin.level != CabinLevel.Cheap)
            {
                Vector3[] strip = new Vector3[9];
                for (int i = 0; i < strip.Length; i++)
                {
                    strip[i] = DashPoint(LastTrim + 2, Mathf.Lerp(-cabin.sideX + 0.02f, cabin.sideX - 0.02f, i / (strip.Length - 1f))) + V(0f, 0f, -0.004f);
                }
                b.LightStrip(strip, 0.0035f, 4);
            }
            if (top && detail > 1)
            {
                Stitches(LineOnDash(3, 33), 0.0016f);
            }

            InstrumentHood();
            ScreenFrame();

            // Vents: two outside, two in the middle.
            float ventX = cabin.sideX - 0.1f;
            float middleY = cabin.screenKind == VehicleScreen.None ? belt - 0.035f : cabin.screen.centre.y - cabin.screen.size.y * 0.5f - 0.045f;
            Vent(V(-ventX, belt - 0.068f, face - 0.035f), 0.12f, 0.055f);
            Vent(V(ventX, belt - 0.068f, face - 0.035f), 0.12f, 0.055f);
            Vent(V(-0.072f, middleY, face - 0.004f), 0.11f, cheap ? 0.05f : 0.035f);
            Vent(V(0.072f, middleY, face - 0.004f), 0.11f, cheap ? 0.05f : 0.035f);
            if (detail == 0)
            {
                return;
            }
            // Glove box lid.
            b.RoundBox(V(-cabin.driverX, belt - 0.19f, face + 0.018f), V(0.4f, 0.13f, 0.03f), 0.012f, Quaternion.Euler(-20f, 0f, 0f), 1, m.dashLow.Shade(1.12f));
            b.RoundBox(V(-cabin.driverX, belt - 0.15f, face - 0.008f), V(0.07f, 0.012f, 0.012f), 0.004f, Quaternion.identity, 1, cheap ? m.dark : m.metal);

            // The knobs for heating, above the console.
            float knobY = middleY - (cheap ? 0.085f : 0.05f);
            if (!top)
            {
                for (int i = -1; i <= 1; i++)
                {
                    b.Knob(V(i * 0.062f, knobY, face - 0.004f), Quaternion.Euler(-6f, 0f, 0f), 0.021f, 0.022f, 14, m.plastic, m.plastic.Shade(1.3f));
                    b.RoundBox(V(i * 0.062f, knobY + 0.011f, face - 0.027f), V(0.003f, 0.012f, 0.002f), 0.001f, Quaternion.identity, 1, m.symbol);
                }
            }
            for (int i = 0; i < CabinControls.All.Length; i++)
            {
                CabinControl control = CabinControls.All[i];
                if (CabinControls.Place(cabin, control, out CabinPanel place) && !CabinControls.IsOnWheel(control) && CabinControls.SeatOfBelt(control) < 0)
                {
                    Button(control, place);
                }
            }
        }

        private Vector3[] LineOnDash(int at, int points)
        {
            Vector3[] line = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                line[i] = DashPoint(at, Mathf.Lerp(-cabin.sideX + 0.03f, cabin.sideX - 0.03f, i / (points - 1f))) + V(0f, 0.002f, -0.002f);
            }
            return line;
        }

        /// <summary>A row of short threads along a line.</summary>
        private void Stitches(Vector3[] line, float thick)
        {
            float step = 0.016f;
            float left = 0f;
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 way = line[i] - line[i - 1];
                float length = way.magnitude;
                if (length < 1e-4f)
                {
                    continue;
                }
                way /= length;
                for (float at = left; at + step * 0.6f < length; at += step)
                {
                    b.Tube(new[] { line[i - 1] + way * at, line[i - 1] + way * (at + step * 0.6f) }, thick, 3, false, m.stitch);
                    left = at + step - length;
                }
                left = Mathf.Max(0f, left);
            }
        }

        private void InstrumentHood()
        {
            CabinPanel p = cabin.instruments;
            float w = p.size.x * 0.5f + 0.02f;
            float h = p.size.y * 0.5f + 0.016f;
            int points = detail > 0 ? 24 : 12;
            // From the back of the hood over its edge into the instruments. The top reaches further back than the bottom, against the sun.
            Vector3[][] rows =
            {
                Loop(p.centre + V(0f, 0.005f, 0.17f), w + 0.05f, h + 0.012f, points, 0.03f, 0f),
                Loop(p.centre + V(0f, 0.005f, 0.05f), w + 0.03f, h + 0.022f, points, 0.035f, 0.02f),
                Loop(p.centre + V(0f, 0.003f, -0.032f), w + 0.018f, h + 0.016f, points, 0.035f, 0.035f),
                Loop(p.centre + V(0f, 0.002f, -0.038f), w + 0.01f, h + 0.009f, points, 0.035f, 0.035f),
                Loop(p.centre + V(0f, 0f, -0.032f), w + 0.003f, h + 0.003f, points, 0.035f, 0.033f),
                Loop(p.centre + V(0f, 0f, 0.012f), w, h, points, 0.03f, 0.018f)
            };
            Vector3[][] outer = { rows[0], rows[1], rows[2], rows[3] };
            Vector3[][] inner = { rows[3], rows[4], rows[5] };
            b.Skin(outer, p.centre + V(0f, 0f, 0.08f), true, true, m.dashTop);
            b.Skin(inner, p.centre + V(0f, 0f, -0.02f), false, true, m.dark);
            Panel(p, 0.012f, m.glass, w * 2f, h * 2f);
            if (top && detail > 1)
            {
                Vector3[] seam = new Vector3[points / 2 + 1];
                for (int i = 0; i < seam.Length; i++)
                {
                    seam[i] = Vector3.Lerp(rows[1][i], rows[2][i], 0.7f) + V(0f, 0.0015f, 0f);
                }
                Stitches(seam, 0.0014f);
            }
        }

        /// <summary>A rounded rectangle, starting at the right and going over the top; <paramref name="reach"/> moves the upper half towards the driver.</summary>
        private static Vector3[] Loop(Vector3 centre, float halfWidth, float halfHeight, int points, float corner, float reach)
        {
            Vector3[] loop = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                // Between a circle and a box.
                float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.42f) * halfWidth;
                float y = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.42f) * halfHeight;
                loop[i] = centre + new Vector3(x, y, -reach * Mathf.Clamp01(0.5f + 0.5f * y / halfHeight) * (y > 0f ? 1f : 0.35f));
            }
            return loop;
        }

        /// <summary>A flat dark pane at a place, a little behind it (the lit picture goes in front).</summary>
        private void Panel(CabinPanel p, float behind, in InteriorPaint paint, float width, float height)
        {
            Vector3 right = p.rotation * Vector3.right * (width * 0.5f);
            Vector3 up = p.rotation * Vector3.up * (height * 0.5f);
            Vector3 c = p.centre + p.rotation * Vector3.forward * behind;
            b.Quad(c - right - up, c - right + up, c + right + up, c + right - up, paint);
        }

        private void ScreenFrame()
        {
            if (!cabin.HasScreen)
            {
                if (detail > 0)
                {
                    // A plain radio with two knobs, where richer cars have a screen.
                    Vector3 at = V(0f, cabin.beltY - 0.1f, cabin.dashBack + 0.046f);
                    b.RoundBox(at, V(0.19f, 0.052f, 0.02f), 0.006f, Quaternion.identity, 1, m.dark);
                    b.RoundBox(at + V(0f, 0.006f, -0.011f), V(0.09f, 0.022f, 0.003f), 0.001f, Quaternion.identity, 1, new InteriorPaint(InteriorSurface.Glass, 50, 70, 40, 160, 0.25f));
                    b.Knob(at + V(-0.072f, 0f, -0.01f), Quaternion.identity, 0.014f, 0.014f, 12, m.plastic, m.plastic.Shade(1.4f));
                    b.Knob(at + V(0.072f, 0f, -0.01f), Quaternion.identity, 0.014f, 0.014f, 12, m.plastic, m.plastic.Shade(1.4f));
                }
                return;
            }
            CabinPanel p = cabin.screen;
            float border = cabin.screenKind >= VehicleScreen.Big ? 0.008f : 0.013f;
            float thick = cabin.screenKind >= VehicleScreen.Big ? 0.018f : 0.06f;
            b.RoundBox(p.centre + p.rotation * V(0f, 0f, 0.002f + thick * 0.5f), V(p.size.x + 2f * border, p.size.y + 2f * border, thick), 0.007f, p.rotation, detail > 0 ? 2 : 1,
                cabin.screenKind >= VehicleScreen.Big ? m.glass : m.dark);
            if (cabin.screenKind >= VehicleScreen.Big)
            {
                // The foot it stands on.
                b.RoundBox(p.centre + V(0f, -0.04f, 0.065f), V(0.16f, 0.12f, 0.09f), 0.02f, Quaternion.identity, 1, m.dashTop);
            }
        }

        private void Vent(Vector3 centre, float width, float height)
        {
            b.RoundBox(centre + V(0f, 0f, 0.02f), V(width, height, 0.04f), 0.01f, Quaternion.identity, detail > 0 ? 2 : 1, cheap ? m.plastic : m.metal);
            b.RoundBox(centre + V(0f, 0f, 0.0185f), V(width - 0.012f, height - 0.012f, 0.0405f), 0.006f, Quaternion.identity, 1, m.dark);
            if (detail == 0)
            {
                return;
            }
            int fins = Mathf.Max(2, Mathf.RoundToInt(height / 0.013f) - 1);
            for (int i = 0; i < fins; i++)
            {
                float y = Mathf.Lerp(-height * 0.5f, height * 0.5f, (i + 1f) / (fins + 1f));
                b.RoundBox(centre + V(0f, y, -0.002f), V(width - 0.018f, 0.0028f, 0.011f), 0.001f, Quaternion.Euler(-14f, 0f, 0f), 1, m.plastic.Shade(1.2f));
            }
            b.RoundBox(centre + V(0.01f, 0f, -0.007f), V(0.008f, 0.014f, 0.01f), 0.003f, Quaternion.identity, 1, cheap ? m.plastic : m.metal);
        }

        /// <summary>One thing that can be clicked, with a simple symbol on it.</summary>
        private void Button(CabinControl control, CabinPanel p)
        {
            Quaternion r = p.rotation;
            switch (control)
            {
                case CabinControl.LightDial:
                    b.Knob(p.centre + r * V(0f, 0f, 0.012f), r, 0.026f, 0.006f, 20, m.metal, m.dark);
                    b.Knob(p.centre + r * V(0f, 0f, 0.006f), r, 0.019f, 0.016f, 18, m.plastic, m.plastic.Shade(1.2f));
                    b.RoundBox(p.centre + r * V(0f, 0.012f, -0.0105f), V(0.003f, 0.01f, 0.002f), 0.0008f, r, 1, m.symbol);
                    return;
                case CabinControl.Engine:
                    b.Knob(p.centre + r * V(0f, 0f, 0.012f), r, 0.0245f, 0.009f, 22, m.metal, m.metal);
                    b.Knob(p.centre + r * V(0f, 0f, 0.006f), r, 0.02f, 0.008f, 20, m.dark, top ? m.red : m.plastic);
                    // The usual sign: a ring with a line.
                    b.RoundBox(p.centre + r * V(0f, 0.006f, -0.0026f), V(0.0022f, 0.009f, 0.0016f), 0.0006f, r, 1, m.symbol);
                    b.Tube(Arc(p.centre + r * V(0f, 0f, -0.0024f), r, 0.0085f, 50f, 310f, 12), 0.001f, 3, false, m.symbol);
                    return;
                case CabinControl.WiperStalk:
                    return;
            }
            int door = CabinControls.DoorOf(control);
            b.SetPart(door);
            b.RoundBox(p.centre + r * V(0f, 0f, 0.003f), V(p.size.x * 0.92f, p.size.y * 0.92f, 0.01f), 0.003f, r, 1, m.dark.Shade(1.8f));
            Vector3 f = p.centre + r * V(0f, 0f, -0.0028f);
            if (control == CabinControl.Hazards)
            {
                Vector3 a = f + r * V(0f, 0.0085f, 0f);
                Vector3 left = f + r * V(-0.0095f, -0.007f, 0f);
                Vector3 right = f + r * V(0.0095f, -0.007f, 0f);
                b.Tube(new[] { a, left, right, a }, 0.0012f, 4, false, m.red);
            }
            else if (control == CabinControl.DoorLock)
            {
                b.RoundBox(f + r * V(0f, -0.003f, 0f), V(0.011f, 0.008f, 0.0015f), 0.0006f, r, 1, m.symbol);
                b.Tube(Arc(f + r * V(0f, 0.001f, 0f), r, 0.0036f, -90f, 90f, 6), 0.0008f, 3, false, m.symbol);
            }
            else if (control == CabinControl.Bunk)
            {
                // A bed: the frame, the pillow and the blanket.
                b.RoundBox(f + r * V(0f, -0.006f, 0f), V(0.05f, 0.008f, 0.0015f), 0.0006f, r, 1, m.symbol);
                b.RoundBox(f + r * V(0.017f, 0.003f, 0f), V(0.012f, 0.006f, 0.0015f), 0.0006f, r, 1, m.symbol);
                b.RoundBox(f + r * V(-0.024f, 0.002f, 0f), V(0.003f, 0.024f, 0.0015f), 0.0006f, r, 1, m.symbol);
            }
            else
            {
                // A window: an arrow up and down.
                b.Tube(new[] { f + r * V(-0.005f, 0.003f, 0f), f + r * V(0f, 0.008f, 0f), f + r * V(0.005f, 0.003f, 0f) }, 0.0009f, 3, false, m.symbol);
                b.Tube(new[] { f + r * V(-0.005f, -0.003f, 0f), f + r * V(0f, -0.008f, 0f), f + r * V(0.005f, -0.003f, 0f) }, 0.0009f, 3, false, m.symbol);
            }
            b.SetPart(-1);
        }

        private static Vector3[] Arc(Vector3 centre, Quaternion r, float radius, float from, float to, int steps)
        {
            Vector3[] arc = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
                arc[i] = centre + r * new Vector3(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, 0f);
            }
            return arc;
        }

        /// <summary>Between the front seats: the tunnel, the gear selector, cup holders and an armrest.</summary>
        private void Console()
        {
            // Steering column with its stalks (the wheel itself turns and is a mesh of its own).
            Vector3 w = cabin.wheelCentre;
            Quaternion t = cabin.wheelRotation;
            b.RoundBox(w + t * V(0f, -0.005f, 0.12f), V(0.1f, 0.095f, 0.2f), 0.03f, t, detail > 0 ? 2 : 1, m.plastic);
            b.Tube(new[] { w + t * V(0.03f, 0.005f, 0.055f), w + t * V(0.15f, 0.03f, 0.05f), w + t * V(0.2f, 0.04f, 0.045f) }, 0.0085f, 7, false, m.plastic);
            b.Tube(new[] { w + t * V(-0.03f, 0.005f, 0.055f), w + t * V(-0.15f, 0.03f, 0.05f), w + t * V(-0.2f, 0.04f, 0.045f) }, 0.0085f, 7, false, m.plastic);
            b.RoundBox(w + t * V(0.2f, 0.04f, 0.045f), V(0.04f, 0.022f, 0.022f), 0.009f, t, 1, m.plastic.Shade(1.5f));
            b.RoundBox(w + t * V(-0.2f, 0.04f, 0.045f), V(0.04f, 0.022f, 0.022f), 0.009f, t, 1, m.plastic.Shade(1.5f));

            if (cabin.seats.seats < 2)
            {
                return;
            }
            float half = Mathf.Min(0.095f, cabin.seats.seatTop[1].x - 0.245f);
            float y = cabin.seats.cushionY + (cheap ? -0.04f : 0.035f);
            float back = cabin.seats.frontRowZ - 0.3f;
            float front = cabin.dashBack + 0.1f;
            b.RoundBox(V(0f, (cabin.floorY + y) * 0.5f, (back + front) * 0.5f), V(2f * half, y - cabin.floorY, front - back), 0.02f, Quaternion.identity, 1, m.dashLow);
            if (!cheap)
            {
                b.RoundBox(V(0f, y + 0.002f, cabin.seats.frontRowZ + 0.37f), V(2f * half - 0.02f, 0.012f, 0.5f), 0.005f, Quaternion.identity, 1, m.trim);
                // Up from the tunnel to the dashboard.
                b.RoundBox(V(0f, cabin.beltY - 0.2f, cabin.dashBack + 0.06f), V(2f * half + 0.03f, 0.24f, 0.08f), 0.02f, Quaternion.Euler(-16f, 0f, 0f), 1, m.dashLow);
            }
            Gear(y);
            if (detail == 0)
            {
                return;
            }
            float cups = cabin.seats.frontRowZ + (cheap ? 0.46f : 0.2f);
            for (int i = 0; i < 2; i++)
            {
                b.Knob(V(i == 0 ? -half * 0.42f : half * 0.42f, y + 0.009f, cups + (i == 0 ? 0.045f : -0.045f)), Quaternion.Euler(90f, 0f, 0f), 0.038f, 0.002f, 18, m.metal, m.dark);
            }
            if (!cheap)
            {
                b.RoundBox(V(0f, y + 0.045f, cabin.seats.frontRowZ - 0.14f), V(2f * half - 0.01f, 0.07f, 0.28f), 0.022f, Quaternion.identity, 2, m.seat);
                if (top && detail > 1)
                {
                    Stitches(new[] { V(-half + 0.03f, y + 0.081f, cabin.seats.frontRowZ - 0.26f), V(-half + 0.03f, y + 0.081f, cabin.seats.frontRowZ - 0.02f) }, 0.0012f);
                    Stitches(new[] { V(half - 0.03f, y + 0.081f, cabin.seats.frontRowZ - 0.26f), V(half - 0.03f, y + 0.081f, cabin.seats.frontRowZ - 0.02f) }, 0.0012f);
                }
            }
            if (top)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    b.LightStrip(new[] { V(side * half, y - 0.02f, back + 0.1f), V(side * half, y - 0.02f, cabin.seats.frontRowZ + 0.3f), V(side * half, y - 0.02f, front - 0.06f) }, 0.003f, 4);
                }
            }
        }

        private void Gear(float y)
        {
            Vector3 at = V(0f, y, cabin.seats.frontRowZ + (cheap ? 0.3f : 0.36f));
            if (cheap)
            {
                b.RoundBox(at + V(0f, 0.015f, 0f), V(0.1f, 0.05f, 0.1f), 0.024f, Quaternion.identity, 1, m.dark);
                b.Tube(new[] { at, at + V(0f, 0.15f, -0.02f) }, 0.007f, 6, false, m.metal);
                b.RoundBox(at + V(0f, 0.165f, -0.022f), V(0.042f, 0.05f, 0.042f), 0.02f, Quaternion.identity, detail > 0 ? 2 : 1, m.plastic);
            }
            else if (!top)
            {
                b.RoundBox(at + V(0f, 0.006f, 0f), V(0.09f, 0.02f, 0.13f), 0.008f, Quaternion.identity, 1, m.dark);
                b.Tube(new[] { at, at + V(0f, 0.085f, 0f) }, 0.009f, 6, false, m.metal);
                b.RoundBox(at + V(0f, 0.1f, -0.008f), V(0.045f, 0.045f, 0.07f), 0.02f, Quaternion.Euler(-12f, 0f, 0f), detail > 0 ? 2 : 1, m.seat.Shade(0.8f));
            }
            else
            {
                // A small selector and a turning knob.
                b.RoundBox(at + V(0f, 0.022f, 0.03f), V(0.034f, 0.034f, 0.055f), 0.014f, Quaternion.Euler(-18f, 0f, 0f), detail > 0 ? 2 : 1, m.metal);
                b.Knob(at + V(0f, 0.008f, -0.075f), Quaternion.Euler(90f, 0f, 0f), 0.024f, 0.018f, 20, m.metal, m.dark);
            }
        }
    }
}
