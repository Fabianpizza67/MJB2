using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The seatbelts of a car as one mesh: a buckle beside every seat, and per seat a strap that hangs next to the backrest, or runs over the
    /// shoulder, the chest and the lap of whoever wears it. Cars of the same model with the same belts on share the mesh.
    /// </summary>
    public static class SeatBelts
    {
        private const float HalfStrap = 0.024f;
        private const int Between = 4;
        private static readonly InteriorPaint Strap = new InteriorPaint(InteriorSurface.Fabric, 74, 76, 80, 0);
        private static readonly InteriorPaint Holder = new InteriorPaint(InteriorSurface.Plastic, 22, 22, 24, 30);
        private static readonly InteriorPaint Button = new InteriorPaint(InteriorSurface.Plastic, 205, 34, 26, 60, 0.6f);
        private static readonly InteriorPaint Tongue = new InteriorPaint(InteriorSurface.Metal, 165, 168, 172, 190);
        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();
        private static int generation = -1;

        /// <summary>The belts of a model; <paramref name="worn"/> has one bit per seat whose belt is on.</summary>
        public static Mesh Get(int model, byte worn)
        {
            if (generation != VehicleConfigStore.Generation)
            {
                Cache.Clear();
                generation = VehicleConfigStore.Generation;
            }
            int key = model << 8 | worn;
            if (!Cache.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                CabinLayout cabin = new CabinLayout(VehicleConfigStore.Current.Model(model));
                mesh = Build(cabin, worn);
                mesh.name = VehicleConfigStore.Current.Model(model).id + " belts " + worn;
                Cache[key] = mesh;
            }
            return mesh;
        }

        /// <summary>Which side of the seat the strap comes from: the window side; the middle seat takes it from the right.</summary>
        public static float SideOf(CabinLayout cabin, int seat)
        {
            return cabin.SeatTop(seat).x < -0.01f ? -1f : 1f;
        }

        /// <summary>Where the strap comes out, beside or behind the shoulder.</summary>
        public static Vector3 Anchor(CabinLayout cabin, int seat)
        {
            Vector3 top = cabin.SeatTop(seat);
            float side = SideOf(cabin, seat);
            bool middle = Mathf.Abs(top.x) < 0.01f;
            float y = top.y + 0.6f;
            float z = top.z - (seat < 2 ? 0.3f : 0.36f);
            y = Mathf.Min(y, cabin.CeilingAt(z) - 0.07f);
            float x = middle ? 0.14f : side * (cabin.HalfWidthAt(y) - 0.025f);
            return new Vector3(x, y, z);
        }

        private static Mesh Build(CabinLayout cabin, byte worn)
        {
            InteriorBuilder b = new InteriorBuilder();
            for (int seat = 0; seat < cabin.seats.seats; seat++)
            {
                Buckle(b, cabin, seat);
                bool on = (worn & (1 << seat)) != 0;
                Vector3 anchor = Anchor(cabin, seat);
                b.RoundBox(anchor, new Vector3(0.03f, 0.05f, 0.04f), 0.008f, Quaternion.identity, 1, Holder);
                if (on)
                {
                    Worn(b, cabin, seat, anchor);
                }
                else
                {
                    Hanging(b, cabin, seat, anchor);
                }
            }
            return b.Finish("belts", cabin.floorY, cabin.beltY).mesh;
        }

        private static CabinPanel BuckleOf(CabinLayout cabin, int seat)
        {
            CabinControls.Place(cabin, CabinControls.BeltOf(seat), out CabinPanel place);
            return place;
        }

        private static void Buckle(InteriorBuilder b, CabinLayout cabin, int seat)
        {
            CabinPanel p = BuckleOf(cabin, seat);
            Quaternion r = p.rotation;
            b.RoundBox(p.centre + r * new Vector3(0f, 0f, 0.03f), new Vector3(0.036f, 0.028f, 0.06f), 0.008f, r, 1, Holder);
            b.RoundBox(p.centre + r * new Vector3(0f, 0f, 0.001f), new Vector3(0.028f, 0.018f, 0.008f), 0.003f, r, 1, Button);
        }

        /// <summary>The place low on the window side where the lap part is fixed.</summary>
        private static Vector3 Low(CabinLayout cabin, int seat)
        {
            Vector3 top = cabin.SeatTop(seat);
            bool middle = Mathf.Abs(top.x) < 0.01f;
            return new Vector3(top.x + SideOf(cabin, seat) * (middle ? 0.13f : 0.238f), top.y + 0.02f, top.z - 0.17f);
        }

        private static void Worn(InteriorBuilder b, CabinLayout cabin, int seat, Vector3 anchor)
        {
            Vector3 top = cabin.SeatTop(seat);
            float side = SideOf(cabin, seat);
            Vector3 buckle = BuckleOf(cabin, seat).centre + new Vector3(0f, 0.02f, 0f);
            // The back leans; heights are measured along it from the hips.
            Quaternion lean = Quaternion.Euler(-14f, 0f, 0f);
            Vector3 hips = top + new Vector3(0f, 0.055f, -0.01f);
            Vector3 front = lean * Vector3.forward;
            Vector3 up = lean * Vector3.up;
            b.Skin(Ribbon(
                new[]
                {
                    anchor, hips + lean * new Vector3(side * 0.125f, 0.475f, -0.02f), hips + lean * new Vector3(side * 0.10f, 0.42f, 0.125f), hips + lean * new Vector3(side * 0.03f, 0.29f, 0.168f),
                    hips + lean * new Vector3(-side * 0.08f, 0.15f, 0.165f), buckle
                },
                new[] { up, (up + front * 0.4f).normalized, front, front, front, (front + up).normalized }, out Vector3[][] back), hips, true, false, Strap);
            b.Skin(back, hips + front, true, false, Strap);

            Vector3 thigh = top + new Vector3(0f, 0.168f, 0.135f);
            b.Skin(Ribbon(
                new[] { buckle, thigh + new Vector3(-side * 0.155f, -0.03f, -0.04f), thigh, thigh + new Vector3(side * 0.155f, -0.03f, -0.04f), Low(cabin, seat) },
                new[] { new Vector3(-side, 0.5f, 0.3f).normalized, new Vector3(-side * 0.6f, 0.8f, 0.3f).normalized, new Vector3(0f, 0.75f, 0.65f).normalized,
                    new Vector3(side * 0.6f, 0.8f, 0.3f).normalized, new Vector3(side, 0.4f, 0f).normalized }, out back), top, true, false, Strap);
            b.Skin(back, thigh + Vector3.up, true, false, Strap);
            b.RoundBox(buckle, new Vector3(0.03f, 0.012f, 0.03f), 0.004f, Quaternion.Euler(-20f, 0f, 0f), 1, Tongue);
        }

        private static void Hanging(InteriorBuilder b, CabinLayout cabin, int seat, Vector3 anchor)
        {
            float side = SideOf(cabin, seat);
            Vector3 low = Low(cabin, seat);
            Vector3 middle = Vector3.Lerp(anchor, low, 0.55f) + new Vector3(0f, 0f, 0.025f);
            Vector3 face = new Vector3(-side * 0.35f, 0f, 1f).normalized;
            b.Skin(Ribbon(new[] { anchor + face * 0.02f, middle, low + face * 0.02f }, new[] { face, face, face }, out Vector3[][] back), middle - face, true, false, Strap);
            b.Skin(back, middle + face, true, false, Strap);
            b.RoundBox(middle + face * 0.004f, new Vector3(0.056f, 0.03f, 0.008f), 0.003f, Quaternion.LookRotation(face), 1, Holder);
            b.RoundBox(middle + face * 0.004f - Vector3.up * 0.032f, new Vector3(0.03f, 0.04f, 0.004f), 0.0015f, Quaternion.LookRotation(face), 1, Tongue);
        }

        /// <summary>A smooth strap through the points; every point has the direction its flat side looks at. The back side comes a hair behind it.</summary>
        private static Vector3[][] Ribbon(Vector3[] points, Vector3[] faces, out Vector3[][] back)
        {
            int count = (points.Length - 1) * Between + 1;
            Vector3[][] rows = new Vector3[count][];
            back = new Vector3[count][];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / Between;
                Vector3 at = Along(points, t);
                Vector3 way = (Along(points, Mathf.Min(t + 0.05f, points.Length - 1)) - Along(points, Mathf.Max(t - 0.05f, 0f))).normalized;
                int k = Mathf.Min((int)t, points.Length - 2);
                Vector3 face = Vector3.Slerp(faces[k], faces[k + 1], t - k);
                Vector3 wide = Vector3.Cross(way, face).normalized * HalfStrap;
                rows[i] = new[] { at - wide, at + wide };
                back[i] = new[] { at - wide - face * 0.002f, at + wide - face * 0.002f };
            }
            return rows;
        }

        /// <summary>A curve through all points (Catmull-Rom).</summary>
        private static Vector3 Along(Vector3[] p, float t)
        {
            int i = Mathf.Clamp((int)t, 0, p.Length - 2);
            float u = t - i;
            Vector3 a = p[Mathf.Max(i - 1, 0)];
            Vector3 b = p[i];
            Vector3 c = p[i + 1];
            Vector3 d = p[Mathf.Min(i + 2, p.Length - 1)];
            return 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * (u * u) + (3f * b - a - 3f * c + d) * (u * u * u));
        }
    }
}
