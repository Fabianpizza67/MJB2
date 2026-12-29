using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How much of an interior is built.</summary>
    public enum InteriorDetail : byte
    {
        /// <summary>For cars you only see from outside, and all cars on Low: every part is there, without buttons and stitching.</summary>
        Simple = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// The inside of a car, built from code: dashboard, instrument hood, console, seats, doors, lining, pillars and pedals, with a steering
    /// wheel of its own. Cars with the same model and materials share one mesh. This file: what belongs together and the shell; the
    /// dashboard, the seats, the doors and the steering wheel have their own files.
    /// </summary>
    public sealed partial class InteriorMeshes
    {
        public readonly CabinLayout cabin;
        public readonly InteriorMesh body;
        public readonly Mesh steeringWheel;

        private static readonly Dictionary<ulong, InteriorMeshes> Cache = new Dictionary<ulong, InteriorMeshes>();
        private static int cacheGeneration = -1;

        private readonly InteriorBuilder b = new InteriorBuilder();
        private readonly InteriorMaterials m;
        private readonly int detail;
        private readonly bool cheap;
        private readonly bool top;
        private readonly bool electric;

        public static InteriorDetail DetailFor(bool localInside)
        {
            return !localInside || QualityTier.Current == GraphicsPreset.Low ? InteriorDetail.Simple
                : QualityTier.Current == GraphicsPreset.Medium ? InteriorDetail.Medium : InteriorDetail.High;
        }

        /// <summary>The shared interior of a model with these materials. The ambient light is not part of the mesh (see VehicleVisual).</summary>
        public static InteriorMeshes Get(int modelIndex, CarInterior interior, InteriorDetail detail)
        {
            if (cacheGeneration != VehicleConfigStore.Generation)
            {
                Cache.Clear();
                cacheGeneration = VehicleConfigStore.Generation;
            }
            ulong key = ((ulong)modelIndex << 40) | ((ulong)detail << 36) | (interior.Pack() & 0xFFFFFFFFUL);
            if (!Cache.TryGetValue(key, out InteriorMeshes meshes))
            {
                meshes = new InteriorMeshes(VehicleConfigStore.Current.Model(modelIndex), interior, detail);
                Cache[key] = meshes;
            }
            return meshes;
        }

        private InteriorMeshes(VehicleModelConfig model, in CarInterior interior, InteriorDetail wanted)
        {
            cabin = new CabinLayout(model);
            m = new InteriorMaterials(cabin.level, interior);
            detail = (int)wanted;
            cheap = cabin.level == CabinLevel.Cheap;
            top = cabin.level == CabinLevel.Top;
            electric = model.Energy == EnergyKind.Electric;

            Shell();
            Dashboard();
            Console();
            Pedals();
            Seats();
            Doors();
            body = b.Finish(model.id + " interior " + wanted, cabin.floorY, cabin.beltY);

            InteriorBuilder wheel = new InteriorBuilder();
            SteeringWheel(wheel);
            steeringWheel = wheel.FinishPlain(model.id + " steering wheel " + wanted);
        }

        public int Triangles => body.Triangles + (int)(steeringWheel.GetIndexCount(0) / 3);

        private static Vector3 V(float x, float y, float z)
        {
            return new Vector3(x, y, z);
        }

        /// <summary>Floor, lining, pillars, rails, sun visors, the mirror and what is behind the seats.</summary>
        private void Shell()
        {
            VehicleStyle s = cabin.style;
            float x = cabin.sideX;
            float floor = cabin.floorY;
            float front = cabin.dashFront;
            float rear = cabin.rearZ;
            b.Quad(V(-x, floor, rear), V(-x, floor, front), V(x, floor, front), V(x, floor, rear), m.carpet);
            // The wall in front of the feet, leaning away from them.
            float wall = cabin.dashBack + 0.36f;
            b.Quad(V(-x, floor, Mathf.Min(wall, front) - 0.1f), V(-x, cabin.beltY - 0.05f, Mathf.Min(wall + 0.1f, front)), V(x, cabin.beltY - 0.05f, Mathf.Min(wall + 0.1f, front)),
                V(x, floor, Mathf.Min(wall, front) - 0.1f), m.carpet);

            // Lining: a little lower at the sides than in the middle.
            float roofX = s.halfWidth - s.cabinInset - 0.02f;
            float y = cabin.roofY;
            Vector3[][] rows = new Vector3[4][];
            for (int j = 0; j < rows.Length; j++)
            {
                float z = Mathf.Lerp(s.roofRearZ, s.roofFrontZ, j / 3f);
                float drop = j == 0 || j == 3 ? 0.014f : 0f;
                rows[j] = new[] { V(-roofX, y - 0.03f, z), V(-roofX * 0.8f, y - 0.006f - drop, z), V(0f, y - drop, z), V(roofX * 0.8f, y - 0.006f - drop, z), V(roofX, y - 0.03f, z) };
            }
            b.Skin(rows, V(0f, y - 0.5f, (s.roofFrontZ + s.roofRearZ) * 0.5f), false, false, m.lining);

            for (int side = -1; side <= 1; side += 2)
            {
                float bx = side * (s.halfWidth - 0.075f);
                float tx = side * (roofX - 0.025f);
                Pillar(V(bx, cabin.beltY, s.windshieldBottomZ - 0.045f), V(tx, y, s.roofFrontZ - 0.02f), 0.05f, 0.062f);
                // Behind the rear window's slope over its whole length, so nothing of it shows through the glass from outside.
                Vector3 low = V(bx, cabin.beltY, s.rearGlassBottomZ);
                Vector3 high = V(tx, y, s.roofRearZ);
                Vector3 inward = Vector3.Cross(high - low, Vector3.right).normalized * (0.065f + 0.012f);
                inward = inward.z < 0f ? -inward : inward;
                Pillar(low + inward, high + inward, 0.05f, 0.13f);
                if (s.shape != VehicleShape.Coupe)
                {
                    // Right behind the dark strip between the doors on the outside.
                    float line = VehicleModelMeshes.DoorLine(s);
                    float under = Mathf.Lerp(s.roofFrontZ, s.roofRearZ, Mathf.InverseLerp(s.windshieldBottomZ, s.rearGlassBottomZ, line));
                    Pillar(V(bx, cabin.beltY, line), V(tx, y, under), 0.045f, 0.085f);
                }
                // The rail over the side windows.
                Vector3[] rail = { V(tx, y - 0.018f, s.roofRearZ), V(tx, y - 0.018f, s.roofFrontZ) };
                b.Tube(rail, 0.026f, detail > 0 ? 8 : 5, false, m.lining);
                if (detail > 0)
                {
                    // Sun visor and, for passengers, a grab handle.
                    b.RoundBox(V(side * 0.36f, y - 0.028f, s.roofFrontZ - 0.085f), V(0.36f, 0.016f, 0.14f), 0.007f, Quaternion.Euler(-6f, 0f, 0f), 1, m.lining.Shade(0.93f));
                    if (side > 0 || s.rearDoors)
                    {
                        float hz = side > 0 ? cabin.seats.frontRowZ + 0.1f : cabin.seats.rearRowZ + 0.1f;
                        b.Tube(new[] { V(tx - side * 0.02f, y - 0.03f, hz - 0.09f), V(tx - side * 0.045f, y - 0.06f, hz - 0.06f), V(tx - side * 0.045f, y - 0.06f, hz + 0.06f), V(tx - side * 0.02f, y - 0.03f, hz + 0.09f) },
                            0.009f, 6, false, m.lining.Shade(0.8f));
                    }
                }
            }
            if (detail > 0)
            {
                // Reading light between the visors.
                b.RoundBox(V(0f, y - 0.014f, s.roofFrontZ - 0.2f), V(0.16f, 0.018f, 0.09f), 0.008f, Quaternion.identity, 1, m.plastic);
                b.RoundBox(V(0f, y - 0.025f, s.roofFrontZ - 0.2f), V(0.09f, 0.006f, 0.05f), 0.002f, Quaternion.identity, 1, new InteriorPaint(InteriorSurface.Glass, 220, 218, 205, 120));
            }

            // Inner mirror: the housing on a short stem. The glass itself is drawn by VehicleMirrors.
            Vector3 mirror = cabin.innerMirror;
            if (s.shape == VehicleShape.Semi)
            {
                // Nothing to see behind the cab of a truck: no mirror inside.
                Bunk(s, x, floor);
                return;
            }
            b.RoundBox(mirror + V(0f, 0f, 0.013f), V(0.25f, 0.07f, 0.03f), 0.016f, Quaternion.identity, detail > 0 ? 2 : 1, m.plastic);
            b.Tube(new[] { mirror + V(0f, 0.01f, 0.02f), mirror + V(0f, 0.06f, 0.035f) }, 0.009f, 6, false, m.plastic);

            Behind(s, x, floor, rear);
            if (top)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    // A soft light line in the footwells.
                    b.LightStrip(new[] { V(side * 0.12f, floor + 0.2f, cabin.dashBack + 0.16f), V(side * (x - 0.08f), floor + 0.2f, cabin.dashBack + 0.16f) }, 0.004f, 4);
                }
            }
        }

        private void Pillar(Vector3 from, Vector3 to, float thick, float wide)
        {
            Vector3 way = to - from;
            Quaternion turn = Quaternion.LookRotation(Vector3.Cross(Vector3.right, way).normalized, way.normalized);
            b.RoundBox((from + to) * 0.5f, V(thick, way.magnitude + 0.02f, wide), 0.018f, turn, 1, m.lining.Shade(0.95f));
        }

        /// <summary>The shelf under the rear window, or the cover over the luggage.</summary>
        private void Behind(VehicleStyle s, float x, float floor, float rear)
        {
            VehicleLayout seats = cabin.seats;
            float from = (seats.seats > 2 ? seats.rearRowZ : seats.frontRowZ) - 0.42f;
            float y = cabin.beltY - 0.03f;
            if (from > rear + 0.02f)
            {
                b.RoundBox(V(0f, y, (from + rear) * 0.5f), V(2f * x - 0.02f, 0.03f, from - rear), 0.01f, Quaternion.identity, 1, m.dashLow);
            }
            b.Quad(V(-x, floor, Mathf.Min(from, rear + 0.3f)), V(-x, y, Mathf.Min(from, rear + 0.3f)), V(x, y, Mathf.Min(from, rear + 0.3f)), V(x, floor, Mathf.Min(from, rear + 0.3f)), m.carpet);
        }

        private void Pedals()
        {
            float z = cabin.dashBack + 0.2f;
            float y = cabin.floorY + 0.12f;
            InteriorPaint face = top ? m.metal : m.dark;
            Quaternion lean = Quaternion.Euler(28f, 0f, 0f);
            // Accelerator on the right, brake in the middle; a clutch only in cheap cars with an engine.
            b.RoundBox(V(cabin.driverX + 0.13f, y - 0.015f, z), V(0.05f, 0.14f, 0.014f), 0.005f, lean, 1, face);
            b.RoundBox(V(cabin.driverX + 0.02f, y + 0.02f, z - 0.02f), V(electric || !cheap ? 0.1f : 0.07f, 0.06f, 0.014f), 0.005f, lean, 1, face);
            if (cheap && !electric)
            {
                b.RoundBox(V(cabin.driverX - 0.1f, y + 0.02f, z - 0.02f), V(0.07f, 0.06f, 0.014f), 0.005f, lean, 1, face);
            }
            if (detail > 0)
            {
                b.Tube(new[] { V(cabin.driverX + 0.02f, y + 0.03f, z - 0.01f), V(cabin.driverX + 0.02f, y + 0.2f, z + 0.06f) }, 0.008f, 5, false, m.dark);
                b.RoundBox(V(cabin.driverX - 0.2f, y - 0.02f, z + 0.02f), V(0.08f, 0.2f, 0.015f), 0.005f, lean, 1, m.dark);
                // Mats with an edge.
                for (int i = 0; i < Mathf.Min(2, cabin.seats.seats); i++)
                {
                    b.RoundBox(V(cabin.seats.seatTop[i].x, cabin.floorY + 0.006f, cabin.dashBack - 0.06f), V(0.42f, 0.012f, 0.46f), 0.005f, Quaternion.identity, 1, m.carpet.Shade(0.7f));
                }
            }
        }
    }
}
