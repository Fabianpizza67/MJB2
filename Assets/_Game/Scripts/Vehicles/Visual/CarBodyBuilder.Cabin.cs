using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Above the belt line: roof, pillars, the edge under the windows, rails and the light bar. Everything lies against the glass.</summary>
    public sealed partial class CarBodyBuilder
    {
        private const float RoofDrop = 0.05f;
        private const float OffGlass = 0.007f;
        /// <summary>The edge of the roof: this much over the glass.</summary>
        private const float RoofEdge = 0.026f;
        /// <summary>The rounding between the roof and the side of the car.</summary>
        private const float RoofRound = 0.016f;
        private const float FrontCorner = 0.04f;
        /// <summary>The pillars inside stand this much outside the glass at the roof; the ones outside go round them.</summary>
        private const float PillarOut = 0.026f;
        /// <summary>How far the corner behind stands out at the roof (over the pillar inside), and at its foot, where it has to end on the body.</summary>
        private const float RearCorner = 0.045f;
        private const float RearFoot = 0.014f;
        private static readonly float[][] RoofAlong =
        {
            new[] { 0f, 0.15f, 0.85f, 1f },
            new[] { 0f, 0.1f, 0.5f, 0.9f, 1f },
            new[] { 0f, 0.05f, 0.14f, 0.3f, 0.5f, 0.7f, 0.86f, 0.95f, 1f }
        };
        private static readonly float[][] RoofAcross =
        {
            new[] { 0.65f, 1f },
            new[] { 0.4f, 0.85f, 1f },
            new[] { 0f, 0.3f, 0.55f, 0.75f, 0.9f, 1f }
        };

        private bool Coupe => s.shape == VehicleShape.Coupe;
        private float RoofX => s.halfWidth - s.cabinInset;
        /// <summary>The corners of the glass.</summary>
        private float GlassBottomX => s.halfWidth - 0.05f;
        private float GlassTopX => RoofX - 0.03f;
        private float GlassTopY => s.roofY - RoofDrop;

        /// <summary>The outer side of the pillars at the roof. The roof ends exactly there, so both are one surface.</summary>
        private float PillarX => GlassTopX + OffGlass + PillarOut;
        private float RoofRear => s.roofRearZ - RearCorner;
        private float RoofFront => s.roofFrontZ + FrontCorner;

        private Vector3 RoofPoint(float f, float t)
        {
            float ends = 1f - Mathf.Pow(Mathf.Abs(2f * t - 1f), 5f);
            float sides = 1f - Mathf.Pow(Mathf.Abs(f), 3.2f);
            return new Vector3(f * (PillarX - RoofRound), GlassTopY + RoofEdge + (RoofDrop - RoofEdge) * ends * sides, Mathf.Lerp(RoofRear + RoofRound, RoofFront - RoofRound, t));
        }

        private void Roof()
        {
            float[] along = RoofAlong[(int)detail];
            float[] over = Mirrored(RoofAcross[(int)detail]);
            for (int i = 0; i + 1 < along.Length; i++)
            {
                for (int k = 0; k + 1 < over.Length; k++)
                {
                    b.Face(RoofPoint(over[k], along[i]), RoofPoint(over[k], along[i + 1]), RoofPoint(over[k + 1], along[i + 1]), RoofPoint(over[k + 1], along[i]), Vector3.up, paint);
                }
            }
            // Round over the edge and down to where the pillars start, in the colour of the car.
            float top = GlassTopY + RoofEdge;
            float low = top - RoofRound * 0.7f;
            RoofBand(RoofRound, top, 0.004f, low, 0.5f);
            RoofBand(0.004f, low, 0f, GlassTopY - 0.006f, 0f);
        }

        /// <summary>One band all around the roof, between two heights; the insets are measured from the outer side of the pillars.</summary>
        private void RoofBand(float insetHigh, float high, float insetLow, float low, float up)
        {
            Vector3 Corner(int side, int end, float inset, float y)
            {
                return new Vector3(side * (PillarX - inset), y, end > 0 ? RoofFront - inset : RoofRear + inset);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Face(Corner(side, -1, insetHigh, high), Corner(side, 1, insetHigh, high), Corner(side, 1, insetLow, low), Corner(side, -1, insetLow, low), new Vector3(side, up, 0f), paint);
                b.Face(Corner(-1, side, insetHigh, high), Corner(1, side, insetHigh, high), Corner(1, side, insetLow, low), Corner(-1, side, insetLow, low), new Vector3(0f, up, side), paint);
            }
        }

        private void Cabin()
        {
            b.Region = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                // The lip between the edge of the roof and the window. It lies under the edge: from the side only the roof itself is seen.
                float edge = GlassTopY - 0.006f;
                float foot = GlassTopY - 0.012f;
                b.Face(new Vector3(side * PillarX, edge, RoofRear), new Vector3(side * PillarX, edge, RoofFront), new Vector3(side * (GlassTopX + 0.006f), foot, s.roofFrontZ),
                    new Vector3(side * (GlassTopX + 0.006f), foot, s.roofRearZ), new Vector3(side, -1f, 0f), Trim);
                float end = side > 0 ? s.roofFrontZ : s.roofRearZ;
                b.Face(new Vector3(-PillarX, edge, side > 0 ? RoofFront : RoofRear), new Vector3(PillarX, edge, side > 0 ? RoofFront : RoofRear), new Vector3(GlassTopX + 0.006f, foot, end + side * 0.004f),
                    new Vector3(-GlassTopX - 0.006f, foot, end + side * 0.004f), new Vector3(0f, -0.5f, side), Trim);
                Belt(side);
                Pillars(side);
                if (c.roofRails && detail != CarDetail.Far)
                {
                    float x = side * RoofX * 0.86f;
                    b.Box(new Vector3(x - 0.015f, s.roofY - 0.03f, s.roofRearZ + 0.25f), new Vector3(x + 0.015f, s.roofY + 0.02f, s.roofFrontZ - 0.2f),
                        detail == CarDetail.High ? TrimLight : Trim);
                }
            }
            Cowl();
            if (s.lightBar)
            {
                LightBar();
            }
            if (s.shape != VehicleShape.Sedan && !Coupe)
            {
                RearLip();
            }
        }

        /// <summary>A small lip over the rear window of a car with a tailgate.</summary>
        private void RearLip()
        {
            float z0 = RoofRear - 0.02f;
            float z1 = s.roofRearZ + 0.02f;
            float x0 = RoofX - 0.05f;
            float x1 = RoofX - 0.02f;
            float y = GlassTopY + RoofEdge - 0.002f;
            b.Hexahedron(new Vector3(-x0, y - 0.014f, z0), new Vector3(x0, y - 0.014f, z0), new Vector3(x1, y - 0.03f, z1), new Vector3(-x1, y - 0.03f, z1),
                new Vector3(-x0, y, z0), new Vector3(x0, y, z0), new Vector3(x1, y + 0.004f, z1), new Vector3(-x1, y + 0.004f, z1), paint);
        }

        /// <summary>From the upper edge of the side to the foot of the windows.</summary>
        private void Belt(int side)
        {
            Color32 colour = Coupe ? paint : detail == CarDetail.High ? Chrome : Trim;
            float foot = side * (GlassBottomX - 0.004f);
            b.Region = (byte)(side < 0 ? 3 : 4);
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float za = cuts[i];
                float zb = cuts[i + 1];
                if (za < s.rearGlassBottomZ - 0.005f || zb > s.windshieldBottomZ + 0.005f)
                {
                    continue;
                }
                b.SetPart(DoorAt(side, (za + zb) * 0.5f));
                b.Face(new Vector3(side * c.HalfWidth(1f, za), c.Top(za), za), new Vector3(side * c.HalfWidth(1f, zb), c.Top(zb), zb), new Vector3(foot, Foot(zb), zb),
                    new Vector3(foot, Foot(za), za), new Vector3(side * 0.2f, 1f, 0f), colour);
            }
            b.SetPart(-1);
            b.Region = 0;
        }

        /// <summary>The foot of the window, but never down in a wheel arch (low cars).</summary>
        private float Foot(float z)
        {
            return c.InArch(z) ? Mathf.Max(s.beltY, c.ArchY(z) + 0.015f) : s.beltY;
        }

        /// <summary>A point on the plane of the side windows: t from the belt to the roof, between a place at the belt and one at the roof.</summary>
        private Vector3 OnGlass(int side, float bottomZ, float topZ, float t, float off)
        {
            Vector3 low = new Vector3(side * GlassBottomX, s.beltY, bottomZ);
            Vector3 high = new Vector3(side * GlassTopX, GlassTopY, topZ);
            // Low cars: not down into the wheel arch.
            t = Mathf.Max(t, (Foot(bottomZ) - s.beltY) / (GlassTopY - s.beltY));
            return Vector3.Lerp(low, high, t) + new Vector3(side * (off + PillarOut * t), -off * 0.3f * t, 0f);
        }

        private void Strip(int side, float bottomA, float bottomB, float topA, float topB, float off, Color32 colour)
        {
            b.Face(OnGlass(side, bottomA, topA, 0f, off), OnGlass(side, bottomA, topA, 1f, off), OnGlass(side, bottomB, topB, 1f, off), OnGlass(side, bottomB, topB, 0f, off),
                new Vector3(side, 0.2f, 0f), colour);
        }

        private void Pillars(int side)
        {
            float wb = s.windshieldBottomZ;
            float wt = s.roofFrontZ;
            float rb = s.rearGlassBottomZ;
            float rt = s.roofRearZ;
            // In front: over the edge of the windscreen and the side window.
            Strip(side, wb + FrontCorner, wb - 0.13f, wt + FrontCorner, wt - 0.085f, OffGlass, Coupe ? Dark : paint);
            EndStrip(side, wb, wt, 1, 0.075f, Coupe ? Dark : paint);
            // Behind: as wide as the shape wants.
            float low;
            float high;
            switch (s.shape)
            {
                case VehicleShape.Sedan: low = 0.36f; high = 0.16f; break;
                case VehicleShape.Coupe: low = 0.5f; high = 0.12f; break;
                case VehicleShape.Hatchback: low = 0.26f; high = 0.2f; break;
                default: low = 0.16f; high = 0.1f; break;
            }
            Strip(side, rb - RearFoot, rb + low, rt - RearCorner, rt + high, OffGlass, paint);
            EndStrip(side, rb, rt, -1, 0.08f, paint);
            if (Coupe)
            {
                return;
            }
            // Between the doors: dark, so the windows look like one band.
            float line = VehicleModelMeshes.DoorLine(s);
            float top = Mathf.Lerp(wt, rt, Mathf.InverseLerp(wb, rb, line));
            Strip(side, line - 0.045f, line + 0.045f, top - 0.04f, top + 0.04f, OffGlass * 0.7f, Trim);
            if (s.shape == VehicleShape.Estate || s.shape == VehicleShape.Suv)
            {
                float behind = Mathf.Min(VehicleModelMeshes.RearDoorStart(s, rearFront), s.rearAxleZ + 0.2f);
                Strip(side, behind - 0.05f, behind + 0.05f, behind - 0.04f, behind + 0.06f, OffGlass * 0.7f, s.shape == VehicleShape.Suv ? paint : Trim);
            }
        }

        /// <summary>The part of a pillar that lies on the windscreen or the rear window.</summary>
        private void EndStrip(int side, float bottomZ, float topZ, int dir, float wide, Color32 colour)
        {
            Vector3 off = new Vector3(0f, OffGlass, dir * OffGlass);
            // At the roof it stays under the edge.
            Vector3 high = new Vector3(0f, -0.004f, dir * OffGlass);
            // The corner stands out over the pillar inside; the side strip starts at the same line.
            float corner = dir * (dir > 0 ? FrontCorner : RearCorner);
            float foot = dir * (dir > 0 ? FrontCorner : RearFoot);
            b.Face(new Vector3(side * (GlassBottomX + OffGlass), s.beltY, bottomZ + foot), new Vector3(side * (GlassTopX + OffGlass + PillarOut), GlassTopY - OffGlass * 0.3f, topZ + corner),
                new Vector3(side * (GlassTopX - wide), GlassTopY, topZ) + high, new Vector3(side * (GlassBottomX - wide), s.beltY, bottomZ) + off, new Vector3(0f, 0.5f, dir), colour);
        }

        /// <summary>The dark strip at the foot of the windscreen where the wipers lie.</summary>
        private void Cowl()
        {
            if (detail == CarDetail.Far)
            {
                // A far car has no interior: a dark lid behind the windows keeps the road from showing through.
                float lid = s.beltY - 0.01f;
                b.Face(new Vector3(-GlassBottomX, lid, s.rearGlassBottomZ), new Vector3(GlassBottomX, lid, s.rearGlassBottomZ), new Vector3(GlassBottomX, lid, s.windshieldBottomZ),
                    new Vector3(-GlassBottomX, lid, s.windshieldBottomZ), Vector3.up, Dark);
                return;
            }
            float z = s.windshieldBottomZ;
            float x = GlassBottomX - 0.04f;
            float y = Mathf.Max(c.HoodY(0f, z + 0.06f), s.beltY) + 0.006f;
            b.Face(new Vector3(-x, s.beltY + 0.004f, z + 0.002f), new Vector3(x, s.beltY + 0.004f, z + 0.002f), new Vector3(x, y, z + 0.06f), new Vector3(-x, y, z + 0.06f), Vector3.up, Trim);
        }

        private void LightBar()
        {
            float z0 = s.roofFrontZ - 0.48f;
            float z1 = s.roofFrontZ - 0.22f;
            float y = s.roofY;
            b.Box(new Vector3(-0.56f, y - 0.02f, z0), new Vector3(0.56f, y + 0.035f, z1), Trim);
            Color32 off = new Color32(30, 52, 120, 255);
            b.Box(new Vector3(-0.54f, y + 0.035f, z0 + 0.02f), new Vector3(-0.1f, y + 0.11f, z1 - 0.02f), off, false);
            b.Box(new Vector3(0.1f, y + 0.035f, z0 + 0.02f), new Vector3(0.54f, y + 0.11f, z1 - 0.02f), off, false);
            b.Box(new Vector3(-0.1f, y + 0.035f, z0 + 0.03f), new Vector3(0.1f, y + 0.1f, z1 - 0.03f), new Color32(210, 212, 214, 200), false);
        }
    }
}
