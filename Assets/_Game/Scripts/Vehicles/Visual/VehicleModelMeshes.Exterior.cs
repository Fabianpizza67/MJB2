using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The outside of a car: hood, bumpers, boot, sides with doors, mirrors, roof. Every piece that can come off is tagged with its part.</summary>
    public sealed partial class VehicleModelMeshes
    {
        private const int FaceVertices = 4;
        /// <summary>A solid without a bottom: five faces, the top first and the back second.</summary>
        private const int SolidVertices = 5 * FaceVertices;
        private static readonly Color32 Steel = new Color32(96, 98, 102, 120);

        private static void BuildExterior(CarMeshBuilder b, VehicleStyle s, Color32 paint)
        {
            float hl = s.halfLength;
            float hw = s.halfWidth;
            float bevel = 0.07f;
            float hoodRear = s.windshieldBottomZ - 0.04f;
            float rearFront = Mathf.Max(s.rearGlassBottomZ, -hl + 0.24f);
            Color32 dark = CarMeshBuilder.Shade(paint, 0.82f, paint.a);

            // Hood and front: the top slopes down to the nose, the nose leans back a little.
            b.Region = 1;
            b.Hexahedron(
                new Vector3(-hw, s.bottomY, hoodRear), new Vector3(hw, s.bottomY, hoodRear), new Vector3(hw, s.bottomY, hl - 0.12f), new Vector3(-hw, s.bottomY, hl - 0.12f),
                new Vector3(-hw + bevel, s.beltY, hoodRear), new Vector3(hw - bevel, s.beltY, hoodRear), new Vector3(hw - bevel * 1.5f, s.hoodFrontY, hl - 0.22f),
                new Vector3(-hw + bevel * 1.5f, s.hoodFrontY, hl - 0.22f), paint, false);
            b.TagFrom(b.VertexCount - SolidVertices, FaceVertices, VehicleLooseParts.Hood);
            EngineBay(b, s, hoodRear);
            // Front bumper and grille.
            b.SetPart(VehicleLooseParts.FrontBumper);
            b.Box(new Vector3(-hw + 0.03f, s.bottomY - 0.04f, hl - 0.16f), new Vector3(hw - 0.03f, s.bottomY + 0.26f, hl), s.police ? paint : Trim);
            if (s.electric)
            {
                b.Quad(new Vector3(-hw * 0.4f, s.bottomY + 0.04f, hl + 0.002f), new Vector3(-hw * 0.4f, s.bottomY + 0.12f, hl + 0.002f),
                    new Vector3(hw * 0.4f, s.bottomY + 0.12f, hl + 0.002f), new Vector3(hw * 0.4f, s.bottomY + 0.04f, hl + 0.002f), Grille);
            }
            b.SetPart(-1);
            // The steel beam behind it, seen when the bumper is gone.
            b.Box(new Vector3(-hw + 0.2f, s.bottomY + 0.06f, hl - 0.15f), new Vector3(hw - 0.2f, s.bottomY + 0.18f, hl - 0.06f), Steel);
            if (!s.electric)
            {
                b.Quad(new Vector3(-hw * 0.45f, s.bottomY + 0.3f, hl - 0.13f), new Vector3(-hw * 0.45f, s.hoodFrontY - 0.08f, hl - 0.2f),
                    new Vector3(hw * 0.45f, s.hoodFrontY - 0.08f, hl - 0.2f), new Vector3(hw * 0.45f, s.bottomY + 0.3f, hl - 0.13f), Grille);
            }

            // Rear: boot (sedan, coupe) or the lower tailgate (hatchback, estate, SUV).
            b.Region = 2;
            b.Hexahedron(
                new Vector3(-hw, s.bottomY, -hl + 0.12f), new Vector3(hw, s.bottomY, -hl + 0.12f), new Vector3(hw, s.bottomY, rearFront), new Vector3(-hw, s.bottomY, rearFront),
                new Vector3(-hw + bevel * 1.3f, s.trunkY - 0.03f, -hl + 0.16f), new Vector3(hw - bevel * 1.3f, s.trunkY - 0.03f, -hl + 0.16f),
                new Vector3(hw - bevel, s.trunkY, rearFront), new Vector3(-hw + bevel, s.trunkY, rearFront), paint, false);
            // The lid: the top and the back of it.
            b.TagFrom(b.VertexCount - SolidVertices, FaceVertices * 2, VehicleLooseParts.Boot);
            BootSpace(b, s, rearFront);
            b.SetPart(VehicleLooseParts.RearBumper);
            b.Box(new Vector3(-hw + 0.03f, s.bottomY - 0.04f, -hl), new Vector3(hw - 0.03f, s.bottomY + 0.24f, -hl + 0.16f), s.police ? paint : Trim);
            b.SetPart(-1);
            b.Box(new Vector3(-hw + 0.2f, s.bottomY + 0.06f, -hl + 0.06f), new Vector3(hw - 0.2f, s.bottomY + 0.18f, -hl + 0.15f), Steel);
            if (s.spoiler)
            {
                b.SetPart(VehicleLooseParts.Boot);
                b.Box(new Vector3(-hw + 0.15f, s.trunkY + 0.16f, -hl + 0.12f), new Vector3(hw - 0.15f, s.trunkY + 0.2f, -hl + 0.42f), Trim);
                b.Box(new Vector3(-hw + 0.35f, s.trunkY - 0.02f, -hl + 0.24f), new Vector3(-hw + 0.4f, s.trunkY + 0.17f, -hl + 0.3f), Trim);
                b.Box(new Vector3(hw - 0.4f, s.trunkY - 0.02f, -hl + 0.24f), new Vector3(hw - 0.35f, s.trunkY + 0.17f, -hl + 0.3f), Trim);
                b.SetPart(-1);
            }

            // Sides along the cabin (doors), with a dark sill and a dark inner trim seen from inside.
            for (int side = -1; side <= 1; side += 2)
            {
                b.Region = (byte)(side < 0 ? 3 : 4);
                float outer = side * hw;
                float inner = side * (hw - 0.07f);
                // The side in slices from back to front: the panel behind the doors, the rear door, the front door, the panel before it.
                float[] cuts = { rearFront - 0.01f, s.rearDoors ? RearDoorStart(s, rearFront) : DoorLine(s), DoorLine(s), FrontDoorEnd(s, hoodRear), hoodRear + 0.01f };
                for (int slice = 0; slice < 4; slice++)
                {
                    if (cuts[slice + 1] - cuts[slice] < 0.005f)
                    {
                        continue;
                    }
                    b.SetPart(slice == 1 ? RearDoor(side) : slice == 2 ? FrontDoor(side) : -1);
                    b.Box(new Vector3(Mathf.Min(outer, inner), s.bottomY, cuts[slice]), new Vector3(Mathf.Max(outer, inner), s.beltY, cuts[slice + 1]), paint, false);
                    float trimX = side * (hw - 0.071f);
                    float back = side < 0 ? cuts[slice] : cuts[slice + 1];
                    float front = side < 0 ? cuts[slice + 1] : cuts[slice];
                    b.Quad(new Vector3(trimX, s.bottomY + 0.1f, back), new Vector3(trimX, s.beltY - 0.01f, back),
                        new Vector3(trimX, s.beltY - 0.01f, front), new Vector3(trimX, s.bottomY + 0.1f, front), Interior);
                }
                b.SetPart(-1);
                b.Box(new Vector3(Mathf.Min(outer, inner) - 0.004f, s.bottomY - 0.02f, rearFront), new Vector3(Mathf.Max(outer, inner) + 0.004f, s.bottomY + 0.08f, hoodRear), Trim, false);
                // Wheel arches: a dark lip over each wheel (the wheels themselves sit flush with the body side).
                Arch(b, side, hw, s.frontAxleZ, s);
                Arch(b, side, hw, s.rearAxleZ, s);
                // Door lines and handles.
                float doorLine = DoorLine(s);
                b.SetPart(FrontDoor(side));
                b.Quad(new Vector3(outer + side * 0.003f, s.bottomY + 0.1f, doorLine - 0.012f), new Vector3(outer + side * 0.003f, s.beltY - 0.02f, doorLine - 0.012f),
                    new Vector3(outer + side * 0.003f, s.beltY - 0.02f, doorLine + 0.012f), new Vector3(outer + side * 0.003f, s.bottomY + 0.1f, doorLine + 0.012f), dark);
                if (side < 0)
                {
                    FlipLastQuad(b);
                }
                b.Box(new Vector3(Mathf.Min(outer, outer + side * 0.025f), s.beltY - 0.12f, doorLine + 0.28f),
                    new Vector3(Mathf.Max(outer, outer + side * 0.025f), s.beltY - 0.09f, doorLine + 0.45f), TrimLight, false);
                b.SetPart(-1);
                if (s.police)
                {
                    float[] stripe = { -hl + 0.2f, RearDoorStart(s, rearFront), DoorLine(s), FrontDoorEnd(s, hoodRear), hl - 0.25f };
                    PoliceStripe(b, side, hw, s, stripe);
                }
                b.SetPart(side < 0 ? VehicleLooseParts.MirrorLeft : VehicleLooseParts.MirrorRight);
                // Side mirror housing.
                float mz = s.windshieldBottomZ - 0.12f;
                b.Box(new Vector3(Mathf.Min(outer, outer + side * 0.2f), s.beltY + 0.04f, mz - 0.06f),
                    new Vector3(Mathf.Max(outer, outer + side * 0.2f), s.beltY + 0.16f, mz + 0.05f), paint);
                b.SetPart(-1);
            }

            // Roof and pillars.
            b.Region = 0;
            float roofX = hw - s.cabinInset;
            float r0 = s.roofY - 0.05f;
            b.Hexahedron(
                new Vector3(-roofX, r0, s.roofRearZ), new Vector3(roofX, r0, s.roofRearZ), new Vector3(roofX, r0, s.roofFrontZ), new Vector3(-roofX, r0, s.roofFrontZ),
                new Vector3(-roofX + 0.05f, s.roofY, s.roofRearZ + 0.04f), new Vector3(roofX - 0.05f, s.roofY, s.roofRearZ + 0.04f),
                new Vector3(roofX - 0.05f, s.roofY, s.roofFrontZ - 0.04f), new Vector3(-roofX + 0.05f, s.roofY, s.roofFrontZ - 0.04f), s.police ? paint : paint);
            Color32 pillar = s.shape == VehicleShape.Coupe ? Trim : paint;
            for (int side = -1; side <= 1; side += 2)
            {
                float bx = side * (hw - 0.05f);
                float tx = side * (roofX - 0.03f);
                Beam(b, new Vector3(bx, s.beltY, s.windshieldBottomZ - 0.02f), new Vector3(tx, r0, s.roofFrontZ), 0.06f, pillar);
                Beam(b, new Vector3(bx, s.beltY, s.rearGlassBottomZ + 0.03f), new Vector3(tx, r0, s.roofRearZ), 0.09f, pillar);
                if (s.shape != VehicleShape.Coupe)
                {
                    float bz = (s.roofFrontZ + s.roofRearZ) * 0.5f + 0.05f;
                    if (s.shape == VehicleShape.Hatchback)
                    {
                        bz = s.roofFrontZ - 0.85f;
                    }
                    Beam(b, new Vector3(bx, s.beltY, bz), new Vector3(tx, r0, bz), 0.07f, Trim);
                }
            }
            if (s.lightBar)
            {
                b.Box(new Vector3(-0.5f, s.roofY, s.roofFrontZ - 0.45f), new Vector3(0.5f, s.roofY + 0.04f, s.roofFrontZ - 0.25f), Trim);
            }
            // Underside so the car does not look hollow from low angles.
            b.Quad(new Vector3(-hw + 0.05f, s.bottomY + 0.01f, -hl + 0.2f), new Vector3(hw - 0.05f, s.bottomY + 0.01f, -hl + 0.2f),
                new Vector3(hw - 0.05f, s.bottomY + 0.01f, hl - 0.2f), new Vector3(-hw + 0.05f, s.bottomY + 0.01f, hl - 0.2f), Tyre);
        }

        private static void Arch(CarMeshBuilder b, int side, float hw, float z, VehicleStyle s)
        {
            float r = s.wheelRadius + 0.06f;
            float top = s.wheelRadius + r;
            float x0 = side < 0 ? -hw - 0.025f : hw - 0.01f;
            float x1 = side < 0 ? -hw + 0.01f : hw + 0.025f;
            // Three short segments over the wheel: rising, flat, falling.
            b.Box(new Vector3(x0, top - 0.12f, z - r), new Vector3(x1, top - 0.06f, z - r * 0.55f), Trim);
            b.Box(new Vector3(x0, top - 0.05f, z - r * 0.6f), new Vector3(x1, top + 0.01f, z + r * 0.6f), Trim);
            b.Box(new Vector3(x0, top - 0.12f, z + r * 0.55f), new Vector3(x1, top - 0.06f, z + r), Trim);
        }

        /// <summary>Blue and white blocks with an orange line along each slice of the side, so a missing door takes its piece along.</summary>
        private static void PoliceStripe(CarMeshBuilder b, int side, float hw, VehicleStyle s, float[] cuts)
        {
            float x = side * (hw + 0.006f);
            float y0 = s.bottomY + 0.12f;
            float y1 = y0 + 0.13f;
            float y2 = y1 + 0.05f;
            int block = 0;
            for (int slice = 0; slice + 1 < cuts.Length; slice++)
            {
                b.SetPart(slice == 1 ? RearDoor(side) : slice == 2 ? FrontDoor(side) : -1);
                int blocks = Mathf.Max(1, Mathf.RoundToInt((cuts[slice + 1] - cuts[slice]) / 0.6f));
                for (int i = 0; i < blocks; i++, block++)
                {
                    float za = Mathf.Lerp(cuts[slice], cuts[slice + 1], i / (float)blocks);
                    float zb = Mathf.Lerp(cuts[slice], cuts[slice + 1], (i + 1) / (float)blocks);
                    Color32 c = (block & 1) == 0 ? PoliceBlue : new Color32(240, 242, 245, 220);
                    StripeQuad(b, side, x, y0, y1, za, zb, c);
                    StripeQuad(b, side, x, y1, y2, za, zb, PoliceOrange);
                }
            }
            b.SetPart(-1);
        }

        private static void StripeQuad(CarMeshBuilder b, int side, float x, float y0, float y1, float za, float zb, Color32 c)
        {
            float from = side > 0 ? za : zb;
            float to = side > 0 ? zb : za;
            b.Quad(new Vector3(x, y0, from), new Vector3(x, y1, from), new Vector3(x, y1, to), new Vector3(x, y0, to), c);
        }

        internal static int FrontDoor(int side)
        {
            return side < 0 ? VehicleLooseParts.DoorFrontLeft : VehicleLooseParts.DoorFrontRight;
        }

        internal static int RearDoor(int side)
        {
            return side < 0 ? VehicleLooseParts.DoorRearLeft : VehicleLooseParts.DoorRearRight;
        }

        /// <summary>Where the front door ends and the rear door (or the panel behind it) begins.</summary>
        internal static float DoorLine(VehicleStyle s)
        {
            return s.roofFrontZ + (s.windshieldBottomZ - s.roofFrontZ) * 0.2f - 0.95f;
        }

        internal static float RearDoorStart(VehicleStyle s, float rearFront)
        {
            return Mathf.Clamp(s.rearAxleZ + s.wheelRadius + 0.02f, rearFront, DoorLine(s) - 0.35f);
        }

        internal static float FrontDoorEnd(VehicleStyle s, float hoodRear)
        {
            return Mathf.Min(hoodRear, s.frontAxleZ - s.wheelRadius - 0.02f);
        }

        /// <summary>What is under the hood: a dark floor and a block of engine (or a flat electric cover).</summary>
        private static void EngineBay(CarMeshBuilder b, VehicleStyle s, float hoodRear)
        {
            float hw = s.halfWidth - 0.12f;
            float front = s.halfLength - 0.26f;
            float y = s.hoodFrontY - 0.16f;
            b.Quad(new Vector3(-hw, y, hoodRear), new Vector3(-hw, y, front), new Vector3(hw, y, front), new Vector3(hw, y, hoodRear), Grille);
            float middle = (hoodRear + front) * 0.5f;
            float height = s.electric ? 0.05f : 0.11f;
            b.Box(new Vector3(-hw * 0.5f, y, middle - 0.2f), new Vector3(hw * 0.5f, y + height, middle + 0.2f), Steel, false);
            b.Box(new Vector3(hw * 0.62f, y, middle - 0.1f), new Vector3(hw * 0.9f, y + 0.08f, middle + 0.1f), Trim, false);
        }

        /// <summary>The empty boot, seen when the lid is gone.</summary>
        private static void BootSpace(CarMeshBuilder b, VehicleStyle s, float rearFront)
        {
            float hw = s.halfWidth - 0.14f;
            float back = -s.halfLength + 0.22f;
            float y = s.bottomY + 0.28f;
            float top = s.trunkY - 0.05f;
            b.Quad(new Vector3(-hw, y, back), new Vector3(-hw, y, rearFront), new Vector3(hw, y, rearFront), new Vector3(hw, y, back), Interior);
            b.Quad(new Vector3(-hw, y, rearFront - 0.01f), new Vector3(-hw, top, rearFront - 0.01f), new Vector3(hw, top, rearFront - 0.01f), new Vector3(hw, y, rearFront - 0.01f), Interior);
        }

        private static void FlipLastQuad(CarMeshBuilder b)
        {
            int t = b.triangles.Count - 6;
            int i0 = b.triangles[t];
            b.triangles[t + 1] = i0 + 2;
            b.triangles[t + 2] = i0 + 1;
            b.triangles[t + 4] = i0 + 3;
            b.triangles[t + 5] = i0 + 2;
            for (int k = 0; k < 4; k++)
            {
                b.normals[i0 + k] = -b.normals[i0 + k];
            }
        }

        /// <summary>A square beam from one point to another (pillars).</summary>
        private static void Beam(CarMeshBuilder b, Vector3 from, Vector3 to, float thickness, Color32 color)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.forward);
            if (side.sqrMagnitude < 0.01f)
            {
                side = Vector3.Cross(axis, Vector3.right);
            }
            side = side.normalized * (thickness * 0.5f);
            Vector3 up = Vector3.Cross(axis, side).normalized * (thickness * 0.5f);
            b.Hexahedron(from - side - up, from + side - up, to + side - up, to - side - up, from - side + up, from + side + up, to + side + up, to - side + up, color);
        }
    }
}
