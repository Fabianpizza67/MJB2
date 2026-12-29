using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How much of a car is drawn: simple shapes far away and on slow computers, trims and lamps in detail close by on High.</summary>
    public enum CarDetail : byte
    {
        Far,
        Simple,
        High
    }

    /// <summary>
    /// Builds the outside of one car out of its <see cref="CarBodyShape"/>: the sides with real wheel arches, hood, boot, nose and tail (this
    /// file), the roof and pillars, and the details. The three levels of detail look at the same surface with more or fewer points.
    /// </summary>
    public sealed partial class CarBodyBuilder
    {
        private static readonly float[][] Rows =
        {
            new[] { 0f, 0.1f, 0.5f, 0.8f, 1f },
            new[] { 0f, 0.1f, 0.24f, 0.5f, 0.74f, 0.9f, 1f },
            new[] { 0f, 0.04f, 0.1f, 0.17f, 0.24f, 0.37f, 0.5f, 0.62f, 0.74f, 0.82f, 0.9f, 0.96f, 1f }
        };
        /// <summary>From the middle to the edge; the other half is the mirror image.</summary>
        private static readonly float[][] Across =
        {
            new[] { 0.3f, 0.66f, 1f },
            new[] { 0.3f, 0.6f, 0.85f, 1f },
            new[] { 0f, 0.15f, 0.3f, 0.42f, 0.54f, 0.66f, 0.76f, 0.85f, 0.93f, 1f }
        };
        /// <summary>The same with a cut in the middle and at the edge of the back doors.</summary>
        private static readonly float[][] VanAcross =
        {
            new[] { 0f, 0.3f, 0.6f, 1f },
            new[] { 0f, 0.3f, 0.6f, 0.85f, 1f },
            new[] { 0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.68f, 0.76f, 0.85f, 0.93f, 1f }
        };
        private static readonly int[] ArchPieces = { 4, 6, 14 };
        private static readonly float[] LongestPiece = { 2f, 0.5f, 0.16f };
        private const float LidEdge = 0.85f;
        /// <summary>Below this height the nose and the tail are bumper, above it lid.</summary>
        private const float BumperTop = 0.5f;
        private const float SillTop = 0.1f;
        private const float CladdingTop = 0.24f;
        private const float FrontWellDepth = 0.5f;
        private const float RearWellDepth = 0.32f;
        private const float SmoothDegrees = 38f;

        public static readonly Color32 Trim = new Color32(30, 31, 34, 20);
        public static readonly Color32 Dark = new Color32(18, 18, 20, 60);
        private static readonly Color32 TrimLight = new Color32(70, 72, 76, 90);
        private static readonly Color32 Lining = new Color32(38, 38, 40, 0);
        private static readonly Color32 Well = new Color32(12, 12, 13, 0);
        private static readonly Color32 Steel = new Color32(96, 98, 102, 120);
        private static readonly Color32 Chrome = new Color32(176, 180, 186, 230);

        private readonly CarMeshBuilder b;
        private readonly VehicleStyle s;
        private readonly CarBodyShape c;
        private readonly CarDetail detail;
        private readonly Color32 paint;
        private readonly float[] rows;
        private readonly float[] across;
        private readonly float hoodRear;
        /// <summary>A van has two doors at the back instead of a boot lid, and an inside of its own.</summary>
        private readonly bool van;
        /// <summary>Behind the cab of a truck lies only its frame: no boot, no lid.</summary>
        private readonly bool frame;
        private readonly float rearFront;
        private readonly List<float> cuts;

        public CarBodyBuilder(CarMeshBuilder builder, CarBodyShape shape, CarDetail detail, Color32 paint)
        {
            b = builder;
            c = shape;
            s = shape.s;
            this.detail = detail;
            this.paint = paint;
            rows = Rows[(int)detail];
            frame = s.shape == VehicleShape.Truck || s.shape == VehicleShape.Semi;
            van = s.shape == VehicleShape.Van && s.boxTop > 0f;
            across = Mirrored(van ? VanAcross[(int)detail] : Across[(int)detail]);
            // The same numbers the interior cuts its doors with.
            hoodRear = s.windshieldBottomZ - 0.04f;
            rearFront = Mathf.Max(s.rearGlassBottomZ, -s.halfLength + 0.24f);
            cuts = Stations();
        }

        public void Build()
        {
            int from = b.VertexCount;
            b.Region = 1;
            Ends(1);
            TopOf(1);
            b.Region = 2;
            Ends(-1);
            TopOf(-1);
            b.Region = 3;
            Side(-1);
            b.Region = 4;
            Side(1);
            b.Region = 0;
            b.SetPart(-1);
            Roof();
            b.Smooth(from, SmoothDegrees);
            Inside();
            Cabin();
            Details();
            b.SetPart(-1);
            b.Region = 0;
        }

        private static float[] Mirrored(float[] half)
        {
            List<float> all = new List<float>();
            for (int i = half.Length - 1; i >= 0; i--)
            {
                if (half[i] > 0f)
                {
                    all.Add(-half[i]);
                }
            }
            all.AddRange(half);
            return all.ToArray();
        }

        // ---------------------------------------------------------------- sides

        /// <summary>The places along the car where the side is cut: doors, glass, both ends of every arch, and points between them.</summary>
        private List<float> Stations()
        {
            List<float> at = new List<float>
            {
                c.tailTopZ, s.rearGlassBottomZ, VehicleModelMeshes.DoorLine(s), VehicleModelMeshes.FrontDoorEnd(s, hoodRear), s.windshieldBottomZ, c.noseTopZ
            };
            if (s.rearDoors)
            {
                at.Add(VehicleModelMeshes.RearDoorStart(s, rearFront));
            }
            int pieces = ArchPieces[(int)detail];
            for (int i = 0; i <= pieces; i++)
            {
                // Evenly round the arch, not evenly along the car.
                float dz = -Mathf.Cos(i * Mathf.PI / pieces) * c.archRadius;
                at.Add(s.frontAxleZ + dz);
                at.Add(s.rearAxleZ + dz);
            }
            at.Sort();
            List<float> all = new List<float> { at[0] };
            float longest = LongestPiece[(int)detail];
            for (int i = 1; i < at.Count; i++)
            {
                float start = all[all.Count - 1];
                float gap = at[i] - start;
                if (gap < 0.004f)
                {
                    continue;
                }
                int parts = Mathf.CeilToInt(gap / longest);
                for (int k = 1; k <= parts; k++)
                {
                    all.Add(start + gap * k / parts);
                }
            }
            return all;
        }

        /// <summary>A point of the side in the column of a station; past the wheels the columns lean towards the rounded corners.</summary>
        private Vector3 SidePoint(int side, float station, float v, bool arch)
        {
            float z = station;
            float front = s.frontAxleZ + c.archRadius;
            float rear = s.rearAxleZ - c.archRadius;
            float y = Mathf.Lerp(s.bottomY, c.Top(station), v);
            if (station > front + 0.003f)
            {
                z = Mathf.Lerp(front, c.CornerZ(1, v), (station - front) / (c.noseTopZ - front));
            }
            else if (station < rear - 0.003f)
            {
                z = Mathf.Lerp(rear, c.CornerZ(-1, v), (rear - station) / (rear - c.tailTopZ));
            }
            if (arch)
            {
                float edge = c.ArchY(station);
                if (y < edge)
                {
                    y = edge;
                    v = Mathf.InverseLerp(s.bottomY, c.Top(station), y);
                }
            }
            return new Vector3(side * c.HalfWidth(v, z), y, z);
        }

        private void Side(int side)
        {
            Vector3 outward = new Vector3(side, 0.15f, 0f);
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float za = cuts[i];
                float zb = cuts[i + 1];
                float middle = (za + zb) * 0.5f;
                bool arch = c.InArch(middle);
                for (int r = 0; r + 1 < rows.Length; r++)
                {
                    float v = (rows[r] + rows[r + 1]) * 0.5f;
                    b.SetPart(SidePart(side, middle, v));
                    b.Face(SidePoint(side, za, rows[r], arch), SidePoint(side, za, rows[r + 1], arch), SidePoint(side, zb, rows[r + 1], arch), SidePoint(side, zb, rows[r], arch),
                        outward, LowerColour(v));
                }
            }
            b.SetPart(-1);
        }

        private Color32 LowerColour(float v)
        {
            return v < SillTop || c.cladding && v < CladdingTop ? Trim : paint;
        }

        private int SidePart(int side, float z, float v)
        {
            if (z > s.frontAxleZ + c.archRadius)
            {
                return v < BumperTop ? VehicleLooseParts.FrontBumper : -1;
            }
            if (z < s.rearAxleZ - c.archRadius)
            {
                return v < BumperTop ? VehicleLooseParts.RearBumper : -1;
            }
            return v < SillTop ? -1 : DoorAt(side, z);
        }

        /// <summary>The door at a place along the side, or -1.</summary>
        private int DoorAt(int side, float z)
        {
            if (z > VehicleModelMeshes.DoorLine(s))
            {
                return z < VehicleModelMeshes.FrontDoorEnd(s, hoodRear) ? VehicleModelMeshes.FrontDoor(side) : -1;
            }
            return s.rearDoors && z > VehicleModelMeshes.RearDoorStart(s, rearFront) ? VehicleModelMeshes.RearDoor(side) : -1;
        }

        // ---------------------------------------------------------------- hood, boot, nose, tail

        /// <summary>A point on the hood or the boot lid; towards the end it bows out to the rounded nose.</summary>
        private Vector3 TopPoint(int dir, float f, float station)
        {
            float from = dir > 0 ? s.windshieldBottomZ : s.rearGlassBottomZ;
            float to = dir > 0 ? c.noseTopZ : c.tailTopZ;
            float t = Mathf.Clamp01((station - from) / (to - from));
            return new Vector3(f * c.HalfWidth(1f, station), c.HoodY(f, station), station + c.Bow(dir, f) * t * t);
        }

        private void TopOf(int dir)
        {
            if (van && dir < 0)
            {
                return;
            }
            float from = dir > 0 ? s.windshieldBottomZ : c.tailTopZ;
            float to = dir > 0 ? c.noseTopZ : s.rearGlassBottomZ;
            int lid = dir > 0 ? VehicleLooseParts.Hood : frame ? -1 : VehicleLooseParts.Boot;
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float za = cuts[i];
                float zb = cuts[i + 1];
                if (za < from - 0.005f || zb > to + 0.005f)
                {
                    continue;
                }
                for (int k = 0; k + 1 < across.Length; k++)
                {
                    float f = Mathf.Abs(across[k] + across[k + 1]) * 0.5f;
                    b.SetPart(f < LidEdge ? lid : -1);
                    b.Face(TopPoint(dir, across[k], za), TopPoint(dir, across[k], zb), TopPoint(dir, across[k + 1], zb), TopPoint(dir, across[k + 1], za), Vector3.up, frame && dir < 0 ? Trim : paint);
                }
            }
            b.SetPart(-1);
        }

        private void Ends(int dir)
        {
            for (int r = 0; r + 1 < rows.Length; r++)
            {
                float v = (rows[r] + rows[r + 1]) * 0.5f;
                for (int k = 0; k + 1 < across.Length; k++)
                {
                    float f = (across[k] + across[k + 1]) * 0.5f;
                    b.SetPart(EndPart(dir, f, v));
                    b.Face(c.End(dir, across[k], rows[r]), c.End(dir, across[k], rows[r + 1]), c.End(dir, across[k + 1], rows[r + 1]), c.End(dir, across[k + 1], rows[r]),
                        new Vector3(f, 0.05f, dir), LowerColour(v));
                }
            }
            b.SetPart(-1);
        }

        private int EndPart(int dir, float f, float v)
        {
            if (v < BumperTop)
            {
                return dir > 0 ? VehicleLooseParts.FrontBumper : VehicleLooseParts.RearBumper;
            }
            return dir < 0 && !frame && Mathf.Abs(f) < (van ? 0.6f : LidEdge) ? VehicleLooseParts.Boot : -1;
        }

        // ---------------------------------------------------------------- what is behind the skin

        /// <summary>Wheel housings, the floor, and the dark spaces that show when a lid or a bumper is gone.</summary>
        private void Inside()
        {
            b.Region = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                Housing(side, s.frontAxleZ, FrontWellDepth);
                Housing(side, s.rearAxleZ, RearWellDepth);
            }
            float y = s.bottomY + 0.005f;
            float inner = s.halfWidth - FrontWellDepth;
            float outer = s.halfWidth - 0.055f;
            float front = c.CornerZ(1, 0f);
            float rear = c.CornerZ(-1, 0f);
            Floor(-inner, inner, rear, front, y);
            for (int side = -1; side <= 1; side += 2)
            {
                Floor(side * inner, side * outer, rear, s.rearAxleZ - c.archRadius, y);
                Floor(side * inner, side * outer, s.rearAxleZ + c.archRadius, s.frontAxleZ - c.archRadius, y);
                Floor(side * inner, side * outer, s.frontAxleZ + c.archRadius, front, y);
            }
            if (detail == CarDetail.Far)
            {
                return;
            }
            for (int dir = -1; dir <= 1; dir += 2)
            {
                // The wall and the steel beam behind a bumper.
                float z = dir > 0 ? s.frontAxleZ + c.archRadius + 0.02f : s.rearAxleZ - c.archRadius - 0.02f;
                float x = c.HalfWidth(0.5f, z) - 0.03f;
                float top = van && dir < 0 ? VanCargo.Floor - 0.02f : Mathf.Min(c.Base(z), c.EndTop(dir)) - 0.06f;
                b.Face(new Vector3(-x, s.bottomY, z), new Vector3(-x, top, z), new Vector3(x, top, z), new Vector3(x, s.bottomY, z), new Vector3(0f, 0f, dir), Well);
                float a = dir * (s.halfLength - 0.17f);
                float e = dir * (s.halfLength - 0.09f);
                // No wider than the straight middle of the bumper.
                float wide = s.halfWidth * 0.5f;
                b.Box(new Vector3(-wide, s.bottomY + 0.07f, Mathf.Min(a, e)), new Vector3(wide, s.bottomY + 0.18f, Mathf.Max(a, e)), Steel);
            }
            EngineBay();
            BootSpace();
        }

        private void Floor(float x0, float x1, float z0, float z1, float y)
        {
            b.Face(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.down, Well);
        }

        /// <summary>The dark bowl a wheel turns in, seen from the road and, with the hood gone, from above.</summary>
        private void Housing(int side, float axle, float depth)
        {
            int pieces = ArchPieces[(int)detail];
            float innerX = side * (s.halfWidth - depth);
            // Inwards it gets lower: there it has to fit under the hood.
            float innerRadius = c.archRadius - 0.08f;
            float foot = s.bottomY;
            Vector3 toRoad = new Vector3(side, 0f, 0f);
            Vector3 centre = new Vector3(innerX, s.wheelRadius, axle);
            Vector3 lastOut = default;
            Vector3 lastIn = default;
            for (int i = -1; i <= pieces + 1; i++)
            {
                float angle = Mathf.Clamp(i, 0, pieces) * Mathf.PI / pieces;
                float dz = -Mathf.Cos(angle);
                float dy = Mathf.Sin(angle);
                bool low = i < 0 || i > pieces;
                float z = axle + dz * c.archRadius;
                float y = low ? foot : s.wheelRadius + dy * c.archRadius;
                Vector3 outer = new Vector3(side * (c.HalfWidth(c.V(y, z), z) - 0.002f), y, z);
                Vector3 inner = new Vector3(innerX, low ? foot : s.wheelRadius + dy * innerRadius, axle + dz * innerRadius);
                if (i >= 0)
                {
                    Vector3 inward = new Vector3(0f, s.wheelRadius - (outer.y + lastOut.y) * 0.5f, axle - (outer.z + lastOut.z) * 0.5f);
                    b.Face(lastOut, outer, inner, lastIn, inward, Well);
                    b.Tri(centre, lastIn, inner, toRoad, Well);
                    if (detail != CarDetail.Far)
                    {
                        b.Face(lastOut, outer, inner, lastIn, -inward, Well);
                    }
                }
                lastOut = outer;
                lastIn = inner;
            }
            if (axle < 0f && detail != CarDetail.Far)
            {
                Liner(side, axle, pieces);
            }
            for (int end = -1; end <= 1; end += 2)
            {
                float z = axle + end * innerRadius;
                b.Face(centre, new Vector3(innerX, s.wheelRadius, z), new Vector3(innerX, foot, z), new Vector3(innerX, foot, axle), toRoad, Well);
            }
        }

        /// <summary>A ring just inside the rear arch: it hides the lining of the rear door, which reaches into the space over the wheel.</summary>
        private void Liner(int side, float axle, int pieces)
        {
            float x = side * (s.halfWidth - 0.042f);
            float low = s.wheelRadius + 0.012f;
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * Mathf.PI / pieces;
                float a1 = (i + 1) * Mathf.PI / pieces;
                b.Face(RingPoint(x, axle, a0, low), RingPoint(x, axle, a0, c.archRadius), RingPoint(x, axle, a1, c.archRadius), RingPoint(x, axle, a1, low), new Vector3(side, 0f, 0f), Well);
            }
            for (int end = -1; end <= 1; end += 2)
            {
                float z0 = axle + end * low;
                float z1 = axle + end * c.archRadius;
                b.Face(new Vector3(x, s.bottomY, z0), new Vector3(x, s.wheelRadius, z0), new Vector3(x, s.wheelRadius, z1), new Vector3(x, s.bottomY, z1), new Vector3(side, 0f, 0f), Well);
            }
        }

        private Vector3 RingPoint(float x, float axle, float angle, float radius)
        {
            return new Vector3(x, s.wheelRadius + Mathf.Sin(angle) * radius, axle - Mathf.Cos(angle) * radius);
        }

        /// <summary>Under the hood: a dark floor with a block of engine, a flat cover in an electric car, or an empty tub when the engine sits behind the seats.</summary>
        private void EngineBay()
        {
            b.Region = 1;
            float front = c.noseTopZ - 0.02f;
            float y = c.noseY - 0.17f;
            float x = s.halfWidth * 0.82f;
            b.Face(new Vector3(-x, y, hoodRear), new Vector3(-x, y, front), new Vector3(x, y, front), new Vector3(x, y, hoodRear), Vector3.up, Dark);
            if (s.shape == VehicleShape.Coupe)
            {
                return;
            }
            float wide = s.halfWidth - FrontWellDepth + 0.04f;
            float middle = (hoodRear + front) * 0.5f;
            float height = s.electric ? 0.05f : 0.11f;
            b.Box(new Vector3(-wide * 0.8f, y, middle - 0.2f), new Vector3(wide * 0.8f, y + height, middle + 0.2f), Steel, false);
            b.Box(new Vector3(wide * 0.86f, y, middle - 0.1f), new Vector3(wide, y + 0.08f, middle + 0.1f), Trim, false);
        }

        private void BootSpace()
        {
            if (van || frame)
            {
                return;
            }
            b.Region = 2;
            float wide = s.halfWidth - RearWellDepth;
            float back = -s.halfLength + 0.22f;
            float y = s.bottomY + 0.28f;
            float top = s.beltY - 0.05f;
            float wall = rearFront - 0.01f;
            b.Face(new Vector3(-wide, y, back), new Vector3(-wide, y, rearFront), new Vector3(wide, y, rearFront), new Vector3(wide, y, back), Vector3.up, Lining);
            b.Face(new Vector3(-wide, y, wall), new Vector3(-wide, top, wall), new Vector3(wide, top, wall), new Vector3(wide, y, wall), Vector3.back, Lining);
            b.Region = 0;
        }
    }
}
