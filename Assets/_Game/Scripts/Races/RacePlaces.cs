using CityGame.Core;
using CityGame.World;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>
    /// What stands at the racetrack: asphalt, kerbs and lines, the pits with six open garages, the race office, the start gantry, the drag strip and two
    /// stands. Built once from CoastData on the server and every client; everything that is only paint or shape is one mesh.
    /// </summary>
    public static class RacePlaces
    {
        public const float DeskReach = 5f;

        /// <summary>In front of the counter of the race office, on the side of the car park.</summary>
        public static readonly Vector3 Desk = new Vector3(948f, 0f, -417.6f);

        private const float TrackLift = 0.04f;
        private const float PaintLift = 0.056f;
        private const float PitWidth = 7f;
        private const float GarageFront = -426f;
        private const float GarageBack = -420.4f;

        private static readonly Color32 White = new Color32(226, 228, 226, 0);
        private static readonly Color32 Letters = new Color32(236, 238, 234, 255);
        private static readonly Color32 Red = new Color32(176, 44, 38, 0);
        private static readonly Color32 Concrete = new Color32(158, 158, 152, 0);
        private static readonly Color32 Dark = new Color32(46, 50, 56, 0);
        private static readonly Color32 Blue = new Color32(40, 78, 128, 0);
        private static readonly Color32 Yellow = new Color32(206, 160, 44, 0);
        private static readonly Color32 Tyre = new Color32(30, 31, 33, 0);

        public static void Build(Transform parent, CityPalette p)
        {
            CoastData d = CoastData.Current;
            Material asphalt = p.Get("Asphalt");
            CoastPart.Ribbon(parent, "Road_Track", d.track, d.trackWidth, TrackLift, asphalt, true, true);
            CoastPart.Ribbon(parent, "Road_Pit", d.pit, PitWidth, TrackLift - 0.006f, asphalt, false, true);
            float half = d.stripWidth * 0.5f;
            PropKit.Block(parent, "Plain_Strip", d.stripX0, d.stripX1, -0.3f, 0.03f, d.stripZ - half, d.stripZ + half, asphalt);
            // From the road to the strip, from the road to the car park, and from the car park to the pits on both sides of the garages.
            PropKit.Block(parent, "Plain_StripAccess", d.stripX0, d.stripX0 + 9f, -0.3f, 0.022f, -404f, d.stripZ - half, asphalt);
            PropKit.Block(parent, "Plain_ParkAccess", 720f, 760f, -0.3f, 0.018f, -409.5f, -403f, asphalt);
            PropKit.Block(parent, "Plain_PitAccess", 800f, 826f, -0.3f, 0.026f, -438f, -425.5f, asphalt);
            PropKit.Block(parent, "Plain_PitBoxes", 826f, 968f, -0.3f, 0.024f, -431.5f, -425.5f, asphalt);

            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            TrackPaint(m, d);
            PitPaint(m, d);
            StripPaint(m, d);
            Garages(m, d);
            Office(m);
            Gantry(m, d);
            for (int i = 0; i + 4 <= d.stands.Length; i += 4)
            {
                Stand(m, d.stands[i], d.stands[i + 1], d.stands[i + 2], i == 0 ? 1f : -1f);
            }
            IslandWorld.Part(parent, m);
        }

        private static Vector3 V(Vector2 p, float y)
        {
            return new Vector3(p.x, y, p.y);
        }

        private static void Flat(CityMesh m, float x0, float x1, float z0, float z1, float y, Color32 colour)
        {
            m.Face(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up, colour);
        }

        private static void TrackPaint(CityMesh m, CoastData d)
        {
            int n = d.track.Length / 2;
            float edge = d.trackWidth * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = new Vector2(d.track[i * 2], d.track[i * 2 + 1]);
                int j = (i + 1) % n;
                Vector2 b = new Vector2(d.track[j * 2], d.track[j * 2 + 1]);
                Vector2 ra = CoastPart.Right(d.track, i, true);
                Vector2 rb = CoastPart.Right(d.track, j, true);
                bool bend = Vector2.Angle(ra, rb) > 2.2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Strip(m, a, b, ra * s, rb * s, edge - 0.3f, edge - 0.12f, White);
                    if (bend)
                    {
                        Vector2 c = (a + b) * 0.5f;
                        Vector2 rc = ((ra + rb) * 0.5f).normalized;
                        Strip(m, a, c, ra * s, rc * s, edge - 0.1f, edge + 0.8f, Red);
                        Strip(m, c, b, rc * s, rb * s, edge - 0.1f, edge + 0.8f, White);
                    }
                }
            }
            Chequer(m, d.startX, d.startZ - edge, d.startZ + edge);
            // Places on the grid, left and right in turns.
            for (int i = 0; i < 10; i++)
            {
                float x = d.startX - 5f - i * 7f;
                float z = d.startZ + (i % 2 == 0 ? 2.6f : -2.6f);
                Flat(m, x, x + 0.18f, z - 1.4f, z + 1.4f, PaintLift, White);
                Flat(m, x - 1.4f, x, z - 1.4f, z - 1.22f, PaintLift, White);
                Flat(m, x - 1.4f, x, z + 1.22f, z + 1.4f, PaintLift, White);
            }
        }

        private static void Strip(CityMesh m, Vector2 a, Vector2 b, Vector2 ra, Vector2 rb, float from, float to, Color32 colour)
        {
            m.Face(V(a + ra * from, PaintLift), V(b + rb * from, PaintLift), V(b + rb * to, PaintLift), V(a + ra * to, PaintLift), Vector3.up, colour);
        }

        private static void Chequer(CityMesh m, float x, float z0, float z1)
        {
            const int across = 14;
            float size = (z1 - z0) / across;
            for (int i = 0; i < across; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    Flat(m, x - size + k * size, x + k * size, z0 + i * size, z0 + (i + 1) * size, PaintLift, (i + k) % 2 == 0 ? White : Dark);
                }
            }
        }

        private static void PitPaint(CityMesh m, CoastData d)
        {
            for (int i = 0; i + 1 < d.boxes.Length; i += 2)
            {
                float x = d.boxes[i];
                float z = d.boxes[i + 1];
                for (int s = -1; s <= 1; s += 2)
                {
                    Flat(m, x + s * 4.6f - 0.08f, x + s * 4.6f + 0.08f, z - 2.4f, z + 3f, PaintLift, Yellow);
                }
                Flat(m, x + 4.4f, x + 4.6f, z - 2.4f, z + 3f, PaintLift, Yellow);
            }
        }

        private static void StripPaint(CityMesh m, CoastData d)
        {
            float half = d.stripWidth * 0.5f;
            for (int i = 0; i < 40; i++)
            {
                float x = d.stripStart + i * (d.stripFinish - d.stripStart) / 40f;
                Flat(m, x, x + 2.4f, d.stripZ - 0.07f, d.stripZ + 0.07f, PaintLift - 0.01f, White);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float z = d.stripZ + s * (half - 0.25f);
                Flat(m, d.stripX0 + 2f, d.stripX1 - 2f, z - 0.08f, z + 0.08f, PaintLift - 0.01f, White);
            }
            Flat(m, d.stripStart - 0.2f, d.stripStart, d.stripZ - half, d.stripZ + half, PaintLift - 0.01f, White);
            Chequer(m, d.stripFinish, d.stripZ - half, d.stripZ + half);
            m.Text("STOP", new Vector3(d.stripX1 + 1.6f, 1.5f, d.stripZ), 270f, new Vector2(3f, 1f), Letters);
            m.Box(new Vector3(d.stripX1 + 1.7f, 0f, d.stripZ - half), new Vector3(d.stripX1 + 2.4f, 2.2f, d.stripZ + half), Red, true);
        }

        /// <summary>One long building with a garage for every box, open to the pit lane.</summary>
        private static void Garages(CityMesh m, CoastData d)
        {
            float x0 = d.boxes[0] - 8f;
            float x1 = d.boxes[d.boxes.Length - 2] + 8f;
            m.Box(new Vector3(x0, 0f, GarageBack - 0.25f), new Vector3(x1, 3.4f, GarageBack), Concrete, true);
            m.Box(new Vector3(x0 - 0.4f, 3.4f, GarageFront - 0.8f), new Vector3(x1 + 0.4f, 3.8f, GarageBack + 0.4f), Dark, true);
            m.Box(new Vector3(x0, 3.8f, GarageFront - 0.7f), new Vector3(x1, 4.5f, GarageFront - 0.55f), Blue);
            for (int i = 0; i <= d.boxes.Length / 2; i++)
            {
                float x = x0 + i * 16f;
                m.Box(new Vector3(x - 0.2f, 0f, GarageFront), new Vector3(x + 0.2f, 3.4f, GarageBack - 0.25f), Concrete, true);
            }
            for (int i = 0; i + 1 < d.boxes.Length; i += 2)
            {
                float x = d.boxes[i];
                m.Text("PIT " + (i / 2 + 1), new Vector3(x, 4.15f, GarageFront - 0.72f), 180f, new Vector2(2.6f, 0.5f), Letters);
                for (int k = 0; k < 4; k++)
                {
                    m.Post(new Vector3(x + 5.6f, k * 0.24f, GarageBack - 1.2f), 0.34f, 0.23f, Tyre, 10);
                    m.Post(new Vector3(x + 6.5f, k * 0.24f, GarageBack - 1.2f), 0.34f, 0.23f, Tyre, 10);
                }
                m.Box(new Vector3(x - 6.6f, 0f, GarageBack - 1.1f), new Vector3(x - 4.4f, 1f, GarageBack - 0.4f), Red, true);
                m.Box(new Vector3(x - 1.4f, 0f, GarageBack - 1.3f), new Vector3(x - 0.4f, 1.3f, GarageBack - 0.5f), Yellow, true);
            }
        }

        private static void Office(CityMesh m)
        {
            const float x0 = 943f;
            const float x1 = 953f;
            const float z0 = -425f;
            const float z1 = -419.2f;
            m.Box(new Vector3(x0, 0f, z0), new Vector3(x1, 3f, z0 + 0.25f), Concrete, true);
            m.Box(new Vector3(x0, 0f, z0), new Vector3(x0 + 0.25f, 3f, z1), Concrete, true);
            m.Box(new Vector3(x1 - 0.25f, 0f, z0), new Vector3(x1, 3f, z1), Concrete, true);
            m.Box(new Vector3(x0, 0f, z1 - 0.6f), new Vector3(x1, 1.08f, z1), Blue, true);
            m.Box(new Vector3(x0 - 0.3f, 3f, z0 - 0.3f), new Vector3(x1 + 0.3f, 3.3f, z1 + 1.2f), Dark, true);
            m.Text("RACE OFFICE", new Vector3((x0 + x1) * 0.5f, 3.75f, z1 + 1.1f), 0f, new Vector2(5.4f, 0.7f), Letters);
            m.Box(new Vector3(x0 + 1.6f, 3.3f, z1 + 0.9f), new Vector3(x1 - 1.6f, 4.2f, z1 + 1.05f), Blue);
            // The board with the records.
            m.Box(new Vector3(955.4f, 0f, -419.5f), new Vector3(955.6f, 4.6f, -419.3f), Dark, true);
            m.Box(new Vector3(963.4f, 0f, -419.5f), new Vector3(963.6f, 4.6f, -419.3f), Dark, true);
            m.Box(new Vector3(955.2f, 0.9f, -419.3f), new Vector3(963.8f, 4.7f, -419.15f), Dark, true);
        }

        private static void Gantry(CityMesh m, CoastData d)
        {
            float z0 = d.startZ - d.trackWidth * 0.5f - 1.6f;
            float z1 = d.startZ + d.trackWidth * 0.5f + 1.2f;
            float x = d.startX + 6f;
            m.Box(new Vector3(x - 0.2f, 0f, z0 - 0.2f), new Vector3(x + 0.2f, 6.6f, z0 + 0.2f), Dark, true);
            m.Box(new Vector3(x - 0.2f, 0f, z1 - 0.2f), new Vector3(x + 0.2f, 6.6f, z1 + 0.2f), Dark, true);
            m.Box(new Vector3(x - 0.3f, 5.3f, z0), new Vector3(x + 0.3f, 6.6f, z1), Dark);
            m.Text("START / FINISH", new Vector3(x + 0.32f, 5.95f, (z0 + z1) * 0.5f), 90f, new Vector2(8f, 0.8f), Letters);
        }

        /// <summary>Six wide steps to sit on, low enough to walk up. Facing: 1 looks to the south, -1 to the north.</summary>
        private static void Stand(CityMesh m, float x0, float x1, float front, float facing)
        {
            const float rise = 0.34f;
            for (int i = 0; i < 6; i++)
            {
                float a = front + facing * i;
                float b = front + facing * 6f;
                m.Box(new Vector3(x0, i * rise, Mathf.Min(a, b)), new Vector3(x1, (i + 1) * rise, Mathf.Max(a, b)), i % 2 == 0 ? Concrete : Blue, true);
            }
            float back = front + facing * 6f;
            m.Box(new Vector3(x0, 0f, back - 0.1f), new Vector3(x1, 3.2f, back + 0.1f), Dark, true);
            // A wall between the people and the cars.
            float wall = front - facing * 1.6f;
            m.Box(new Vector3(x0 - 2f, 0f, wall - 0.12f), new Vector3(x1 + 2f, 0.9f, wall + 0.12f), White, true);
        }
    }
}
