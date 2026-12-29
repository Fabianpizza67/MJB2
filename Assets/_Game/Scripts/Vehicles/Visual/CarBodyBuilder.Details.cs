using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What sits on the skin: grille, badges, door lines, handles, mirrors, exhausts, spoiler, plastic round the arches and the police stripes.</summary>
    public sealed partial class CarBodyBuilder
    {
        private static readonly Color32 PoliceBlue = new Color32(26, 52, 150, 220);
        private static readonly Color32 PoliceOrange = new Color32(230, 110, 20, 220);
        private const float LineWidth = 0.006f;

        private bool High => detail == CarDetail.High;

        private void Details()
        {
            Color32 line = CarMeshBuilder.Shade(paint, 0.35f, 40);
            b.Region = 1;
            Openings();
            b.Region = 2;
            if (Coupe)
            {
                b.SetPart(VehicleLooseParts.RearBumper);
                Patch(-1, -0.7f, 0.7f, 0.1f, 0.36f, 0f, 0.006f, 12, 4, Dark);
                b.SetPart(-1);
            }
            b.Region = 1;
            CarLampMeshes.AddUnlit(b, c, detail, 1);
            b.Region = 2;
            CarLampMeshes.AddUnlit(b, c, detail, -1);
            b.Region = 0;
            Kit();
            for (int side = -1; side <= 1; side += 2)
            {
                b.Region = (byte)(side < 0 ? 3 : 4);
                Mirror(side);
                if (c.cladding || High)
                {
                    ArchLip(side, s.frontAxleZ);
                    ArchLip(side, s.rearAxleZ);
                }
                if (s.police || s.ambulance)
                {
                    Livery(side);
                }
                if (detail == CarDetail.Far)
                {
                    continue;
                }
                DoorLines(side, line);
                Handles(side);
                if (Coupe)
                {
                    // Air for the engine behind the seats.
                    float z = s.rearAxleZ + c.archRadius;
                    SideQuad(side, z + 0.03f, z + 0.16f, 0.2f, 0.62f, 0.004f, Dark);
                }
            }
            b.Region = 0;
            if (CarDetail.Far == detail)
            {
                CarWheelBuilder.AddFar(b, s);
                return;
            }
            Exhausts();
            if (High)
            {
                b.Region = 1;
                HoodLines(line);
                CarBadges.Add(b, c, 1);
                b.Region = 2;
                b.SetPart(VehicleLooseParts.Boot);
                CarBadges.Add(b, c, -1);
                b.SetPart(-1);
                b.Region = 0;
            }
        }

        /// <summary>A piece of the nose (dir 1) or the tail (dir -1), lifted a little off the skin.</summary>
        private void Patch(int dir, float f0, float f1, float v0, float v1, float slant, float off, int across, int up, Color32 colour)
        {
            CarLampMeshes.Patch(b, c, dir, f0, f1, v0, v1, slant, High ? off : off + CarLampMeshes.CoarseLift, High ? across : Mathf.Max(1, across / 2), High ? up : 2, colour);
        }

        // ---------------------------------------------------------------- nose

        private void Openings()
        {
            b.SetPart(VehicleLooseParts.FrontBumper);
            if (c.face == CarFace.Split)
            {
                Patch(1, -0.2f, 0.2f, 0.06f, 0.3f, 0f, 0.006f, 6, 4, Dark);
                Patch(1, 0.3f, 0.86f, 0.12f, 0.48f, 0f, 0.006f, 8, 4, Dark);
                Patch(1, -0.86f, -0.3f, 0.12f, 0.48f, 0f, 0.006f, 8, 4, Dark);
                if (High)
                {
                    Patch(1, 0.3f, 0.86f, 0.28f, 0.31f, 0f, 0.012f, 4, 1, TrimLight);
                    Patch(1, -0.86f, -0.3f, 0.28f, 0.31f, 0f, 0.012f, 4, 1, TrimLight);
                }
                b.SetPart(-1);
                return;
            }
            bool closed = c.face == CarFace.Closed;
            Patch(1, closed ? -0.5f : -0.66f, closed ? 0.5f : 0.66f, 0.08f, closed ? 0.2f : 0.36f, 0f, 0.006f, 12, 4, Dark);
            if (High && !closed)
            {
                Patch(1, 0.72f, 0.88f, 0.16f, 0.3f, 0f, 0.006f, 4, 2, Dark);
                Patch(1, -0.88f, -0.72f, 0.16f, 0.3f, 0f, 0.006f, 4, 2, Dark);
            }
            b.SetPart(-1);
            float half;
            float v0;
            float v1;
            switch (c.face)
            {
                case CarFace.Bars: half = 0.46f; v0 = 0.56f; v1 = 0.84f; break;
                case CarFace.Tall: half = 0.44f; v0 = 0.5f; v1 = 0.9f; break;
                case CarFace.Slot: half = 0.5f; v0 = 0.66f; v1 = 0.76f; break;
                default: return;
            }
            Patch(1, -half, half, v0, v1, 0f, 0.005f, 8, 3, Dark);
            if (!High)
            {
                return;
            }
            // A bright edge, and bars inside it.
            Patch(1, -half - 0.015f, half + 0.015f, v1, v1 + 0.02f, 0f, 0.012f, 6, 1, Chrome);
            Patch(1, -half - 0.015f, half + 0.015f, v0 - 0.02f, v0, 0f, 0.012f, 6, 1, Chrome);
            if (c.face == CarFace.Bars)
            {
                for (int i = 1; i <= 3; i++)
                {
                    float v = Mathf.Lerp(v0, v1, i / 4f);
                    Patch(1, -half, half, v - 0.012f, v + 0.012f, 0f, 0.011f, 6, 1, TrimLight);
                }
            }
            else if (c.face == CarFace.Tall)
            {
                for (int i = -6; i <= 6; i++)
                {
                    float f = i * half / 7f;
                    Patch(1, f - 0.008f, f + 0.008f, v0, v1, 0f, 0.011f, 1, 2, TrimLight);
                }
            }
        }

        private void HoodLines(Color32 line)
        {
            Vector3 up = new Vector3(0f, 0.003f, 0f);
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                if (cuts[i] < s.windshieldBottomZ - 0.005f || cuts[i + 1] > c.noseTopZ + 0.005f)
                {
                    continue;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    float f0 = side * (LidEdge - 0.005f);
                    float f1 = side * (LidEdge + 0.005f);
                    b.Face(TopPoint(1, f0, cuts[i]) + up, TopPoint(1, f0, cuts[i + 1]) + up, TopPoint(1, f1, cuts[i + 1]) + up, TopPoint(1, f1, cuts[i]) + up, Vector3.up, line);
                }
            }
        }

        // ---------------------------------------------------------------- sides

        /// <summary>A piece of the side between two places along the car and two heights (0 sill, 1 belt).</summary>
        private void SideQuad(int side, float za, float zb, float v0, float v1, float off, Color32 colour)
        {
            Vector3 out1 = new Vector3(side * off, 0f, 0f);
            bool arch = c.InArch((za + zb) * 0.5f);
            b.Face(SidePoint(side, za, v0, arch) + out1, SidePoint(side, za, v1, arch) + out1, SidePoint(side, zb, v1, arch) + out1, SidePoint(side, zb, v0, arch) + out1,
                new Vector3(side, 0.1f, 0f), colour);
        }

        private void DoorLines(int side, Color32 line)
        {
            float doorLine = VehicleModelMeshes.DoorLine(s);
            b.SetPart(VehicleModelMeshes.FrontDoor(side));
            UpLine(side, doorLine + LineWidth, line);
            UpLine(side, VehicleModelMeshes.FrontDoorEnd(s, hoodRear) - LineWidth, line);
            if (s.rearDoors)
            {
                b.SetPart(VehicleModelMeshes.RearDoor(side));
                UpLine(side, VehicleModelMeshes.RearDoorStart(s, rearFront) + LineWidth, line);
            }
            b.SetPart(-1);
        }

        private void UpLine(int side, float z, Color32 colour)
        {
            float width = High ? LineWidth * 0.6f : LineWidth;
            for (int r = 1; r + 1 < rows.Length; r++)
            {
                if (rows[r] >= SillTop - 0.001f)
                {
                    SideQuad(side, z - width, z + width, rows[r], rows[r + 1], 0.0025f, colour);
                }
            }
        }

        private void Handles(int side)
        {
            float line = VehicleModelMeshes.DoorLine(s);
            b.SetPart(VehicleModelMeshes.FrontDoor(side));
            Handle(side, line + 0.16f);
            if (s.rearDoors)
            {
                b.SetPart(VehicleModelMeshes.RearDoor(side));
                Handle(side, Mathf.Min(VehicleModelMeshes.RearDoorStart(s, rearFront) + 0.17f, line - 0.15f));
            }
            b.SetPart(-1);
        }

        private void Handle(int side, float z)
        {
            float y = Mathf.Lerp(s.bottomY, s.beltY, 0.87f);
            float x = c.HalfWidth(c.V(y, z), z);
            float x0 = side * (x - 0.01f);
            float x1 = side * (x + 0.02f);
            Color32 colour = High ? s.paintGloss == 255 ? Chrome : paint : Trim;
            b.Box(new Vector3(Mathf.Min(x0, x1), y - 0.012f, z - 0.085f), new Vector3(Mathf.Max(x0, x1), y + 0.012f, z + 0.085f), colour, High);
            if (High)
            {
                b.Face(new Vector3(side * (x + 0.002f), y - 0.03f, z - 0.06f), new Vector3(side * (x + 0.002f), y + 0.004f, z - 0.06f), new Vector3(side * (x + 0.002f), y + 0.004f, z + 0.06f),
                    new Vector3(side * (x + 0.002f), y - 0.03f, z + 0.06f), new Vector3(side, 0f, 0f), Trim);
            }
        }

        /// <summary>The housing of a side mirror on its arm; the glass in it is drawn separately for who sits in the car.</summary>
        private void Mirror(int side)
        {
            b.SetPart(side < 0 ? VehicleLooseParts.MirrorLeft : VehicleLooseParts.MirrorRight);
            if (s.shape == VehicleShape.Semi)
            {
                TallMirror(side);
                b.SetPart(-1);
                return;
            }
            float back = s.windshieldBottomZ - 0.18f;
            float x0 = side * (s.halfWidth + 0.012f);
            float x1 = side * (s.halfWidth + 0.198f);
            float y0 = s.beltY + 0.04f;
            float y1 = s.beltY + 0.163f;
            Color32 colour = Coupe || s.police ? Trim : paint;
            float depth = detail == CarDetail.Far ? 0.1f : 0.13f;
            float pinch = detail == CarDetail.Far ? 0f : 0.028f;
            float lo = Mathf.Min(x0, x1);
            float hi = Mathf.Max(x0, x1);
            b.Hexahedron(new Vector3(lo, y0, back), new Vector3(hi, y0, back), new Vector3(hi - pinch, y0 + pinch * 0.6f, back + depth), new Vector3(lo + pinch, y0 + pinch * 0.6f, back + depth),
                new Vector3(lo, y1, back), new Vector3(hi, y1, back), new Vector3(hi - pinch, y1 - pinch, back + depth), new Vector3(lo + pinch, y1 - pinch, back + depth), colour);
            if (detail != CarDetail.Far)
            {
                float a = side * (s.halfWidth - 0.06f);
                float e = side * (s.halfWidth + 0.05f);
                b.Box(new Vector3(Mathf.Min(a, e), y0 - 0.035f, back + 0.03f), new Vector3(Mathf.Max(a, e), y0 + 0.02f, back + 0.1f), Trim);
            }
            b.SetPart(-1);
        }

        /// <summary>The tall mirror of a truck, on two arms.</summary>
        private void TallMirror(int side)
        {
            float back = s.windshieldBottomZ - 0.18f;
            float a = side * (s.halfWidth + 0.03f);
            float e = side * (s.halfWidth + 0.27f);
            float y0 = s.beltY + VehicleModelMeshes.TruckMirrorLow - 0.025f;
            float y1 = s.beltY + VehicleModelMeshes.TruckMirrorHigh + 0.025f;
            b.Box(new Vector3(Mathf.Min(a, e), y0, back), new Vector3(Mathf.Max(a, e), y1, back + 0.09f), Trim);
            if (detail == CarDetail.Far)
            {
                return;
            }
            float door = side * (s.halfWidth - 0.12f);
            for (int i = 0; i < 2; i++)
            {
                float y = i == 0 ? y0 + 0.04f : y1 - 0.08f;
                b.Box(new Vector3(Mathf.Min(door, a), y, back + 0.03f), new Vector3(Mathf.Max(door, a), y + 0.03f, back + 0.06f), Trim);
            }
        }

        private void ArchLip(int side, float axle)
        {
            int pieces = High ? 14 : detail == CarDetail.Simple ? 6 : 4;
            float wide = c.cladding ? 0.06f : 0.02f;
            Color32 colour = c.cladding ? Trim : CarMeshBuilder.Shade(paint, 0.82f, paint.a);
            Vector3 lift = new Vector3(side * 0.006f, 0f, 0f);
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * Mathf.PI / pieces;
                float a1 = (i + 1) * Mathf.PI / pieces;
                // Tagged with the door it runs over, so it leaves with that door.
                b.SetPart(DoorAt(side, axle - Mathf.Cos((a0 + a1) * 0.5f) * (c.archRadius + wide * 0.5f)));
                b.Face(Arc(side, axle, a0, 0f) + lift, Arc(side, axle, a0, wide) + lift, Arc(side, axle, a1, wide) + lift, Arc(side, axle, a1, 0f) + lift, new Vector3(side, 0f, 0f), colour);
            }
            b.SetPart(-1);
        }

        private Vector3 Arc(int side, float axle, float angle, float wider)
        {
            float r = c.archRadius + wider;
            float z = axle - Mathf.Cos(angle) * r;
            float y = Mathf.Min(s.wheelRadius + Mathf.Sin(angle) * r, c.Top(z));
            return new Vector3(side * c.HalfWidth(c.V(y, z), z), y, z);
        }

        // ---------------------------------------------------------------- tail

        private void Exhausts()
        {
            if (c.exhausts == 0)
            {
                return;
            }
            b.Region = 2;
            b.SetPart(VehicleLooseParts.RearBumper);
            float y = s.bottomY + 0.05f;
            for (int i = 0; i < c.exhausts; i++)
            {
                float side = c.exhausts == 1 ? -1f : i < (c.exhausts + 1) / 2 ? -1f : 1f;
                float x = side * (c.exhausts > 2 ? 0.3f + i % 2 * 0.11f : s.halfWidth * 0.58f);
                Pipe(new Vector3(x, y, c.End(-1, x / s.halfWidth, 0.1f).z), (c.exhausts > 2 ? 0.045f : 0.035f) * (1f + 0.35f * s.tuned[TuningPart.Exhaust]));
            }
            b.SetPart(-1);
            b.Region = 0;
        }

        private void Pipe(Vector3 at, float radius)
        {
            int sides = High ? 12 : 6;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * radius;
                Vector3 p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * radius;
                Vector3 back = at + new Vector3(0f, 0f, -0.02f);
                Vector3 front = at + new Vector3(0f, 0f, 0.1f);
                b.Face(back + p0, back + p1, front + p1, front + p0, p0 + p1, Chrome);
                b.Tri(back + new Vector3(0f, 0f, 0.002f), back + p0 * 0.8f, back + p1 * 0.8f, Vector3.back, Dark);
                b.Face(back + p0, back + p1, back + p1 * 0.8f, back + p0 * 0.8f, Vector3.back, Chrome);
            }
        }

        // ---------------------------------------------------------------- police

        /// <summary>Slanted blue and orange blocks on the doors and a blue line along the whole car, cut where the doors are cut.</summary>
        private void Livery(int side)
        {
            const float off = 0.004f;
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float middle = (cuts[i] + cuts[i + 1]) * 0.5f;
                b.SetPart(DoorAt(side, middle));
                SideQuad(side, cuts[i], cuts[i + 1], 0.9f, 0.96f, off, s.ambulance ? AmbulanceBox.Blue : PoliceBlue);
            }
            float back = Mathf.Max(VehicleModelMeshes.RearDoorStart(s, rearFront), s.rearAxleZ + c.archRadius) + 0.02f;
            float line = VehicleModelMeshes.DoorLine(s);
            float front = Mathf.Min(VehicleModelMeshes.FrontDoorEnd(s, hoodRear), s.frontAxleZ - c.archRadius) - 0.02f;
            // An ambulance has no back doors in its sides.
            Blocks(side, s.ambulance ? -1 : VehicleModelMeshes.RearDoor(side), back, line - 0.015f, off);
            Blocks(side, VehicleModelMeshes.FrontDoor(side), line + 0.015f, front, off);
            b.SetPart(-1);
        }

        private void Blocks(int side, int part, float from, float to, float off)
        {
            const float slant = 0.16f;
            const float v0 = 0.3f;
            const float v1 = 0.74f;
            b.SetPart(part);
            int count = Mathf.Max(2, Mathf.RoundToInt((to - from) / 0.2f));
            float step = (to - from + slant) / count;
            Vector3 lift = new Vector3(side * off, 0f, 0f);
            for (int i = 0; i < count; i += 2)
            {
                float z = from - slant + i * step;
                Color32 colour = s.ambulance ? (i & 2) == 0 ? AmbulanceBox.Blue : AmbulanceBox.Red : (i & 2) == 0 ? PoliceBlue : PoliceOrange;
                b.Face(SidePoint(side, Mathf.Clamp(z, from, to), v0, false) + lift, SidePoint(side, Mathf.Clamp(z + slant, from, to), v1, false) + lift,
                    SidePoint(side, Mathf.Clamp(z + slant + step, from, to), v1, false) + lift, SidePoint(side, Mathf.Clamp(z + step, from, to), v0, false) + lift, new Vector3(side, 0f, 0f), colour);
            }
        }
    }
}
