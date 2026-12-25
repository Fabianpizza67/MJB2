using CityGame.Boats;
using CityGame.World.Island;
using TMPro;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Parts of a dashboard for the bus and the boats: dials with a needle, screens, texts and a steering wheel. A part looks to whoever sees along the
    /// forward of its facing: right is to the right, up is up.
    /// </summary>
    public static class DashParts
    {
        public static readonly Color32 Panel = new Color32(30, 32, 36, 0);
        public static readonly Color32 Glow = new Color32(12, 26, 34, 0);
        public static readonly Color Ink = new Color(0.86f, 0.94f, 1f);
        public static readonly Color Amber = new Color(1f, 0.72f, 0.16f);

        private const float Sweep = 240f;
        private static readonly Color32 DialFace = new Color32(16, 18, 21, 0);
        private static readonly Color32 Mark = new Color32(214, 218, 222, 0);
        private static readonly Color32 Red = new Color32(214, 48, 36, 0);
        private static readonly Color32 Rubber = new Color32(26, 27, 30, 0);
        private static readonly Color32 Hub = new Color32(58, 60, 66, 0);
        private static Mesh needle;
        private static Mesh wheel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            needle = null;
            wheel = null;
        }

        /// <summary>A flat rectangle, for a screen or a panel.</summary>
        public static void Plate(CityMesh m, Vector3 centre, Quaternion facing, Vector2 size, Color32 colour, bool lit = false, float ahead = 0f)
        {
            SurfaceKind before = m.Kind;
            m.Kind = lit ? SurfaceKind.Lit : before;
            Vector3 c = centre - facing * Vector3.forward * ahead;
            Vector3 x = facing * Vector3.right * (size.x * 0.5f);
            Vector3 y = facing * Vector3.up * (size.y * 0.5f);
            m.Face(c - x - y, c - x + y, c + x + y, c + x - y, facing * Vector3.back, colour);
            m.Kind = before;
        }

        /// <summary>A block with its front on the centre, so what is on that front can stand just before it.</summary>
        public static void Block(CityMesh m, Vector3 centre, Quaternion facing, Vector3 size, Color32 colour)
        {
            Vector3 x = facing * Vector3.right * (size.x * 0.5f);
            Vector3 y = facing * Vector3.up * (size.y * 0.5f);
            Vector3 z = facing * Vector3.forward * size.z;
            Plate(m, centre, facing, new Vector2(size.x, size.y), colour);
            m.Face(centre - x + y, centre - x + y + z, centre + x + y + z, centre + x + y, y, colour);
            m.Face(centre - x - y, centre - x - y + z, centre + x - y + z, centre + x - y, -y, colour);
            m.Face(centre - x - y, centre - x + y, centre - x + y + z, centre - x - y + z, -x, colour);
            m.Face(centre + x - y, centre + x + y, centre + x + y + z, centre + x - y + z, x, colour);
            m.Face(centre - x - y + z, centre - x + y + z, centre + x + y + z, centre + x - y + z, z, colour);
        }

        /// <summary>The face of a dial with its marks; from the part "red" on they are red.</summary>
        public static void Dial(CityMesh m, Vector3 centre, Quaternion facing, float radius, int marks, float red = 2f)
        {
            const int sides = 20;
            Vector3 out1 = facing * Vector3.back;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Way(facing, i * 360f / sides);
                Vector3 b = Way(facing, (i + 1) * 360f / sides);
                Vector3 c = centre + out1 * 0.002f;
                m.Triangle(c, c + a * radius, c + b * radius, out1, DialFace);
                c = centre + out1 * 0.004f;
                m.Face(c + a * radius, c + b * radius, c + b * (radius * 1.06f), c + a * (radius * 1.06f), out1, Hub);
            }
            SurfaceKind before = m.Kind;
            m.Kind = SurfaceKind.Lit;
            for (int i = 0; i <= marks; i++)
            {
                float part = i / (float)marks;
                Vector3 way = Way(facing, Angle(part));
                Vector3 side = Vector3.Cross(way, out1) * (radius * (i % 2 == 0 ? 0.022f : 0.012f));
                Vector3 c = centre + out1 * 0.004f;
                float from = radius * (i % 2 == 0 ? 0.8f : 0.86f);
                m.Face(c + way * from - side, c + way * (radius * 0.95f) - side, c + way * (radius * 0.95f) + side, c + way * from + side, out1, part >= red ? Red : Mark);
            }
            m.Kind = before;
        }

        private static float Angle(float part)
        {
            return (Mathf.Clamp01(part) - 0.5f) * Sweep;
        }

        /// <summary>Clockwise from the top, as whoever looks at it sees it.</summary>
        private static Vector3 Way(Quaternion facing, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return facing * new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        public static Transform Needle(Transform root, Vector3 centre, Quaternion facing, float radius)
        {
            if (needle == null)
            {
                CityMesh m = New();
                m.Kind = SurfaceKind.Lit;
                m.Triangle(new Vector3(-0.045f, -0.12f, 0f), new Vector3(0f, 0.8f, 0f), new Vector3(0.045f, -0.12f, 0f), Vector3.back, new Color32(255, 92, 40, 0));
                needle = m.ToMesh("Needle");
            }
            return Placed(root, "Needle", needle, centre - facing * Vector3.forward * 0.007f, facing, radius);
        }

        /// <summary>Where a needle points, 0 to 1.</summary>
        public static void Point(Transform needle, Quaternion facing, float part)
        {
            needle.localRotation = facing * Quaternion.Euler(0f, 0f, -Angle(part));
        }

        public static Transform Wheel(Transform root, Vector3 centre, Quaternion facing, float radius)
        {
            if (wheel == null)
            {
                wheel = MakeWheel().ToMesh("Steering wheel");
            }
            return Placed(root, "Wheel", wheel, centre, facing, radius);
        }

        /// <param name="degrees">To the right is positive.</param>
        public static void Steer(Transform wheel, Quaternion facing, float degrees)
        {
            wheel.localRotation = facing * Quaternion.Euler(0f, 0f, -degrees);
        }

        private static CityMesh MakeWheel()
        {
            CityMesh m = New();
            const int parts = 20;
            const float thick = 0.075f;
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = Way(Quaternion.identity, i * 360f / parts);
                Vector3 b = Way(Quaternion.identity, (i + 1) * 360f / parts);
                for (int k = 0; k < 5; k++)
                {
                    float p = k * 72f * Mathf.Deg2Rad;
                    float q = (k + 1) * 72f * Mathf.Deg2Rad;
                    m.Face(On(a, p, thick), On(b, p, thick), On(b, q, thick), On(a, q, thick), On(a + b, (p + q) * 0.5f, thick) - On(a + b, 0f, 0f), Rubber);
                }
            }
            foreach (float turn in new[] { 90f, 180f, 270f })
            {
                Vector3 way = Way(Quaternion.identity, turn);
                Vector3 side = Vector3.Cross(way, Vector3.back) * 0.09f;
                Vector3 near = Vector3.forward * 0.08f;
                m.Face(near - side, way * 0.98f - side, way * 0.98f + side, near + side, Vector3.back, Hub);
                m.Face(near - side, way * 0.98f - side, way * 0.98f + side, near + side, Vector3.forward, Hub);
            }
            m.Box(new Vector3(-0.2f, -0.2f, 0.02f), new Vector3(0.2f, 0.2f, 0.16f), Hub);
            return m;
        }

        private static Vector3 On(Vector3 way, float around, float thick)
        {
            Vector3 n = way.normalized;
            return n * (1f + Mathf.Cos(around) * thick) + Vector3.back * (Mathf.Sin(around) * thick);
        }

        public static TextMeshPro Text(Transform root, Vector3 at, Quaternion facing, float height, Color colour, TextAlignmentOptions side = TextAlignmentOptions.Center)
        {
            TextMeshPro text = WorldSign.Make(root, string.Empty, root.position, 0f, height);
            text.transform.localPosition = at - facing * Vector3.forward * 0.006f;
            text.transform.localRotation = facing;
            text.color = colour;
            if (side != TextAlignmentOptions.Center)
            {
                // The text starts or ends on the place that was given.
                text.alignment = side;
                text.rectTransform.pivot = new Vector2(side == TextAlignmentOptions.Left ? 0f : 1f, 0.5f);
            }
            return text;
        }

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        private static Transform Placed(Transform root, string name, Mesh mesh, Vector3 at, Quaternion facing, float size)
        {
            Transform part = IslandWorld.MeshObject(root, name, mesh, IslandWorld.Material, false).transform;
            part.localPosition = at;
            part.localRotation = facing;
            part.localScale = Vector3.one * size;
            return part;
        }
    }
}
