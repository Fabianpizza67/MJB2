using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Seats, the insides of the doors and the steering wheel.</summary>
    public sealed partial class InteriorMeshes
    {
        /// <summary>Degrees a backrest leans back.</summary>
        private const float BackLean = 13.5f;

        private void Seats()
        {
            VehicleLayout l = cabin.seats;
            for (int i = 0; i < l.seats; i++)
            {
                bool rear = i >= 2;
                bool bench = rear && l.seats > 4;
                if (bench)
                {
                    if (i == 2)
                    {
                        Bench(cabin.SeatTop(2), cabin.SeatTop(3));
                    }
                    continue;
                }
                Seat(cabin.SeatTop(i), rear);
            }
        }

        private void Seat(Vector3 at, bool rear)
        {
            int round = detail > 1 ? 3 : detail > 0 ? 2 : 1;
            int ribs = detail == 0 || cheap ? 1 : top ? 6 : 4;
            float floor = cabin.floorY;
            bool sport = cabin.style.shape == VehicleShape.Coupe;
            float bolster = sport ? 0.075f : cheap ? 0.025f : 0.045f;

            // Foot and base.
            b.RoundBox(V(at.x, (floor + at.y - 0.13f) * 0.5f, at.z - 0.02f), V(0.4f, Mathf.Max(0.04f, at.y - 0.13f - floor), 0.42f), 0.02f, Quaternion.identity, 1, m.dark);
            // Cushion: ribs in the middle, a bolster on each side.
            float middle = 0.31f;
            float depth = 0.52f;
            for (int r = 0; r < ribs; r++)
            {
                float length = depth / ribs;
                float z = at.z + 0.25f - length * (r + 0.5f);
                b.RoundBox(V(at.x, at.y - 0.075f, z), V(middle, 0.15f, length + (ribs > 1 ? 0.004f : 0f)), ribs > 1 ? 0.018f : 0.045f, Quaternion.identity, ribs > 1 ? Mathf.Min(round, 2) : round, m.seat);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.RoundBox(V(at.x + side * 0.197f, at.y - 0.085f + bolster * 0.5f, at.z - 0.005f), V(0.1f, 0.15f + bolster, depth + 0.02f), 0.04f, Quaternion.Euler(0f, 0f, side * 8f), round, m.seatSide);
            }

            // Backrest, leaning back around the rear of the cushion.
            Vector3 hinge = V(at.x, at.y - 0.04f, at.z - 0.285f);
            Quaternion lean = Quaternion.Euler(-BackLean, 0f, 0f);
            float back = sport ? 0.6f : 0.6f;
            for (int r = 0; r < ribs; r++)
            {
                float length = back / ribs;
                b.RoundBox(hinge + lean * V(0f, length * (r + 0.5f) + 0.02f, -0.055f), V(0.3f, length + (ribs > 1 ? 0.004f : 0f), 0.11f), ribs > 1 ? 0.018f : 0.045f, lean, ribs > 1 ? Mathf.Min(round, 2) : round, m.seat);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.RoundBox(hinge + lean * V(side * 0.19f, back * 0.5f, -0.055f + bolster * 0.45f), V(0.095f, back, 0.12f + bolster), 0.04f, lean * Quaternion.Euler(0f, side * -14f, 0f), round, m.seatSide);
            }
            // The shell behind it.
            b.RoundBox(hinge + lean * V(0f, back * 0.5f + 0.01f, -0.115f), V(0.44f, back - 0.01f, 0.05f), 0.022f, lean, 1, rear ? m.seatSide : m.dark.Shade(1.6f));
            // Headrest on two pins (part of the backrest in a sports car).
            float head = back + (sport ? 0.1f : 0.135f);
            b.RoundBox(hinge + lean * V(0f, head, -0.05f), V(0.24f, 0.165f, 0.095f), 0.042f, lean, round, m.seat);
            if (!sport)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Tube(new[] { hinge + lean * V(side * 0.055f, back - 0.01f, -0.055f), hinge + lean * V(side * 0.055f, head - 0.05f, -0.055f) }, 0.007f, 5, false, m.metal);
                }
            }
            if (detail == 0)
            {
                return;
            }
            if (!cheap && detail > 1)
            {
                // Piping between the middle and the bolsters; stitched in top cars.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3[] down = new Vector3[9];
                    for (int i = 0; i < down.Length; i++)
                    {
                        down[i] = hinge + lean * V(side * 0.148f, Mathf.Lerp(0.07f, back - 0.02f, i / 8f), 0.002f);
                    }
                    Vector3[] along = { V(at.x + side * 0.152f, at.y + 0.0015f, at.z - 0.22f), V(at.x + side * 0.152f, at.y + 0.0015f, at.z + 0.21f) };
                    if (top)
                    {
                        Stitches(down, 0.0016f);
                        Stitches(along, 0.0016f);
                    }
                    else
                    {
                        b.Tube(down, 0.003f, 4, false, m.seatSide.Shade(1.25f));
                        b.Tube(along, 0.003f, 4, false, m.seatSide.Shade(1.25f));
                    }
                }
            }
            if (!rear && !cheap)
            {
                // Seat switches on the outer side.
                float out_ = Mathf.Sign(at.x) * 0.232f;
                b.RoundBox(V(at.x + out_, at.y - 0.13f, at.z + 0.02f), V(0.025f, 0.05f, 0.26f), 0.01f, Quaternion.identity, 1, m.plastic);
            }
        }

        /// <summary>One wide seat for three: two shaped places with a narrow one between them.</summary>
        private void Bench(Vector3 left, Vector3 right)
        {
            int round = detail > 0 ? 2 : 1;
            float wide = 2f * (cabin.sideX - 0.045f);
            float y = left.y;
            float z = left.z;
            b.RoundBox(V(0f, (cabin.floorY + y - 0.1f) * 0.5f, z - 0.03f), V(wide - 0.06f, y - 0.1f - cabin.floorY, 0.46f), 0.02f, Quaternion.identity, 1, m.dark);
            b.RoundBox(V(0f, y - 0.085f, z - 0.02f), V(wide, 0.15f, 0.55f), 0.045f, Quaternion.identity, round, m.seatSide);
            Vector3 hinge = V(0f, y - 0.04f, z - 0.285f);
            Quaternion lean = Quaternion.Euler(-BackLean, 0f, 0f);
            b.RoundBox(hinge + lean * V(0f, 0.31f, -0.075f), V(wide, 0.62f, 0.13f), 0.045f, lean, round, m.seatSide);
            int ribs = detail == 0 ? 1 : top ? 5 : 3;
            foreach (float x in new[] { left.x, 0f, right.x })
            {
                float w = x == 0f ? 0.2f : Mathf.Min(0.4f, 2f * (right.x - 0.12f));
                for (int r = 0; r < ribs; r++)
                {
                    float cushion = 0.46f / ribs;
                    float back = 0.54f / ribs;
                    b.RoundBox(V(x, y - 0.06f, z + 0.22f - cushion * (r + 0.5f)), V(w, 0.12f, cushion + 0.003f), 0.016f, Quaternion.identity, 1, m.seat);
                    b.RoundBox(hinge + lean * V(x, 0.05f + back * (r + 0.5f), -0.045f), V(w, back + 0.003f, 0.1f), 0.016f, lean, 1, m.seat);
                }
                b.RoundBox(hinge + lean * V(x, 0.7f, -0.06f), V(x == 0f ? 0.18f : 0.24f, 0.13f, 0.085f), 0.036f, lean, round, m.seat);
                if (detail > 0 && x != 0f)
                {
                    b.RoundBox(V(x - Mathf.Sign(x) * 0.22f, y + 0.012f, z - 0.17f), V(0.03f, 0.04f, 0.022f), 0.006f, Quaternion.Euler(-20f, 0f, 0f), 1, m.red);
                }
            }
        }

        // ---------------------------------------------------------------- doors

        /// <summary>A door panel from the window down: height under the belt line and how far it stands out.</summary>
        private static readonly Vector2[] DoorProfile =
        {
            new Vector2(0.006f, 0.001f), new Vector2(0.006f, 0.022f), new Vector2(-0.012f, 0.03f), new Vector2(-0.075f, 0.022f), new Vector2(-0.095f, 0.018f),
            new Vector2(-0.15f, 0.02f), new Vector2(-0.163f, 0.03f), new Vector2(-0.165f, 0.066f), new Vector2(-0.178f, 0.07f), new Vector2(-0.205f, 0.062f), new Vector2(-0.235f, 0.024f),
            new Vector2(-0.32f, 0.018f)
        };

        private void Doors()
        {
            VehicleStyle s = cabin.style;
            for (int side = -1; side <= 1; side += 2)
            {
                float line = VehicleModelMeshes.DoorLine(s);
                float front = Mathf.Min(VehicleModelMeshes.FrontDoorEnd(s, cabin.dashFront), cabin.dashBack + 0.1f);
                float rear = s.rearDoors ? VehicleModelMeshes.RearDoorStart(s, cabin.rearZ) : line;
                Side(side, VehicleModelMeshes.FrontDoor(side), line, front, side < 0 ? 0 : 1);
                if (s.rearDoors)
                {
                    Side(side, VehicleModelMeshes.RearDoor(side), rear, line, side < 0 ? 2 : 3);
                }
                // What is behind the last door and in front of the first one is fixed to the car.
                b.SetPart(-1);
                Fixed(side, cabin.rearZ, rear);
                if (cabin.dashFront - front > 0.02f)
                {
                    Fixed(side, front, cabin.dashFront);
                }
            }
            b.SetPart(-1);
        }

        private void Fixed(int side, float from, float to)
        {
            if (to - from < 0.02f)
            {
                return;
            }
            float x = side * (cabin.sideX - 0.004f);
            Vector3[][] rows =
            {
                new[] { V(x, cabin.beltY + 0.006f, from), V(x, cabin.beltY + 0.006f, to) },
                new[] { V(x - side * 0.02f, cabin.beltY, from), V(x - side * 0.02f, cabin.beltY, to) },
                new[] { V(x - side * 0.012f, cabin.floorY, from), V(x - side * 0.012f, cabin.floorY, to) }
            };
            b.Skin(rows, V(0f, cabin.beltY, (from + to) * 0.5f), false, false, m.dashLow);
        }

        private void Side(int side, int part, float from, float to, int window)
        {
            b.SetPart(part);
            float x = side * cabin.sideX;
            float belt = cabin.beltY;
            float floor = cabin.floorY;
            float gap = 0.006f;
            from += gap;
            to -= gap;
            float switchZ = cabin.WindowSwitch(window).z;
            // Four bands: soft upper edge, trim, armrest, lower part with a pocket.
            DoorBand(0, 3, side, x, from, to, switchZ, m.dashTop);
            DoorBand(3, 4, side, x, from, to, switchZ, cheap ? m.dashLow : m.trim);
            DoorBand(4, 10, side, x, from, to, switchZ, cheap ? m.dashLow : m.seat);
            float low = belt + DoorProfile[DoorProfile.Length - 1].x;
            InteriorPaint lower = m.dashLow;
            Vector3[][] rows =
            {
                new[] { V(x - side * 0.024f, belt - 0.235f, from), V(x - side * 0.024f, belt - 0.235f, to) },
                new[] { V(x - side * 0.018f, Mathf.Max(low, floor + 0.14f), from), V(x - side * 0.018f, Mathf.Max(low, floor + 0.14f), to) },
                new[] { V(x - side * 0.014f, floor, from), V(x - side * 0.014f, floor, to) }
            };
            b.Skin(rows, V(0f, belt, (from + to) * 0.5f), false, false, lower);
            // The ends, so an open door is not hollow.
            foreach (float z in new[] { from, to })
            {
                Vector3 a = V(x - side * 0.004f, floor, z);
                Vector3 e = V(x - side * 0.02f, belt, z);
                Vector3[][] end = { new[] { a, V(x - side * 0.02f, floor, z) }, new[] { V(x - side * 0.004f, belt, z), e } };
                b.Skin(end, V(x, belt, z + (z == from ? -1f : 1f)), false, false, lower);
            }
            float middle = (from + to) * 0.5f;
            float length = to - from;
            // Map pocket.
            b.RoundBox(V(x - side * 0.032f, floor + 0.075f, middle), V(0.04f, 0.1f, length * 0.62f), 0.014f, Quaternion.identity, 1, lower.Shade(1.12f));
            if (detail == 0)
            {
                return;
            }
            // Speaker, handle and pull.
            b.Knob(V(x - side * 0.017f, floor + 0.19f, Mathf.Min(to - 0.1f, middle + length * 0.36f)), Quaternion.Euler(0f, side * 90f, 0f), 0.062f, 0.006f, 20, cheap ? m.plastic : m.metal, m.dark.Shade(1.5f));
            float handle = Mathf.Min(switchZ + 0.15f, to - 0.12f);
            b.RoundBox(V(x - side * 0.03f, belt - 0.1f, handle), V(0.014f, 0.022f, 0.1f), 0.006f, Quaternion.identity, 2, cheap ? m.plastic : m.metal);
            b.RoundBox(V(x - side * 0.024f, belt - 0.1f, handle), V(0.012f, 0.04f, 0.125f), 0.005f, Quaternion.identity, 1, m.dark);
            if (!cheap)
            {
                b.RoundBox(V(x - side * 0.04f, belt - 0.163f, switchZ + 0.015f), V(0.075f, 0.006f, 0.15f), 0.003f, Quaternion.identity, 1, top ? m.trim : m.dark);
            }
            if (cabin.level != CabinLevel.Cheap)
            {
                b.LightStrip(new[] { V(x - side * 0.026f, belt - 0.084f, from + 0.04f), V(x - side * 0.026f, belt - 0.084f, middle), V(x - side * 0.026f, belt - 0.084f, to - 0.04f) }, 0.003f, 4);
            }
            if (top && detail > 1)
            {
                Stitches(new[] { V(x - side * 0.031f, belt - 0.02f, from + 0.03f), V(x - side * 0.031f, belt - 0.02f, to - 0.03f) }, 0.0015f);
            }
        }

        private void DoorBand(int first, int last, int side, float x, float from, float to, float armrest, in InteriorPaint paint)
        {
            int slices = detail > 0 ? 9 : 4;
            Vector3[][] rows = new Vector3[last - first + 1][];
            for (int j = first; j <= last; j++)
            {
                rows[j - first] = new Vector3[slices];
                for (int i = 0; i < slices; i++)
                {
                    float z = Mathf.Lerp(from, to, i / (slices - 1f));
                    Vector2 p = DoorProfile[j];
                    // The armrest only stands out where an arm is.
                    float rest = Mathf.Clamp01((armrest + 0.16f - z) / 0.1f);
                    float out_ = j >= 6 && j <= 9 ? Mathf.Lerp(0.022f, p.y, rest) : p.y;
                    rows[j - first][i] = V(x - side * out_, cabin.beltY + p.x, z);
                }
            }
            b.Skin(rows, V(0f, cabin.beltY + 0.2f, (from + to) * 0.5f), false, false, paint);
        }

        // ---------------------------------------------------------------- steering wheel

        /// <summary>Built flat around the origin, the driver's side towards -Z.</summary>
        private void SteeringWheel(InteriorBuilder w)
        {
            float r = cabin.wheelRadius;
            bool flat = cabin.style.shape == VehicleShape.Coupe;
            int points = detail > 1 ? 40 : detail > 0 ? 28 : 16;
            InteriorPaint rim = cheap ? m.plastic : top ? new InteriorPaint(InteriorSurface.Leather, 32, 32, 34, 70) : new InteriorPaint(InteriorSurface.Leather, 38, 39, 41, 50);
            Vector3[] ring = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                float y = Mathf.Sin(a) * r;
                ring[i] = V(Mathf.Cos(a) * r, flat ? Mathf.Max(y, -0.8f * r) : y, 0f);
            }
            w.Tube(ring, cheap ? 0.0135f : 0.0155f, detail > 0 ? 9 : 5, true, rim);
            int round = detail > 0 ? 2 : 1;
            // Hub with the airbag and a plain round badge.
            w.RoundBox(V(0f, 0f, -0.004f), V(cheap ? 0.15f : 0.125f, 0.1f, 0.045f), 0.022f, Quaternion.identity, detail > 1 ? 3 : round, cheap ? m.plastic.Shade(1.25f) : m.dashTop);
            w.Knob(V(0f, 0f, -0.0262f), Quaternion.identity, 0.015f, 0.0015f, 18, m.metal, top ? m.metal : m.plastic.Shade(1.8f));
            // Spokes: left, right and down.
            InteriorPaint spoke = cheap ? m.plastic : m.plastic.Shade(1.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                w.RoundBox(V(side * (r * 0.5f + 0.02f), -0.004f, 0.004f), V(r - 0.035f, 0.052f, 0.02f), 0.009f, Quaternion.identity, 1, spoke);
                w.RoundBox(V(side * 0.085f, 0f, -0.008f), V(0.078f, 0.062f, 0.02f), 0.009f, Quaternion.identity, round, m.dark.Shade(1.7f));
            }
            float bottom = flat ? 0.8f * r : r;
            w.RoundBox(V(0f, -(bottom + 0.04f) * 0.5f, 0.004f), V(0.075f, bottom - 0.04f, 0.02f), 0.009f, Quaternion.identity, 1, spoke);
            if (!cheap)
            {
                w.RoundBox(V(-0.037f, -(bottom + 0.045f) * 0.5f, -0.004f), V(0.005f, bottom - 0.055f, 0.012f), 0.002f, Quaternion.identity, 1, m.metal);
                w.RoundBox(V(0.037f, -(bottom + 0.045f) * 0.5f, -0.004f), V(0.005f, bottom - 0.055f, 0.012f), 0.002f, Quaternion.identity, 1, m.metal);
            }
            if (detail == 0)
            {
                return;
            }
            if (top)
            {
                // A mark at the top of the rim.
                w.Tube(new[] { V(-0.011f, Mathf.Sqrt(r * r - 0.000121f), 0f), V(0.011f, Mathf.Sqrt(r * r - 0.000121f), 0f) }, 0.0163f, 9, false, flat ? m.red : m.metal);
            }
            for (int i = 0; i < CabinControls.All.Length; i++)
            {
                CabinControl control = CabinControls.All[i];
                if (CabinControls.IsOnWheel(control) && CabinControls.Place(cabin, control, out CabinPanel p))
                {
                    WheelButton(w, control, p);
                }
            }
        }

        private void WheelButton(InteriorBuilder w, CabinControl control, CabinPanel p)
        {
            w.RoundBox(p.centre + V(0f, 0f, 0.005f), V(p.size.x * 0.9f, p.size.y * 0.9f, 0.009f), 0.003f, Quaternion.identity, 1, m.plastic.Shade(1.35f));
            Vector3 f = p.centre + V(0f, 0f, -0.0001f);
            const float t = 0.0007f;
            switch (control)
            {
                case CabinControl.VolumeUp:
                case CabinControl.CruiseUp:
                    w.RoundBox(f, V(0.008f, 0.0016f, 0.001f), 0.0004f, Quaternion.identity, 1, m.symbol);
                    w.RoundBox(f, V(0.0016f, 0.008f, 0.001f), 0.0004f, Quaternion.identity, 1, m.symbol);
                    break;
                case CabinControl.VolumeDown:
                case CabinControl.CruiseDown:
                    w.RoundBox(f, V(0.008f, 0.0016f, 0.001f), 0.0004f, Quaternion.identity, 1, m.symbol);
                    break;
                case CabinControl.NextTrack:
                    w.Tube(new[] { f + V(-0.002f, 0.004f, 0f), f + V(0.0025f, 0f, 0f), f + V(-0.002f, -0.004f, 0f) }, t, 3, false, m.symbol);
                    break;
                case CabinControl.PreviousTrack:
                    w.Tube(new[] { f + V(0.002f, 0.004f, 0f), f + V(-0.0025f, 0f, 0f), f + V(0.002f, -0.004f, 0f) }, t, 3, false, m.symbol);
                    break;
                case CabinControl.CruiseCancel:
                    w.Tube(new[] { f + V(-0.003f, 0.003f, 0f), f + V(0.003f, -0.003f, 0f) }, t, 3, false, m.symbol);
                    w.Tube(new[] { f + V(0.003f, 0.003f, 0f), f + V(-0.003f, -0.003f, 0f) }, t, 3, false, m.symbol);
                    break;
                case CabinControl.CruiseSet:
                    w.Tube(Arc(f, Quaternion.identity, 0.0034f, 0f, 360f, 10), t, 3, false, m.symbol);
                    break;
                case CabinControl.CruiseResume:
                    w.Tube(Arc(f, Quaternion.identity, 0.0034f, 40f, 320f, 10), t, 3, false, m.symbol);
                    break;
                case CabinControl.Answer:
                    w.Tube(Arc(f, Quaternion.identity, 0.004f, 180f, 270f, 6), 0.0011f, 4, false, new InteriorPaint(InteriorSurface.Plastic, 60, 200, 90, 30, 0.8f));
                    break;
                default:
                    w.Tube(Arc(f + V(0f, -0.003f, 0f), Quaternion.identity, 0.004f, -60f, 60f, 6), 0.0011f, 4, false, m.red);
                    break;
            }
        }
    }
}
