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
    public sealed partial class VehicleModelMeshes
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
            m.bodyParts = b.parts.ToArray();
            m.bodyTriangles = b.triangles.ToArray();
            m.triangles += b.triangles.Count / 3;

            b.Clear();
            BuildGlass(b, s);
            m.glassParts = b.parts.ToArray();
            m.glassTriangles = b.triangles.ToArray();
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
            // The side windows are cut at the line between the doors, so a missing door takes its window along.
            float cut = Mathf.InverseLerp(s.windshieldBottomZ, s.rearGlassBottomZ, DoorLine(s));
            Vector3 cutBottomLeft = Vector3.Lerp(bl, rbl, cut);
            Vector3 cutTopLeft = Vector3.Lerp(tl, rtl, cut);
            Vector3 cutBottomRight = Vector3.Lerp(br, rbr, cut);
            Vector3 cutTopRight = Vector3.Lerp(tr, rtr, cut);
            b.SetPart(VehicleLooseParts.DoorFrontLeft);
            b.Quad(cutBottomLeft, cutTopLeft, tl, bl, white);
            b.SetPart(s.rearDoors ? VehicleLooseParts.DoorRearLeft : -1);
            b.Quad(rbl, rtl, cutTopLeft, cutBottomLeft, white);
            b.SetPart(VehicleLooseParts.DoorFrontRight);
            b.Quad(br, tr, cutTopRight, cutBottomRight, white);
            b.SetPart(s.rearDoors ? VehicleLooseParts.DoorRearRight : -1);
            b.Quad(cutBottomRight, cutTopRight, rtr, rbr, white);
            b.SetPart(-1);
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
