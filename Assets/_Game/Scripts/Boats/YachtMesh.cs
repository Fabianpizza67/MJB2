using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// The yacht made from code: the outside in the colour of the owner, and the inside as a mesh of its own that is only shown close by. Windows are dark
    /// faces that look outwards, so from inside one simply looks through them.
    /// </summary>
    public static partial class YachtMesh
    {
        private static readonly Color32 White = new Color32(232, 233, 230, 0);
        private static readonly Color32 Cream = new Color32(214, 208, 194, 0);
        private static readonly Color32 Teak = new Color32(158, 116, 74, 0);
        private static readonly Color32 TeakDark = new Color32(112, 78, 48, 0);
        private static readonly Color32 Glass = new Color32(38, 54, 64, 0);
        private static readonly Color32 Dark = new Color32(36, 40, 46, 0);
        private static readonly Color32 Steel = new Color32(168, 172, 176, 0);
        private static readonly Color32 Orange = new Color32(226, 118, 34, 0);

        public static float RimAt(float z)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 2.3f, z));
            return Mathf.Lerp(0.98f, 1.74f + Mathf.Max(0f, z - 2f) * 0.03f, t);
        }

        private static float FloorAt(float z)
        {
            return z < 1f ? YachtPlan.Deck : YachtPlan.Fore;
        }

        public static CityMesh Outside(Color32 paint)
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            bool light = paint.r > 180;
            BoatHull hull = new BoatHull
            {
                half = YachtPlan.HalfAt, rim = RimAt, back = YachtPlan.Stern, front = YachtPlan.Bow, bottom = -0.95f, rake = 0.85f, waist = 0.94f, slices = 30, paint = paint,
                stripe = light ? new Color32(34, 62, 96, 0) : White
            };
            hull.Build(m);
            hull.Edge(m, 0.09f, z => FloorAt(z) - 0.02f, White, White);
            Decks(m);
            Salon(m);
            Rails(m);
            Fittings(m);
            return m;
        }

        /// <summary>From the bow straight into the water, while the anchor is down.</summary>
        public static CityMesh Chain()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            BoatMesh.Beam(m, new Vector3(0f, 1.76f, 6.35f), new Vector3(0f, 1.2f, 6.62f), 0.022f, Steel);
            BoatMesh.Beam(m, new Vector3(0f, 1.2f, 6.62f), new Vector3(0f, -2.5f, 7.6f), 0.022f, Steel);
            return m;
        }

        /// <summary>A piece of deck that follows the hull, between two places along the boat.</summary>
        private static void Planks(CityMesh m, float z0, float z1, float y, int pieces, float inset, Color32 colour)
        {
            for (int i = 0; i < pieces; i++)
            {
                float a = Mathf.Lerp(z0, z1, i / (float)pieces);
                float b = Mathf.Lerp(z0, z1, (i + 1) / (float)pieces);
                float wa = Mathf.Max(0f, YachtPlan.HalfAt(a) - inset);
                float wb = Mathf.Max(0f, YachtPlan.HalfAt(b) - inset);
                m.Face(new Vector3(-wa, y, a), new Vector3(-wb, y, b), new Vector3(wb, y, b), new Vector3(wa, y, a), Vector3.up, colour);
            }
        }

        private static void Decks(CityMesh m)
        {
            m.Kind = SurfaceKind.Wood;
            Planks(m, YachtPlan.Stern, YachtPlan.SalonBack, YachtPlan.Deck, 3, 0.08f, Teak);
            // The platform behind and the step to it.
            m.Box(new Vector3(-1.75f, YachtPlan.Platform - 0.05f, YachtPlan.PlatformEnd), new Vector3(1.75f, YachtPlan.Platform, YachtPlan.Stern), Teak);
            m.Box(new Vector3(YachtPlan.GateLeft, YachtPlan.Platform, -5.8f), new Vector3(YachtPlan.GateRight, 0.51f, YachtPlan.Stern), Teak);
            for (int s = -1; s <= 1; s += 2)
            {
                float near = YachtPlan.WallOut;
                Strip(m, s, near, YachtPlan.SalonBack, 1f, YachtPlan.Deck);
                Strip(m, s, near, 1f, 1.4f, YachtPlan.Deck + 0.27f);
                Strip(m, s, near, 1.4f, 1.8f, YachtPlan.Deck + 0.54f);
                Strip(m, s, near, 1.8f, 2.3f, YachtPlan.Fore);
            }
            m.Kind = SurfaceKind.Plain;
            Planks(m, 2.25f, 6.3f, YachtPlan.Fore, 9, 0.07f, Cream);
            m.Box(new Vector3(-1.75f, YachtPlan.Platform - 0.16f, YachtPlan.PlatformEnd + 0.02f), new Vector3(1.75f, YachtPlan.Platform - 0.05f, YachtPlan.Stern), White);
        }

        private static void Strip(CityMesh m, int side, float near, float z0, float z1, float y)
        {
            float far = YachtPlan.Half - 0.08f;
            m.Box(new Vector3(side < 0 ? -far : near, y - 0.3f, z0), new Vector3(side < 0 ? -near : far, y, z1), Teak, false, Faces.Bottom | Faces.Front | (side < 0 ? Faces.Left : Faces.Right) | (z0 < 0f ? Faces.Back : Faces.None));
        }

        private static void Salon(CityMesh m)
        {
            const float w = YachtPlan.WallOut;
            const float i = YachtPlan.WallIn;
            const float z0 = YachtPlan.SalonBack;
            const float z1 = 2.27f;
            const float low = 1.6f;
            const float high = 2.58f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 outward = new Vector3(s, 0f, 0f);
                Wall(m, s, w, i, YachtPlan.Deck, low, z0, z1);
                Wall(m, s, w, i, high, YachtPlan.Roof, z0, z1);
                float[] posts = { z0, -1.05f, 0.5f, z1 - 0.08f };
                for (int k = 0; k < posts.Length; k++)
                {
                    Wall(m, s, w, i, low, high, posts[k], posts[k] + 0.08f);
                    if (k + 1 < posts.Length)
                    {
                        m.Face(new Vector3(s * (w - 0.03f), low, posts[k] + 0.08f), new Vector3(s * (w - 0.03f), high, posts[k] + 0.08f), new Vector3(s * (w - 0.03f), high, posts[k + 1]),
                            new Vector3(s * (w - 0.03f), low, posts[k + 1]), outward, Glass);
                    }
                }
                // Beside the door at the back: a narrow window in a frame.
                float a = s < 0 ? -w : 0.5f;
                float b = s < 0 ? -0.5f : w;
                m.Box(new Vector3(a, YachtPlan.Deck, z0 - 0.06f), new Vector3(b, low, z0), White);
                m.Box(new Vector3(a, high, z0 - 0.06f), new Vector3(b, YachtPlan.Roof, z0), White);
                m.Box(new Vector3(s * 0.53f - 0.03f, low, z0 - 0.06f), new Vector3(s * 0.53f + 0.03f, high, z0), White);
                m.Face(new Vector3(a, low, z0 - 0.03f), new Vector3(a, high, z0 - 0.03f), new Vector3(b, high, z0 - 0.03f), new Vector3(b, low, z0 - 0.03f), Vector3.back, Glass);
            }
            m.Box(new Vector3(-0.5f, high, z0 - 0.06f), new Vector3(0.5f, YachtPlan.Roof, z0), White);
            // The front above the deck of the bow: a sloping windscreen of three panes.
            m.Box(new Vector3(-w, YachtPlan.Fore, 2.19f), new Vector3(w, 1.72f, 2.42f), White);
            for (int k = 0; k < 3; k++)
            {
                float a = Mathf.Lerp(-w + 0.08f, w - 0.08f, k / 3f);
                float b = Mathf.Lerp(-w + 0.08f, w - 0.08f, (k + 1) / 3f);
                m.Face(new Vector3(a, 1.72f, 2.42f), new Vector3(a, high, 2.24f), new Vector3(b, high, 2.24f), new Vector3(b, 1.72f, 2.42f), new Vector3(0f, 0.2f, 1f), Glass);
            }
            for (int k = 0; k <= 3; k++)
            {
                float x = Mathf.Lerp(-w + 0.04f, w - 0.04f, k / 3f);
                m.Face(new Vector3(x - 0.04f, 1.72f, 2.43f), new Vector3(x - 0.04f, high, 2.25f), new Vector3(x + 0.04f, high, 2.25f), new Vector3(x + 0.04f, 1.72f, 2.43f), new Vector3(0f, 0.2f, 1f), White);
                m.Face(new Vector3(x - 0.04f, 1.72f, 2.4f), new Vector3(x - 0.04f, high, 2.22f), new Vector3(x + 0.04f, high, 2.22f), new Vector3(x + 0.04f, 1.72f, 2.4f), new Vector3(0f, -0.2f, -1f), White);
            }
            m.Box(new Vector3(-w, high, 2.17f), new Vector3(w, YachtPlan.Roof, 2.27f), White);
            // The roof with its shade over the aft deck, two posts, and a mast with a radar.
            m.Box(new Vector3(-w - 0.04f, YachtPlan.Roof, -3.5f), new Vector3(w + 0.04f, YachtPlan.Roof + 0.07f, 2.42f), White);
            m.Box(new Vector3(-w + 0.12f, YachtPlan.Roof + 0.07f, -3.2f), new Vector3(w - 0.12f, YachtPlan.Roof + 0.12f, 2.1f), Cream);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * 1.32f - 0.03f, YachtPlan.Deck, -3.44f), new Vector3(s * 1.32f + 0.03f, YachtPlan.Roof, -3.38f), Steel);
            }
            m.Box(new Vector3(-0.5f, 3.02f, -0.6f), new Vector3(0.5f, 3.1f, -0.35f), White);
            m.Post(new Vector3(0f, 3.1f, -0.48f), 0.045f, 1.0f, White);
            m.Post(new Vector3(0f, 3.55f, -0.48f), 0.24f, 0.12f, White, 10);
            m.Post(new Vector3(0.35f, 3.1f, -0.48f), 0.012f, 1.5f, Steel, 4);
            m.Kind = SurfaceKind.Lit;
            m.Post(new Vector3(0f, 4.1f, -0.48f), 0.05f, 0.09f, new Color32(255, 246, 226, 0));
            m.Box(new Vector3(-w - 0.05f, 2.7f, 1.9f), new Vector3(-w, 2.8f, 2.05f), new Color32(214, 40, 36, 0));
            m.Box(new Vector3(w, 2.7f, 1.9f), new Vector3(w + 0.05f, 2.8f, 2.05f), new Color32(40, 190, 90, 0));
            m.Kind = SurfaceKind.Plain;
        }

        private static void Wall(CityMesh m, int side, float outer, float inner, float y0, float y1, float z0, float z1)
        {
            m.Box(new Vector3(side < 0 ? -outer : inner, y0, z0), new Vector3(side < 0 ? -inner : outer, y1, z1), White, false, Faces.Bottom);
        }

        private static void Rails(CityMesh m)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 last = Vector3.zero;
                for (float z = YachtPlan.Stern + 0.05f; z < 6.25f; z += 0.62f)
                {
                    float x = Mathf.Max(0.05f, YachtPlan.HalfAt(z) - 0.05f);
                    float top = Mathf.Lerp(YachtPlan.Deck + YachtPlan.Rail, YachtPlan.Fore + YachtPlan.Rail - 0.1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 2.3f, z)));
                    Vector3 at = new Vector3(s * x, top, z);
                    float low = RimAt(z);
                    m.Box(new Vector3(at.x - 0.013f, low, z - 0.013f), new Vector3(at.x + 0.013f, top, z + 0.013f), Steel, false, Faces.Bottom | Faces.Top);
                    if (last != Vector3.zero)
                    {
                        BoatMesh.Beam(m, last, at, 0.018f, Steel);
                        BoatMesh.Beam(m, Mid(last), Mid(at), 0.009f, Steel);
                    }
                    last = at;
                }
                if (s > 0)
                {
                    BoatMesh.Beam(m, last, new Vector3(-last.x, last.y, last.z), 0.018f, Steel);
                }
            }
            // Across the stern, with a gap to the platform.
            float y = YachtPlan.Deck + YachtPlan.Rail;
            float end = YachtPlan.Stern + 0.05f;
            BoatMesh.Beam(m, new Vector3(-1.8f, y, end), new Vector3(YachtPlan.GateLeft, y, end), 0.018f, Steel);
            BoatMesh.Beam(m, new Vector3(YachtPlan.GateRight, y, end), new Vector3(1.8f, y, end), 0.018f, Steel);
            foreach (float x in new[] { -1.1f, -0.2f, YachtPlan.GateLeft, YachtPlan.GateRight })
            {
                m.Box(new Vector3(x - 0.015f, YachtPlan.Deck, end - 0.015f), new Vector3(x + 0.015f, y, end + 0.015f), Steel);
            }
            m.Box(new Vector3(-1.8f, YachtPlan.Deck, YachtPlan.Stern), new Vector3(YachtPlan.GateLeft, 0.98f, YachtPlan.Stern + 0.06f), White);
            m.Box(new Vector3(YachtPlan.GateRight, YachtPlan.Deck, YachtPlan.Stern), new Vector3(1.8f, 0.98f, YachtPlan.Stern + 0.06f), White);
        }

        private static Vector3 Mid(Vector3 top)
        {
            return new Vector3(top.x, Mathf.Lerp(RimAt(top.z), top.y, 0.5f), top.z);
        }

        private static void Fittings(CityMesh m)
        {
            // The bench of the aft deck.
            m.Box(new Vector3(-1.7f, YachtPlan.Deck, -5.42f), new Vector3(0.3f, 1.16f, -4.88f), White);
            m.Box(new Vector3(-1.68f, 1.16f, -5.36f), new Vector3(0.28f, 1.27f, -4.86f), Cream);
            m.Box(new Vector3(-1.68f, 1.27f, -5.44f), new Vector3(0.28f, 1.66f, -5.33f), Cream);
            // A place to lie in the sun, the winch and the anchor in the bow.
            m.Box(new Vector3(-0.7f, YachtPlan.Fore, 2.7f), new Vector3(0.7f, 1.78f, 3.9f), Cream);
            m.Box(new Vector3(-0.66f, 1.78f, 2.74f), new Vector3(0.66f, 1.86f, 3f), White);
            m.Box(new Vector3(-0.16f, YachtPlan.Fore, 4.85f), new Vector3(0.16f, 1.74f, 5.2f), Dark);
            m.Post(new Vector3(0f, 1.74f, 5.02f), 0.09f, 0.18f, Steel, 8);
            BoatMesh.Beam(m, new Vector3(0f, 1.8f, 5.15f), new Vector3(0f, 1.78f, 6.35f), 0.02f, Steel);
            // Hatches and portholes of the cabin below.
            m.Box(new Vector3(-0.3f, YachtPlan.Fore, 4.1f), new Vector3(0.3f, 1.64f, 4.6f), Glass);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float z = 2.7f + k * 0.75f;
                    float a = YachtPlan.HalfAt(z) * 0.992f + 0.012f;
                    float b = YachtPlan.HalfAt(z + 0.42f) * 0.992f + 0.012f;
                    m.Face(new Vector3(s * a, 1.08f, z), new Vector3(s * a, 1.28f, z), new Vector3(s * b, 1.28f, z + 0.42f), new Vector3(s * b, 1.08f, z + 0.42f), new Vector3(s, 0f, 0.2f), Glass);
                }
                m.Box(new Vector3(s * 1.7f - 0.05f, 0.98f, 0.1f), new Vector3(s * 1.7f + 0.05f, 1.04f, 0.4f), Steel);
            }
            // The swim ladder.
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(1.3f + s * 0.2f - 0.018f, -0.95f, -6.52f), new Vector3(1.3f + s * 0.2f + 0.018f, 0.62f, -6.48f), Steel);
            }
            for (int k = 0; k < 4; k++)
            {
                m.Box(new Vector3(1.1f, -0.85f + k * 0.28f, -6.54f), new Vector3(1.5f, -0.82f + k * 0.28f, -6.46f), Steel);
            }
            // The fishing spots: an orange ring on the floor and a holder for a rod.
            for (int i = 0; i < YachtPlan.FishingSpots.Length; i++)
            {
                Vector3 at = YachtPlan.FishingSpots[i];
                Vector3 floor = i < 2 ? at + new Vector3(-Mathf.Sign(at.x) * 0.55f, 0f, 0f) : at + new Vector3(0f, 0f, 0.25f);
                Ring(m, floor + Vector3.up * 0.006f, 0.2f, 0.26f, Orange);
                m.Post(at, 0.03f, 0.95f, Steel, 6);
                m.Post(at + Vector3.up * 0.95f, 0.042f, 0.18f, Orange, 8);
            }
        }

        private static void Ring(CityMesh m, Vector3 at, float inner, float outer, Color32 colour)
        {
            const int sides = 18;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Way(i, sides);
                Vector3 b = Way(i + 1, sides);
                m.Face(at + a * inner, at + b * inner, at + b * outer, at + a * outer, Vector3.up, colour);
            }
        }

        private static Vector3 Way(int i, int sides)
        {
            float a = i * 2f * Mathf.PI / sides;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
    }
}
