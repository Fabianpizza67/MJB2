using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Lamp groups: each is one small mesh and one renderer that swaps between an off and an on material.</summary>
    public enum LampGroup
    {
        Head,
        Tail,
        Brake,
        IndicatorLeft,
        IndicatorRight,
        Reverse,
        BeaconLeft,
        BeaconRight
    }

    /// <summary>
    /// The meshes of one car model in one colour: body with interior (one mesh), glass, a wheel, the steering wheel, mirror glass and
    /// the lamp groups. Built once from primitives and code and shared by every car of that model and colour.
    /// </summary>
    public sealed class VehicleModelMeshes
    {
        public const int LampGroups = 8;

        public Mesh body;
        public Vector3[] bodyVertices;
        public byte[] bodyRegions;
        public Mesh glass;
        public Mesh wheel;
        public Mesh steeringWheel;
        public Mesh mirrors;
        public readonly Mesh[] lamps = new Mesh[LampGroups];
        public Vector3 steeringWheelPosition;
        public Quaternion steeringWheelRotation;
        public Vector3 smokePoint;
        public Vector3 headlightPoint;
        public VehicleStyle style;
        public int triangles;

        private static readonly Dictionary<long, VehicleModelMeshes> Cache = new Dictionary<long, VehicleModelMeshes>();
        private static int cacheGeneration = -1;

        public static VehicleModelMeshes Get(int modelIndex, int paint)
        {
            if (cacheGeneration != VehicleConfigStore.Generation)
            {
                // reloadconfig may have changed sizes: build again (old meshes are left to the cars that still use them).
                Cache.Clear();
                cacheGeneration = VehicleConfigStore.Generation;
            }
            VehicleModelConfig model = VehicleConfigStore.Current.Model(modelIndex);
            if (model.Tier == VehicleTier.Police)
            {
                paint = 0;
            }
            long key = ((long)modelIndex << 8) | (long)(paint & 0xFF);
            if (!Cache.TryGetValue(key, out VehicleModelMeshes meshes))
            {
                meshes = Build(model, paint);
                Cache[key] = meshes;
            }
            return meshes;
        }

        private static readonly Color32 Trim = new Color32(30, 31, 34, 20);
        private static readonly Color32 TrimLight = new Color32(58, 60, 64, 40);
        private static readonly Color32 Interior = new Color32(38, 38, 40, 0);
        private static readonly Color32 Seat = new Color32(48, 46, 46, 0);
        private static readonly Color32 Dash = new Color32(28, 28, 30, 30);
        private static readonly Color32 Screen = new Color32(8, 10, 14, 200);
        private static readonly Color32 Grille = new Color32(18, 18, 20, 60);
        private static readonly Color32 Tyre = new Color32(22, 22, 23, 10);
        private static readonly Color32 Rim = new Color32(170, 172, 176, 200);
        private static readonly Color32 RimDark = new Color32(70, 72, 76, 150);
        private static readonly Color32 PoliceBlue = new Color32(26, 52, 150, 220);
        private static readonly Color32 PoliceOrange = new Color32(230, 110, 20, 220);

        private static VehicleModelMeshes Build(VehicleModelConfig model, int paintIndex)
        {
            VehicleLayout layout = new VehicleLayout(model);
            VehicleStyle s = VehicleStyle.For(model, layout);
            Color32 paint = VehiclePaints.Color(paintIndex);
            paint.a = s.paintGloss;
            VehicleModelMeshes m = new VehicleModelMeshes { style = s };
            CarMeshBuilder b = new CarMeshBuilder();

            BuildExterior(b, s, paint);
            BuildInterior(b, s, layout, model);
            m.body = b.ToMesh(model.id + " body");
            m.bodyVertices = b.vertices.ToArray();
            m.bodyRegions = b.regions.ToArray();
            m.triangles += b.triangles.Count / 3;

            b.Clear();
            BuildGlass(b, s);
            m.glass = b.ToMesh(model.id + " glass");
            m.triangles += b.triangles.Count / 3;

            b.Clear();
            b.Cylinder(Vector3.zero, s.wheelRadius, s.wheelWidth, 14, Tyre, model.Tier == VehicleTier.Cheap ? RimDark : Rim, RimDark);
            m.wheel = b.ToMesh(model.id + " wheel");
            m.triangles += b.triangles.Count / 3 * 4;

            b.Clear();
            BuildSteeringWheel(b);
            m.steeringWheel = b.ToMesh(model.id + " steering wheel");
            m.triangles += b.triangles.Count / 3;
            Vector3 driver = layout.seatTop[0];
            m.steeringWheelPosition = new Vector3(driver.x, s.beltY - 0.02f, layout.frontRowZ + 0.5f);
            m.steeringWheelRotation = Quaternion.Euler(-24f, 0f, 0f);

            b.Clear();
            BuildMirrorGlass(b, s);
            m.mirrors = b.ToMesh(model.id + " mirrors");
            FinishMirrorUvs(m.mirrors);

            for (int g = 0; g < LampGroups; g++)
            {
                b.Clear();
                BuildLamps(b, s, (LampGroup)g);
                m.lamps[g] = b.VertexCount > 0 ? b.ToMesh(model.id + " " + (LampGroup)g) : null;
                m.triangles += b.triangles.Count / 3;
            }
            m.smokePoint = new Vector3(0f, s.hoodFrontY + 0.05f, s.halfLength - 0.5f);
            m.headlightPoint = new Vector3(0f, s.hoodFrontY - 0.1f, s.halfLength + 0.05f);
            return m;
        }

        // ---------------------------------------------------------------- outside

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
            // Front bumper and grille.
            b.Box(new Vector3(-hw + 0.03f, s.bottomY - 0.04f, hl - 0.16f), new Vector3(hw - 0.03f, s.bottomY + 0.26f, hl), s.police ? paint : Trim);
            if (!s.electric)
            {
                b.Quad(new Vector3(-hw * 0.45f, s.bottomY + 0.3f, hl - 0.13f), new Vector3(-hw * 0.45f, s.hoodFrontY - 0.08f, hl - 0.2f),
                    new Vector3(hw * 0.45f, s.hoodFrontY - 0.08f, hl - 0.2f), new Vector3(hw * 0.45f, s.bottomY + 0.3f, hl - 0.13f), Grille);
            }
            else
            {
                b.Quad(new Vector3(-hw * 0.4f, s.bottomY + 0.04f, hl + 0.002f), new Vector3(-hw * 0.4f, s.bottomY + 0.12f, hl + 0.002f),
                    new Vector3(hw * 0.4f, s.bottomY + 0.12f, hl + 0.002f), new Vector3(hw * 0.4f, s.bottomY + 0.04f, hl + 0.002f), Grille);
            }

            // Rear: boot (sedan, coupe) or the lower tailgate (hatchback, estate, SUV).
            b.Region = 2;
            b.Hexahedron(
                new Vector3(-hw, s.bottomY, -hl + 0.12f), new Vector3(hw, s.bottomY, -hl + 0.12f), new Vector3(hw, s.bottomY, rearFront), new Vector3(-hw, s.bottomY, rearFront),
                new Vector3(-hw + bevel * 1.3f, s.trunkY - 0.03f, -hl + 0.16f), new Vector3(hw - bevel * 1.3f, s.trunkY - 0.03f, -hl + 0.16f),
                new Vector3(hw - bevel, s.trunkY, rearFront), new Vector3(-hw + bevel, s.trunkY, rearFront), paint, false);
            b.Box(new Vector3(-hw + 0.03f, s.bottomY - 0.04f, -hl), new Vector3(hw - 0.03f, s.bottomY + 0.24f, -hl + 0.16f), s.police ? paint : Trim);
            if (s.spoiler)
            {
                b.Box(new Vector3(-hw + 0.15f, s.trunkY + 0.16f, -hl + 0.12f), new Vector3(hw - 0.15f, s.trunkY + 0.2f, -hl + 0.42f), Trim);
                b.Box(new Vector3(-hw + 0.35f, s.trunkY - 0.02f, -hl + 0.24f), new Vector3(-hw + 0.4f, s.trunkY + 0.17f, -hl + 0.3f), Trim);
                b.Box(new Vector3(hw - 0.4f, s.trunkY - 0.02f, -hl + 0.24f), new Vector3(hw - 0.35f, s.trunkY + 0.17f, -hl + 0.3f), Trim);
            }

            // Sides along the cabin (doors), with a dark sill and a dark inner trim seen from inside.
            for (int side = -1; side <= 1; side += 2)
            {
                b.Region = (byte)(side < 0 ? 3 : 4);
                float outer = side * hw;
                float inner = side * (hw - 0.07f);
                Vector3 min = new Vector3(Mathf.Min(outer, inner), s.bottomY, rearFront - 0.01f);
                Vector3 max = new Vector3(Mathf.Max(outer, inner), s.beltY, hoodRear + 0.01f);
                b.Box(min, max, paint, false);
                b.Box(new Vector3(Mathf.Min(outer, inner) - 0.004f, s.bottomY - 0.02f, rearFront), new Vector3(Mathf.Max(outer, inner) + 0.004f, s.bottomY + 0.08f, hoodRear), Trim, false);
                float trimX = side * (hw - 0.071f);
                b.Quad(new Vector3(trimX, s.bottomY + 0.1f, side < 0 ? rearFront : hoodRear), new Vector3(trimX, s.beltY - 0.01f, side < 0 ? rearFront : hoodRear),
                    new Vector3(trimX, s.beltY - 0.01f, side < 0 ? hoodRear : rearFront), new Vector3(trimX, s.bottomY + 0.1f, side < 0 ? hoodRear : rearFront), Interior);
                // Wheel arches: a dark lip over each wheel (the wheels themselves sit flush with the body side).
                Arch(b, side, hw, s.frontAxleZ, s);
                Arch(b, side, hw, s.rearAxleZ, s);
                // Door lines and handles.
                float doorLine = s.roofFrontZ + (s.windshieldBottomZ - s.roofFrontZ) * 0.2f - 0.95f;
                b.Quad(new Vector3(outer + side * 0.003f, s.bottomY + 0.1f, doorLine - 0.012f), new Vector3(outer + side * 0.003f, s.beltY - 0.02f, doorLine - 0.012f),
                    new Vector3(outer + side * 0.003f, s.beltY - 0.02f, doorLine + 0.012f), new Vector3(outer + side * 0.003f, s.bottomY + 0.1f, doorLine + 0.012f), dark);
                if (side < 0)
                {
                    FlipLastQuad(b);
                }
                b.Box(new Vector3(Mathf.Min(outer, outer + side * 0.025f), s.beltY - 0.12f, doorLine + 0.28f),
                    new Vector3(Mathf.Max(outer, outer + side * 0.025f), s.beltY - 0.09f, doorLine + 0.45f), TrimLight, false);
                if (s.police)
                {
                    PoliceStripe(b, side, hw, s, -hl + 0.2f, hl - 0.25f);
                }
                // Side mirror housing.
                float mz = s.windshieldBottomZ - 0.12f;
                b.Box(new Vector3(Mathf.Min(outer, outer + side * 0.2f), s.beltY + 0.04f, mz - 0.06f),
                    new Vector3(Mathf.Max(outer, outer + side * 0.2f), s.beltY + 0.16f, mz + 0.05f), paint);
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

        private static void PoliceStripe(CarMeshBuilder b, int side, float hw, VehicleStyle s, float z0, float z1)
        {
            float x = side * (hw + 0.006f);
            float y0 = s.bottomY + 0.12f;
            float y1 = y0 + 0.13f;
            float y2 = y1 + 0.05f;
            // Blue and orange diagonal blocks, the Dutch police look.
            int blocks = 7;
            for (int i = 0; i < blocks; i++)
            {
                float za = Mathf.Lerp(z0, z1, i / (float)blocks);
                float zb = Mathf.Lerp(z0, z1, (i + 1) / (float)blocks);
                Color32 c = (i & 1) == 0 ? PoliceBlue : new Color32(240, 242, 245, 220);
                Vector3 p0 = new Vector3(x, y0, za);
                Vector3 p1 = new Vector3(x, y1, za + 0.12f);
                Vector3 p2 = new Vector3(x, y1, zb + 0.12f);
                Vector3 p3 = new Vector3(x, y0, zb);
                if (side > 0)
                {
                    b.Quad(p0, p1, p2, p3, c);
                }
                else
                {
                    b.Quad(p3, p2, p1, p0, c);
                }
            }
            Vector3 q0 = new Vector3(x, y1, z0 + 0.12f);
            Vector3 q1 = new Vector3(x, y2, z0 + 0.12f);
            Vector3 q2 = new Vector3(x, y2, z1 + 0.12f);
            Vector3 q3 = new Vector3(x, y1, z1 + 0.12f);
            if (side > 0)
            {
                b.Quad(q0, q1, q2, q3, PoliceOrange);
            }
            else
            {
                b.Quad(q3, q2, q1, q0, PoliceOrange);
            }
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

        // ---------------------------------------------------------------- inside

        private static void BuildInterior(CarMeshBuilder b, VehicleStyle s, VehicleLayout layout, VehicleModelConfig model)
        {
            b.Region = 0;
            float hw = s.halfWidth - 0.075f;
            float hoodRear = s.windshieldBottomZ - 0.04f;
            float rearFront = Mathf.Max(s.rearGlassBottomZ, -s.halfLength + 0.24f);
            // Floor and the inside of the roof.
            b.Box(new Vector3(-hw, s.bottomY + 0.02f, rearFront), new Vector3(hw, layout.floorY, hoodRear), Interior, false);
            float roofX = s.halfWidth - s.cabinInset - 0.02f;
            b.Quad(new Vector3(-roofX, s.roofY - 0.055f, s.roofFrontZ), new Vector3(roofX, s.roofY - 0.055f, s.roofFrontZ),
                new Vector3(roofX, s.roofY - 0.055f, s.roofRearZ), new Vector3(-roofX, s.roofY - 0.055f, s.roofRearZ), new Color32(120, 118, 112, 0));
            // Dashboard: a wide shelf under the windscreen, an instrument hood in front of the driver and a centre console.
            float dashBack = layout.dashZ - 0.05f;
            b.Hexahedron(
                new Vector3(-hw, layout.floorY + 0.3f, dashBack), new Vector3(hw, layout.floorY + 0.3f, dashBack), new Vector3(hw, layout.floorY + 0.3f, hoodRear),
                new Vector3(-hw, layout.floorY + 0.3f, hoodRear), new Vector3(-hw, s.beltY + 0.03f, dashBack + 0.12f), new Vector3(hw, s.beltY + 0.03f, dashBack + 0.12f),
                new Vector3(hw, s.beltY + 0.03f, hoodRear + 0.04f), new Vector3(-hw, s.beltY + 0.03f, hoodRear + 0.04f), Dash, false);
            Vector3 driver = layout.seatTop[0];
            b.Box(new Vector3(driver.x - 0.17f, s.beltY + 0.02f, dashBack + 0.1f), new Vector3(driver.x + 0.17f, s.beltY + 0.105f, dashBack + 0.3f), Dash);
            // Dials behind the steering wheel.
            Color32 dial = new Color32(14, 16, 20, 200);
            b.Quad(new Vector3(driver.x - 0.15f, s.beltY - 0.06f, dashBack + 0.115f), new Vector3(driver.x - 0.15f, s.beltY + 0.02f, dashBack + 0.125f),
                new Vector3(driver.x + 0.15f, s.beltY + 0.02f, dashBack + 0.125f), new Vector3(driver.x + 0.15f, s.beltY - 0.06f, dashBack + 0.115f), dial);
            if (model.Screen != VehicleScreen.None)
            {
                // The dark glass of the centre screen. CarDisplays puts the lit picture in front of it in the player's own car.
                bool small = model.Screen == VehicleScreen.Small;
                float half = small ? 0.085f : 0.13f;
                float top = small ? 0.03f : 0.06f;
                b.Quad(new Vector3(-half, s.beltY - 0.1f, dashBack + 0.08f), new Vector3(-half, s.beltY + top, dashBack + 0.12f),
                    new Vector3(half, s.beltY + top, dashBack + 0.12f), new Vector3(half, s.beltY - 0.1f, dashBack + 0.08f), Screen);
            }
            if (layout.seats > 1)
            {
                b.Box(new Vector3(-0.1f, layout.floorY, layout.frontRowZ - 0.2f), new Vector3(0.1f, layout.cushionY + 0.05f, dashBack), Dash);
            }
            // Steering column.
            b.Box(new Vector3(driver.x - 0.03f, s.beltY - 0.12f, layout.frontRowZ + 0.52f), new Vector3(driver.x + 0.03f, s.beltY - 0.06f, dashBack + 0.12f), Dash);

            // Seats: a cushion and a slightly leaning backrest each; three rear seats share one bench.
            for (int i = 0; i < layout.seats; i++)
            {
                Vector3 top = layout.seatTop[i];
                bool rearBench = i >= 2 && layout.seats > 4;
                if (rearBench && i > 2)
                {
                    continue;
                }
                float halfSeat = rearBench ? hw - 0.05f : 0.25f;
                float cx = rearBench ? 0f : top.x;
                b.Box(new Vector3(cx - halfSeat, layout.floorY, top.z - 0.28f), new Vector3(cx + halfSeat, top.y, top.z + 0.25f), Seat);
                b.Hexahedron(
                    new Vector3(cx - halfSeat, top.y, top.z - 0.36f), new Vector3(cx + halfSeat, top.y, top.z - 0.36f), new Vector3(cx + halfSeat, top.y, top.z - 0.24f),
                    new Vector3(cx - halfSeat, top.y, top.z - 0.24f), new Vector3(cx - halfSeat + 0.02f, top.y + 0.58f, top.z - 0.5f),
                    new Vector3(cx + halfSeat - 0.02f, top.y + 0.58f, top.z - 0.5f), new Vector3(cx + halfSeat - 0.02f, top.y + 0.58f, top.z - 0.38f),
                    new Vector3(cx - halfSeat + 0.02f, top.y + 0.58f, top.z - 0.38f), Seat);
                if (!rearBench)
                {
                    // Head rest.
                    b.Box(new Vector3(cx - 0.12f, top.y + 0.62f, top.z - 0.52f), new Vector3(cx + 0.12f, top.y + 0.8f, top.z - 0.42f), Seat);
                }
            }
            // Interior mirror housing under the front of the roof.
            b.Box(new Vector3(-0.12f, s.roofY - 0.16f, s.roofFrontZ - 0.12f), new Vector3(0.12f, s.roofY - 0.09f, s.roofFrontZ - 0.08f), Dash);
        }

        // ---------------------------------------------------------------- glass, wheel, mirrors, lamps

        private static void BuildGlass(CarMeshBuilder b, VehicleStyle s)
        {
            Color32 white = new Color32(255, 255, 255, 255);
            float bx = s.halfWidth - 0.05f;
            float tx = s.halfWidth - s.cabinInset - 0.03f;
            float by = s.beltY;
            float ty = s.roofY - 0.05f;
            Vector3 bl = new Vector3(-bx, by, s.windshieldBottomZ);
            Vector3 br = new Vector3(bx, by, s.windshieldBottomZ);
            Vector3 tl = new Vector3(-tx, ty, s.roofFrontZ);
            Vector3 tr = new Vector3(tx, ty, s.roofFrontZ);
            Vector3 rbl = new Vector3(-bx, by, s.rearGlassBottomZ);
            Vector3 rbr = new Vector3(bx, by, s.rearGlassBottomZ);
            Vector3 rtl = new Vector3(-tx, ty, s.roofRearZ);
            Vector3 rtr = new Vector3(tx, ty, s.roofRearZ);
            b.Quad(bl, tl, tr, br, white);
            b.Quad(rbr, rtr, rtl, rbl, white);
            b.Quad(rbl, rtl, tl, bl, white);
            b.Quad(br, tr, rtr, rbr, white);
        }

        private static void BuildSteeringWheel(CarMeshBuilder b)
        {
            Color32 rim = new Color32(24, 24, 26, 40);
            b.Ring(Vector3.zero, Quaternion.identity, 0.17f, 0.018f, 18, 5, rim);
            b.Box(new Vector3(-0.05f, -0.04f, -0.03f), new Vector3(0.05f, 0.04f, 0.01f), rim);
            b.Box(new Vector3(-0.17f, -0.012f, -0.012f), new Vector3(-0.05f, 0.012f, 0.012f), rim);
            b.Box(new Vector3(0.05f, -0.012f, -0.012f), new Vector3(0.17f, 0.012f, 0.012f), rim);
            b.Box(new Vector3(-0.012f, -0.17f, -0.012f), new Vector3(0.012f, -0.04f, 0.012f), rim);
            // A light mark at the top so turning can be seen.
            b.Box(new Vector3(-0.012f, 0.158f, -0.022f), new Vector3(0.012f, 0.19f, 0.022f), new Color32(200, 200, 200, 40));
        }

        /// <summary>The mirror faces in one mesh: interior mirror uses the middle of the picture, side mirrors its left and right parts.</summary>
        private static void BuildMirrorGlass(CarMeshBuilder b, VehicleStyle s)
        {
            float mz = s.windshieldBottomZ - 0.12f - 0.065f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = side * (s.halfWidth + 0.03f);
                float x1 = side * (s.halfWidth + 0.18f);
                Vector3 a = new Vector3(x0, s.beltY + 0.055f, mz);
                Vector3 c = new Vector3(x1, s.beltY + 0.15f, mz);
                AddMirrorQuad(b, new Vector3(Mathf.Max(x0, x1), a.y, mz), new Vector3(Mathf.Min(x0, x1), c.y, mz), side < 0 ? 0.7f : 0f, side < 0 ? 1f : 0.3f);
            }
            AddMirrorQuad(b, new Vector3(0.11f, s.roofY - 0.155f, s.roofFrontZ - 0.125f), new Vector3(-0.11f, s.roofY - 0.095f, s.roofFrontZ - 0.125f), 0.2f, 0.8f);
        }

        /// <summary>A quad facing backwards (-Z) between two corners, mapping u0..u1 of the mirror picture (flipped like a mirror).</summary>
        private static void AddMirrorQuad(CarMeshBuilder b, Vector3 lowRight, Vector3 highLeft, float u0, float u1)
        {
            b.Quad(new Vector3(highLeft.x, lowRight.y, lowRight.z), new Vector3(highLeft.x, highLeft.y, lowRight.z), new Vector3(lowRight.x, highLeft.y, lowRight.z),
                new Vector3(lowRight.x, lowRight.y, lowRight.z), new Color32(255, 255, 255, 255));
            // A mirror shows the world flipped: the left edge of the glass gets the right side of the rear camera's picture.
            mirrorUvs.Add(new Vector2(u1, 0f));
            mirrorUvs.Add(new Vector2(u1, 1f));
            mirrorUvs.Add(new Vector2(u0, 1f));
            mirrorUvs.Add(new Vector2(u0, 0f));
        }

        private static readonly List<Vector2> mirrorUvs = new List<Vector2>(16);

        /// <summary>Gives the mirror mesh its texture coordinates (called right after it is built).</summary>
        private static void FinishMirrorUvs(Mesh mesh)
        {
            if (mesh.vertexCount == mirrorUvs.Count)
            {
                mesh.SetUVs(0, mirrorUvs);
            }
            mirrorUvs.Clear();
        }

        private static void BuildLamps(CarMeshBuilder b, VehicleStyle s, LampGroup group)
        {
            Color32 white = new Color32(255, 255, 255, 255);
            float hl = s.halfLength;
            float hw = s.halfWidth;
            float frontZ = hl - 0.205f;
            float rearZ = -hl + 0.155f;
            float headY = s.hoodFrontY - 0.07f;
            float tailY = s.trunkY - 0.1f;
            switch (group)
            {
                case LampGroup.Head:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x0 = side * (hw - 0.12f);
                        float x1 = side * (hw - 0.4f);
                        FrontQuad(b, Mathf.Min(x0, x1), Mathf.Max(x0, x1), headY - 0.06f, headY + 0.03f, frontZ + 0.012f, white);
                    }
                    break;
                case LampGroup.IndicatorLeft:
                case LampGroup.IndicatorRight:
                    {
                        int side = group == LampGroup.IndicatorLeft ? -1 : 1;
                        float x0 = side * (hw - 0.05f);
                        float x1 = side * (hw - 0.12f);
                        FrontQuad(b, Mathf.Min(x0, x1), Mathf.Max(x0, x1), headY - 0.06f, headY + 0.03f, frontZ + 0.01f, white);
                        RearQuad(b, Mathf.Min(x0, x1), Mathf.Max(x0, x1), tailY - 0.05f, tailY + 0.06f, rearZ - 0.012f, white);
                        break;
                    }
                case LampGroup.Tail:
                case LampGroup.Brake:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x0 = side * (hw - 0.12f);
                        float x1 = side * (hw - 0.38f);
                        float y0 = group == LampGroup.Tail ? tailY + 0.0f : tailY - 0.05f;
                        float y1 = group == LampGroup.Tail ? tailY + 0.06f : tailY;
                        RearQuad(b, Mathf.Min(x0, x1), Mathf.Max(x0, x1), y0, y1, rearZ - 0.012f, white);
                    }
                    if (group == LampGroup.Brake)
                    {
                        // Third brake light high in the rear window.
                        RearQuad(b, -0.2f, 0.2f, s.roofY - 0.1f, s.roofY - 0.07f, s.roofRearZ - 0.01f, white);
                    }
                    break;
                case LampGroup.Reverse:
                    RearQuad(b, -hw + 0.42f, -hw + 0.52f, tailY - 0.04f, tailY + 0.04f, rearZ - 0.012f, white);
                    RearQuad(b, hw - 0.52f, hw - 0.42f, tailY - 0.04f, tailY + 0.04f, rearZ - 0.012f, white);
                    break;
                case LampGroup.BeaconLeft:
                case LampGroup.BeaconRight:
                    if (s.lightBar)
                    {
                        float x0 = group == LampGroup.BeaconLeft ? -0.48f : 0.04f;
                        b.Box(new Vector3(x0, s.roofY + 0.04f, s.roofFrontZ - 0.44f), new Vector3(x0 + 0.44f, s.roofY + 0.12f, s.roofFrontZ - 0.26f), white);
                    }
                    break;
            }
        }

        private static void FrontQuad(CarMeshBuilder b, float x0, float x1, float y0, float y1, float z, Color32 c)
        {
            b.Quad(new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(x0, y0, z), c);
        }

        private static void RearQuad(CarMeshBuilder b, float x0, float x1, float y0, float y1, float z, Color32 c)
        {
            b.Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), c);
        }
    }
}
