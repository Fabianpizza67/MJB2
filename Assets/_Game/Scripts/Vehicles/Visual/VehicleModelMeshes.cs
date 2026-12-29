using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Lamp groups: each is one small mesh and one renderer that is only drawn while the lamp shines.</summary>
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

    /// <summary>The outside of a car at one level of detail, with what is needed to dent it and to take parts off.</summary>
    public sealed class CarBodyMesh
    {
        public Mesh mesh;
        public Vector3[] vertices;
        /// <summary>0: never dented.</summary>
        public byte[] regions;
        public byte[] parts;
        public int[] indices;

        public int Triangles => indices.Length / 3;
    }

    /// <summary>
    /// The meshes of one car model in one colour: the body and the wheels at three levels of detail, glass, mirror glass and the lamps (the
    /// inside is InteriorMeshes). Built by code when first needed and shared by every car of that model and colour.
    /// </summary>
    public sealed partial class VehicleModelMeshes
    {
        public const int LampGroups = 8;

        public const int Details = 3;

        public Mesh glass;
        public Mesh mirrors;
        public readonly Mesh[] lamps = new Mesh[LampGroups];
        /// <summary>The soft light round the lamps of a group that is on.</summary>
        public readonly Mesh[] glows = new Mesh[LampGroups];
        public Vector3 smokePoint;
        public Vector3 headlightPoint;
        public VehicleStyle style;
        public CarBodyShape shape;

        private readonly CarBodyMesh[] bodies = new CarBodyMesh[Details];
        private readonly Mesh[] wheels = new Mesh[Details];
        private readonly Mesh[] rearWheels = new Mesh[Details];
        private Mesh brake;
        private string id;
        private Color32 paint;

        private static readonly CarMeshBuilder Builder = new CarMeshBuilder();
        private static readonly Dictionary<(int model, int paint, ulong kit), VehicleModelMeshes> Cache = new Dictionary<(int, int, ulong), VehicleModelMeshes>();
        private static int cacheGeneration = -1;

        public static VehicleModelMeshes Get(int modelIndex, int paint, CarTuning tuning = default)
        {
            if (cacheGeneration != VehicleConfigStore.Generation)
            {
                // reloadconfig may have changed sizes: build again (old meshes are left to the cars that still use them).
                Cache.Clear();
                cacheGeneration = VehicleConfigStore.Generation;
            }
            VehicleModelConfig model = VehicleConfigStore.Current.Model(modelIndex);
            if (model.HasSiren)
            {
                paint = 0;
            }
            CarTuning kit = CarTuningRules.Clean(model, tuning.Shape);
            (int, int, ulong) key = (modelIndex, paint, kit.Pack());
            // The editor throws meshes away when Play mode ends, but keeps this list.
            if (!Cache.TryGetValue(key, out VehicleModelMeshes meshes) || meshes.glass == null)
            {
                meshes = Build(model, paint, kit);
                Cache[key] = meshes;
            }
            return meshes;
        }

        private static VehicleModelMeshes Build(VehicleModelConfig model, int paintIndex, CarTuning kit)
        {
            VehicleStyle s = VehicleStyle.For(model, new VehicleLayout(model));
            s.tuned = kit;
            Color32 paint = s.ambulance ? AmbulanceBox.Yellow : VehiclePaints.Color(paintIndex);
            paint.a = s.paintGloss;
            CarBodyShape shape = new CarBodyShape(model, s);
            VehicleModelMeshes m = new VehicleModelMeshes { id = model.id, style = s, shape = shape, paint = paint };
            if (CargoRoom.Has(model))
            {
                m.doorHalf = CargoRoom.Of(model).doorHalf;
                s.room = CargoRoom.Of(model);
            }

            CarMeshBuilder b = Builder;
            b.Clear();
            BuildGlass(b, s);
            m.glassParts = b.parts.ToArray();
            m.glassTriangles = b.triangles.ToArray();
            m.glassVertices = b.vertices.ToArray();
            m.glass = b.ToMesh(model.id + " glass");
            PanePlaces(m.glass, m.glassVertices);

            b.Clear();
            BuildMirrorGlass(b, s);
            m.mirrors = b.ToMesh(model.id + " mirrors");
            FinishMirrorUvs(m.mirrors);

            for (int g = 0; g < LampGroups; g++)
            {
                b.Clear();
                CarLampMeshes.AddLit(b, shape, (LampGroup)g);
                m.lamps[g] = b.VertexCount > 0 ? b.ToMesh(model.id + " " + (LampGroup)g) : null;
                m.glows[g] = CarGlowMeshes.Lamp(shape, (LampGroup)g);
            }
            m.smokePoint = new Vector3(0f, shape.HoodY(0f, s.halfLength - 0.5f) + 0.05f, s.halfLength - 0.5f);
            Vector3 lamp = CarLampMeshes.Centre(shape, LampGroup.Head, 1);
            m.headlightPoint = new Vector3(0f, lamp.y, lamp.z + 0.1f);
            return m;
        }

        /// <summary>The outside at a level of detail, made the first time a car needs it.</summary>
        public CarBodyMesh Body(CarDetail detail)
        {
            int at = (int)detail;
            if (bodies[at] == null)
            {
                CarMeshBuilder b = Builder;
                b.Clear();
                WorkBodies.Build(b, shape, detail, paint);
                bodies[at] = new CarBodyMesh
                {
                    mesh = b.ToMesh(id + " body " + detail), vertices = b.vertices.ToArray(), regions = b.regions.ToArray(), parts = b.parts.ToArray(), indices = b.triangles.ToArray()
                };
            }
            return bodies[at];
        }

        /// <summary>The same for a rear wheel: only a tractor has others there.</summary>
        public Mesh RearWheel(CarDetail detail)
        {
            int at = (int)detail;
            if (style.shape != VehicleShape.Tractor || detail == CarDetail.Far)
            {
                return Wheel(detail);
            }
            if (rearWheels[at] == null)
            {
                CarMeshBuilder b = Builder;
                b.Clear();
                CarWheelBuilder.Wheel(b, WorkBodies.RearStyle(style), shape.rim, detail);
                rearWheels[at] = b.ToMesh(id + " rear wheel " + detail);
            }
            return rearWheels[at];
        }

        /// <summary>One wheel, or null far away: there the wheels are part of the body.</summary>
        public Mesh Wheel(CarDetail detail)
        {
            int at = (int)detail;
            if (wheels[at] == null && detail != CarDetail.Far)
            {
                CarMeshBuilder b = Builder;
                b.Clear();
                CarWheelBuilder.Wheel(b, style, shape.rim, detail);
                wheels[at] = b.ToMesh(id + " wheel " + detail);
            }
            return wheels[at];
        }

        /// <summary>Disc and caliper of one wheel; only drawn close by on High.</summary>
        public Mesh Brake()
        {
            if (brake == null)
            {
                CarMeshBuilder b = Builder;
                b.Clear();
                CarWheelBuilder.Brake(b, style);
                brake = b.ToMesh(id + " brake");
            }
            return brake;
        }

        /// <summary>Triangles of a whole car from outside at a level of detail: body, glass, wheels and brakes; no interior and no lamps.</summary>
        public int TrianglesAt(CarDetail detail)
        {
            int n = Body(detail).Triangles + glassTriangles.Length / 3;
            if (detail != CarDetail.Far)
            {
                n += (int)(Wheel(detail).GetIndexCount(0) / 3) * 4;
            }
            return detail == CarDetail.High ? n + (int)(Brake().GetIndexCount(0) / 3) * 4 : n;
        }

        // ---------------------------------------------------------------- glass and mirrors

        private static void BuildGlass(CarMeshBuilder b, VehicleStyle s)
        {
            Color32 white = new Color32(255, 255, 255, 255);
            if (s.Open)
            {
                // No windows: six panes without a size, so whatever slides windows finds its corners.
                Vector3 seat = new Vector3(0f, s.beltY, s.roofRearZ);
                for (int i = 0; i < 6; i++)
                {
                    b.Quad(seat, seat, seat, seat, white);
                }
                return;
            }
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
            if (s.shape == VehicleShape.Semi)
            {
                b.Quad(rbl, rbl, rbl, rbl, white);
            }
            else
            {
                b.Quad(rbr, rtr, rtl, rbl, white);
            }
            // The side windows are cut at the line between the doors, so a missing door takes its window along.
            float cut = Mathf.InverseLerp(s.windshieldBottomZ, s.rearGlassBottomZ, DoorLine(s));
            Vector3 cutBottomLeft = Vector3.Lerp(bl, rbl, cut);
            Vector3 cutTopLeft = Vector3.Lerp(tl, rtl, cut);
            Vector3 cutBottomRight = Vector3.Lerp(br, rbr, cut);
            Vector3 cutTopRight = Vector3.Lerp(tr, rtr, cut);
            b.SetPart(VehicleLooseParts.DoorFrontLeft);
            b.Quad(cutBottomLeft, cutTopLeft, tl, bl, white);
            b.SetPart(s.rearDoors ? VehicleLooseParts.DoorRearLeft : -1);
            if (s.shape == VehicleShape.Semi)
            {
                // Steel beside the bed: these panes have no size.
                b.Quad(cutBottomLeft, cutBottomLeft, cutBottomLeft, cutBottomLeft, white);
            }
            else
            {
                b.Quad(rbl, rtl, cutTopLeft, cutBottomLeft, white);
            }
            b.SetPart(VehicleLooseParts.DoorFrontRight);
            b.Quad(br, tr, cutTopRight, cutBottomRight, white);
            b.SetPart(s.rearDoors ? VehicleLooseParts.DoorRearRight : -1);
            if (s.shape == VehicleShape.Semi)
            {
                b.Quad(cutBottomRight, cutBottomRight, cutBottomRight, cutBottomRight, white);
            }
            else
            {
                b.Quad(cutBottomRight, cutTopRight, rtr, rbr, white);
            }
            b.SetPart(-1);
        }

        /// <summary>
        /// For broken glass: where every corner is on its pane in metres (from the middle; x to the side, y up), the number of the pane, and how far it is from
        /// the four edges (left, top, right, below).
        /// </summary>
        private static void PanePlaces(Mesh mesh, Vector3[] v)
        {
            Vector4[] place = new Vector4[v.Length];
            Vector4[] edges = new Vector4[v.Length];
            for (int pane = 0; pane * 4 + 3 < v.Length; pane++)
            {
                int f = pane * 4;
                Vector3 centre = (v[f] + v[f + 1] + v[f + 2] + v[f + 3]) * 0.25f;
                Vector3 side = (v[f + 3] - v[f]).normalized;
                Vector3 up = Vector3.ProjectOnPlane(v[f + 1] + v[f + 2] - v[f] - v[f + 3], side).normalized;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 from = v[f + i] - centre;
                    place[f + i] = new Vector4(Vector3.Dot(from, side), Vector3.Dot(from, up), pane, 0f);
                    for (int e = 0; e < 4; e++)
                    {
                        Vector3 a = v[f + e];
                        Vector3 along = (v[f + (e + 1) % 4] - a).normalized;
                        edges[f + i][e] = Vector3.Cross(v[f + i] - a, along).magnitude;
                    }
                }
            }
            mesh.SetUVs(0, place);
            mesh.SetUVs(1, edges);
        }

        /// <summary>The mirror faces in one mesh: interior mirror uses the middle of the picture, side mirrors its left and right parts.</summary>
        private static void BuildMirrorGlass(CarMeshBuilder b, VehicleStyle s)
        {
            float mz = s.windshieldBottomZ - 0.12f - 0.065f;
            if (s.shape == VehicleShape.Semi)
            {
                // Two tall ones, each with a picture of its own: a trailer hides everything behind the middle.
                for (int side = -1; side <= 1; side += 2)
                {
                    float near = side * (s.halfWidth + 0.05f);
                    float far = side * (s.halfWidth + 0.25f);
                    AddMirrorQuad(b, new Vector3(Mathf.Max(near, far), s.beltY + TruckMirrorLow, mz), new Vector3(Mathf.Min(near, far), s.beltY + TruckMirrorHigh, mz), 0f, 1f);
                }
                return;
            }
            for (int side = -1; side <= 1 && !s.Open; side += 2)
            {
                float x0 = side * (s.halfWidth + 0.03f);
                float x1 = side * (s.halfWidth + 0.18f);
                Vector3 a = new Vector3(x0, s.beltY + 0.055f, mz);
                Vector3 c = new Vector3(x1, s.beltY + 0.15f, mz);
                AddMirrorQuad(b, new Vector3(Mathf.Max(x0, x1), a.y, mz), new Vector3(Mathf.Min(x0, x1), c.y, mz), side < 0 ? 0.7f : 0f, side < 0 ? 1f : 0.3f);
            }
            Vector3 inner = new Vector3(0f, s.roofY - CabinLayout.Lining - 0.075f, s.roofFrontZ - 0.024f);
            AddMirrorQuad(b, inner + new Vector3(0.115f, -0.028f, 0f), inner + new Vector3(-0.115f, 0.028f, 0f), 0.2f, 0.8f);
        }

        public const float TruckMirrorLow = 0.04f;
        public const float TruckMirrorHigh = 0.46f;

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

        // ---------------------------------------------------------------- doors, also used by the interior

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
    }
}
