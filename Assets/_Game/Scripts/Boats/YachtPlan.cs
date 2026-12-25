using CityGame.Player.Deck;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// The yacht in numbers, in its own space (y = 0 is the water): what one walks on and against, where things are to sit on and to use. The picture in
    /// YachtMesh follows the same numbers.
    /// </summary>
    public static class YachtPlan
    {
        public const float Half = 2f;
        public const float Stern = -5.5f;
        public const float PlatformEnd = -6.45f;
        public const float Bow = 6.45f;
        public const float Platform = 0.22f;
        public const float Deck = 0.8f;
        public const float Fore = 1.6f;
        public const float Cabin = -0.42f;
        public const float WallIn = 1.3f;
        public const float WallOut = 1.38f;
        public const float SalonBack = -2.6f;
        public const float SalonFront = 2.2f;
        public const float Roof = 2.9f;
        public const float StairsLeft = 0.4f;
        public const float StairsStart = 0.9f;
        public const float Tread = 0.25f;
        public const float Rail = 0.95f;
        public const float GateLeft = 0.7f;
        public const float GateRight = 1.6f;

        // What can be used. A seat is 1 + its place.
        public const int Helm = 1;
        public const int Anchor = 40;
        public const int Ladder = 41;
        public const int Music = 42;
        public const int Bed = 43;
        public const int Fish = 50;

        public static readonly Vector3 Wheel = new Vector3(-0.75f, 1.72f, 1.42f);
        public static readonly Vector3 AfterBoarding = new Vector3(0.6f, Deck, -4.2f);
        public static readonly Vector3 AfterSwimming = new Vector3(0f, Platform, -6f);
        public static readonly Vector3 BesideBed = new Vector3(0.3f, Cabin, 2.85f);

        /// <summary>Two at the sides of the aft deck and one on the swimming platform.</summary>
        public static readonly Vector3[] FishingSpots = { new Vector3(-1.72f, Deck, -3.6f), new Vector3(1.72f, Deck, -3.6f), new Vector3(-0.9f, Platform, -6.1f) };

        /// <summary>Half the width of the deck at a place along the boat.</summary>
        public static float HalfAt(float z)
        {
            if (z < -3f)
            {
                return Mathf.Lerp(1.86f, Half, Mathf.InverseLerp(Stern, -3f, z));
            }
            float t = Mathf.InverseLerp(1.6f, Bow, z);
            return Half * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
        }

        public static DeckShape Shape()
        {
            DeckShape s = new DeckShape { inside = new Bounds(new Vector3(0f, 1.8f, -0.1f), new Vector3(4.7f, 5.2f, 13.1f)) };
            // The platform behind, a step, and the deck around the stairs.
            s.Add(-1.75f, 1.75f, -0.3f, Platform, PlatformEnd, Stern).Add(GateLeft, GateRight, -0.3f, 0.51f, -5.8f, Stern);
            s.Add(-Half, Half, -0.3f, Deck, Stern, StairsStart).Add(-Half, StairsLeft, -0.8f, Deck, StairsStart, SalonFront).Add(WallIn, Half, -0.8f, Deck, StairsStart, SalonFront);
            for (int i = 0; i < 3; i++)
            {
                s.Add(StairsLeft, WallIn, -0.8f, Deck - 0.305f * (i + 1), StairsStart + Tread * i, StairsStart + Tread * (i + 1));
            }
            // Below: floor, sides that follow the hull, the bed and a wardrobe.
            s.Add(-1.6f, 1.6f, -0.8f, Cabin, StairsStart + Tread * 3f, 5.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                Side(s, side, 1.45f, 1.7f, -0.8f, 1.5f, SalonFront, 3.3f);
                Side(s, side, 1.2f, 1.7f, -0.8f, 1.5f, 3.3f, 4.3f);
                Side(s, side, 0.8f, 1.7f, -0.8f, 1.5f, 4.3f, 5.4f);
                // The side decks: three steps up to the front.
                Side(s, side, WallOut, Half, 0f, Deck + 0.27f, 1f, 1.4f);
                Side(s, side, WallOut, Half, 0f, Deck + 0.54f, 1.4f, 1.8f);
                Side(s, side, WallOut, Half, 0f, Fore, 1.8f, 2.3f);
                // The walls of the salon.
                Side(s, side, WallIn, WallOut, Deck, Roof, SalonBack, 2.27f);
                Side(s, side, 0.5f, WallOut, Deck, Roof, SalonBack - 0.06f, SalonBack);
                // The rail.
                Side(s, side, Half - 0.1f, Half + 0.3f, 0f, Deck + Rail, Stern - 0.1f, 1f);
                Side(s, side, Half - 0.1f, Half + 0.3f, 0f, Fore + 0.8f, 1f, 1.8f);
                for (float z = 1.8f; z < 6.2f; z += 0.4f)
                {
                    float x = Mathf.Max(0f, HalfAt(z + 0.4f) - 0.1f);
                    Side(s, side, x, Half + 0.3f, 1.5f, Fore + Rail, z, z + 0.4f);
                }
            }
            s.Add(-1.6f, 1.6f, -0.8f, 1.5f, 5.2f, 5.6f).Add(-0.75f, 0.75f, -0.8f, 0.12f, 3.4f, 5.3f).Add(-1.5f, -0.95f, -0.8f, 1.5f, 2.3f, 3.2f);
            s.Add(-Half, Half, 1.5f, Fore, 2.25f, 6.2f).Add(-0.7f, 0.7f, Fore, 1.78f, 2.7f, 3.9f).Add(-0.16f, 0.16f, Fore, 1.92f, 4.85f, 5.2f);
            // The very front.
            s.Add(-Half - 0.3f, Half + 0.3f, 1.5f, Fore + Rail, 5.9f, 6.7f);
            // The front of the salon, open above the stairs.
            s.Add(-WallOut, StairsLeft, Deck, Roof, 2.15f, 2.27f).Add(StairsLeft, WallOut, 1.5f, Roof, 2.15f, 2.27f);
            s.Add(-WallOut, WallOut, Roof, Roof + 0.1f, -3.5f, 2.4f);
            // The rail at the stern, with a gap to the platform.
            s.Add(-Half, GateLeft, 0f, Deck + Rail, Stern - 0.08f, Stern + 0.02f).Add(GateRight, Half, 0f, Deck + Rail, Stern - 0.08f, Stern + 0.02f);
            // Inside: kitchen, sofa, table, helm with its chair, the rail of the stairs. And the bench outside.
            s.Add(0.75f, WallIn, Deck, 1.72f, -2.5f, -0.45f).Add(0.75f, WallIn, Deck, 2.6f, -0.45f, 0.05f);
            s.Add(-WallIn, -0.72f, Deck, 1.62f, -2.5f, -0.1f).Add(-0.5f, -0.12f, Deck, 1.48f, -1.75f, -0.75f);
            s.Add(-WallIn, -0.2f, Deck, 1.85f, 1.55f, 2.15f).Add(-1.02f, -0.48f, Deck, 1.9f, 0.6f, 1.1f).Add(StairsLeft - 0.05f, StairsLeft, Deck, 1.75f, StairsStart, 2.15f);
            s.Add(-1.7f, 0.3f, Deck, 1.62f, Stern, -4.85f);
            return s;
        }

        private static void Side(DeckShape s, int side, float near, float far, float y0, float y1, float z0, float z1)
        {
            s.Add(side < 0 ? -far : near, side < 0 ? -near : far, y0, y1, z0, z1);
        }

        /// <summary>The helm, three on the sofa, two on the bench outside. The feet, and which way they look.</summary>
        public static readonly Vector3[] Seats =
        {
            new Vector3(-0.75f, 0.98f, 0.86f), new Vector3(-0.98f, Deck, -2.05f), new Vector3(-0.98f, Deck, -1.3f), new Vector3(-0.98f, Deck, -0.55f),
            new Vector3(-1.25f, Deck, -5.12f), new Vector3(-0.35f, Deck, -5.12f)
        };

        public static readonly float[] Yaws = { 0f, 90f, 90f, 90f, 0f, 0f };

        /// <summary>Where somebody stands after getting up.</summary>
        public static readonly Vector3[] Beside =
        {
            new Vector3(-0.2f, Deck, 0.6f), new Vector3(0.3f, Deck, -2.05f), new Vector3(0.3f, Deck, -1.3f), new Vector3(0.3f, Deck, -0.55f), new Vector3(-1.25f, Deck, -4.5f), new Vector3(-0.35f, Deck, -4.5f)
        };

        /// <summary>Down in the cabin with the bed: who logs out there wakes up there.</summary>
        public static bool InBedroom(Vector3 local)
        {
            return local.y < 0.05f && local.z > StairsStart + Tread * 3f;
        }
    }
}
