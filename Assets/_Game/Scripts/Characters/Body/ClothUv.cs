using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>A piece of the flat pattern of a thing to wear.</summary>
    public readonly struct ClothChart
    {
        public readonly string name;

        /// <summary>Where it begins and ends from left to right, 0 to 1. Every piece is as high as the whole cloth.</summary>
        public readonly float from;
        public readonly float to;

        public ClothChart(string name, float from, float to)
        {
            this.name = name;
            this.from = from;
            this.to = to;
        }
    }

    /// <summary>
    /// Which dot of an own design lies where on a body. Everything that is worn is cut open and laid flat: a shirt is a front, a back and two sleeves. Both the
    /// simple and the rounded body use the same pattern, so that a design looks the same on every computer and on every build of body.
    /// The makers of the bodies give every corner a tag: 0 for what is no clothing, else the slot plus one, and <see cref="Sleeve"/> on top for sleeves.
    /// </summary>
    public static class ClothUv
    {
        public const byte Sleeve = 16;

        /// <summary>For the next body: which cloth every slot has, plus one; 0 is none. See <see cref="DesignTextures"/>.</summary>
        public static readonly float[] Cloths = new float[WornClothes.Slots];


        private const float Round = 0.43f;
        private const float Pi = Mathf.PI;

        private static readonly ClothChart[] Upper = { new ClothChart("Front", 0f, 0.36f), new ClothChart("Back", 0.36f, 0.72f), new ClothChart("Right sleeve", 0.72f, 0.86f), new ClothChart("Left sleeve", 0.86f, 1f) };
        private static readonly ClothChart[] Halves = { new ClothChart("Front", 0f, 0.5f), new ClothChart("Back", 0.5f, 1f) };
        private static readonly ClothChart[] Feet = { new ClothChart("Right outside", 0f, 0.25f), new ClothChart("Right inside", 0.25f, 0.5f), new ClothChart("Left inside", 0.5f, 0.75f), new ClothChart("Left outside", 0.75f, 1f) };
        private static readonly ClothChart[] BagSides = { new ClothChart("Outside", 0f, 0.5f), new ClothChart("Inside", 0.5f, 1f) };
        private static readonly ClothChart[] Whole = { new ClothChart("All of it", 0f, 1f) };

        public static ClothChart[] Charts(ClothesSlot slot)
        {
            switch (slot)
            {
                case ClothesSlot.Top:
                case ClothesSlot.Jacket: return Upper;
                case ClothesSlot.Bottom:
                case ClothesSlot.Hat: return Halves;
                case ClothesSlot.Shoes: return Feet;
                case ClothesSlot.Bag: return BagSides;
                default: return Whole;
            }
        }

        private struct Box
        {
            public bool used;
            public Vector3 low;
            public Vector3 high;

            public Vector3 Middle => (low + high) * 0.5f;

            public void Add(Vector3 p)
            {
                low = used ? Vector3.Min(low, p) : p;
                high = used ? Vector3.Max(high, p) : p;
                used = true;
            }
        }

        private static readonly Box[] Boxes = new Box[WornClothes.Slots];
        private static readonly List<sbyte> Parts = new List<sbyte>(8192);
        private static readonly Dictionary<long, int> Copies = new Dictionary<long, int>();

        public static bool Wanted
        {
            get
            {
                for (int i = 0; i < Cloths.Length; i++)
                {
                    if (Cloths[i] > 0f)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Fills <paramref name="uv"/> for every corner (x and y on the cloth, z which cloth). A corner that two pieces of the pattern share is made twice: it is added
        /// to <paramref name="places"/> and <paramref name="normals"/>, the triangles are changed, and <paramref name="copyOf"/> says of which one it is a copy.
        /// </summary>
        public static void Make(List<Vector3> places, List<Vector3> normals, List<int> triangles, List<byte> tags, CharacterMeshBuilder.Build body, List<Vector3> uv, List<int> copyOf)
        {
            uv.Clear();
            copyOf.Clear();
            Parts.Clear();
            Copies.Clear();
            for (int i = 0; i < Boxes.Length; i++)
            {
                Boxes[i] = default;
            }
            int count = places.Count;
            for (int i = 0; i < count; i++)
            {
                uv.Add(Vector3.zero);
                Parts.Add(-1);
                int slot = (tags[i] & 15) - 1;
                if (slot >= 0)
                {
                    Boxes[slot].Add(places[i]);
                }
            }
            for (int t = 0; t < triangles.Count; t += 3)
            {
                int tag = tags[Source(triangles[t], count, copyOf)];
                int slot = (tag & 15) - 1;
                if (slot < 0 || Cloths[slot] <= 0f)
                {
                    continue;
                }
                Vector3 middle = (places[triangles[t]] + places[triangles[t + 1]] + places[triangles[t + 2]]) / 3f;
                int part = PartOf((ClothesSlot)slot, (tag & Sleeve) != 0, middle, body);
                for (int k = 0; k < 3; k++)
                {
                    int v = triangles[t + k];
                    if (Parts[v] >= 0 && Parts[v] != part)
                    {
                        long key = (long)v << 8 | (uint)part;
                        if (!Copies.TryGetValue(key, out int other))
                        {
                            other = places.Count;
                            Copies.Add(key, other);
                            places.Add(places[v]);
                            normals.Add(normals[v]);
                            copyOf.Add(v);
                            uv.Add(Vector3.zero);
                            Parts.Add(-1);
                        }
                        v = triangles[t + k] = other;
                    }
                    if (Parts[v] < 0)
                    {
                        Parts[v] = (sbyte)part;
                        Vector2 at = At((ClothesSlot)slot, part, places[v], normals[v], body);
                        uv[v] = new Vector3(at.x, at.y, Cloths[slot]);
                    }
                }
            }
        }

        private static int Source(int v, int count, List<int> copyOf)
        {
            while (v >= count)
            {
                v = copyOf[v - count];
            }
            return v;
        }

        // ---------------------------------------------------------------- which piece of the pattern

        /// <summary>Where the pattern is cut open on something with this tag: at a place along an axis (0 is x, 2 is z). False when it has no design, or no such cut.</summary>
        public static bool Seam(byte tag, float x, in CharacterMeshBuilder.Build body, out int axis, out float at)
        {
            int slot = (tag & 15) - 1;
            axis = slot == (int)ClothesSlot.Shoes ? 0 : 2;
            at = axis == 0 ? (x > 0f ? 0.5f : -0.5f) * body.waist : (tag & Sleeve) != 0 ? 0.005f : -0.002f;
            return slot >= 0 && Cloths[slot] > 0f && slot != (int)ClothesSlot.Bag && slot != (int)ClothesSlot.Glasses && slot != (int)ClothesSlot.Jewellery;
        }

        private static int PartOf(ClothesSlot slot, bool sleeve, Vector3 p, in CharacterMeshBuilder.Build body)
        {
            switch (slot)
            {
                case ClothesSlot.Top:
                case ClothesSlot.Jacket:
                    // A sleeve is cut open on the inside: its front and back half are two parts that lie side by side.
                    return sleeve ? (p.x > 0f ? 2 : 4) + (p.z > 0.005f ? 0 : 1) : p.z > -0.002f ? 0 : 1;
                case ClothesSlot.Bottom:
                case ClothesSlot.Hat:
                    return p.z > -0.002f ? 0 : 1;
                case ClothesSlot.Shoes:
                    bool right = p.x > 0f;
                    bool outside = Mathf.Abs(p.x) > body.waist * 0.5f;
                    return right ? (outside ? 0 : 1) : outside ? 3 : 2;
                case ClothesSlot.Bag:
                    Box box = Boxes[(int)slot];
                    Vector3 middle = box.Middle;
                    bool deep = Deep(box);
                    float away = deep ? p.z - middle.z : p.x - middle.x;
                    return away * (deep ? middle.z : middle.x) > 0f ? 0 : 1;
                default:
                    return 0;
            }
        }

        /// <summary>A bag that hangs on the front or the back is flat from front to back; one at the side from left to right.</summary>
        private static bool Deep(in Box box)
        {
            return box.high.z - box.low.z < box.high.x - box.low.x;
        }

        // ---------------------------------------------------------------- where on it

        private static float Into(in ClothChart chart, float across)
        {
            return Mathf.Lerp(chart.from, chart.to, Mathf.Clamp(across, 0.004f, 0.996f));
        }

        private static Vector2 At(ClothesSlot slot, int part, Vector3 p, Vector3 n, in CharacterMeshBuilder.Build body)
        {
            ClothChart[] charts = Charts(slot);
            switch (slot)
            {
                case ClothesSlot.Top:
                case ClothesSlot.Jacket:
                    float low = slot == ClothesSlot.Top ? 0.84f : 0.69f;
                    float up = Mathf.InverseLerp(low, 1.53f, p.y);
                    return part >= 2 ? new Vector2(Into(charts[part < 4 ? 2 : 3], OnSleeve(part, p, body)), up) : new Vector2(Into(charts[part], Wrapped(part, p, body.shoulder + 0.02f, body.depth, 0.030f)), up);
                case ClothesSlot.Bottom:
                    return new Vector2(Into(charts[part], Wrapped(part, p, body.waist * 1.45f, body.depth, 0.010f)), Mathf.InverseLerp(0.02f, 1.05f, p.y));
                case ClothesSlot.Hat:
                    float around = part == 0 ? Mathf.Atan2(p.x, p.z) : Mathf.Atan2(p.x, -p.z);
                    float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    return new Vector2(Into(charts[part], 0.5f + (part == 0 ? -0.5f : 0.5f) * around / (Pi * 0.53f)), Mathf.InverseLerp(1.60f, 1.96f, p.y + 0.7f * (0.125f - r)));
                case ClothesSlot.Shoes:
                    float over = Mathf.Max(0f, body.leg * 0.60f - Mathf.Abs(Mathf.Abs(p.x) - body.waist * 0.5f));
                    float along = Mathf.InverseLerp(-0.13f, 0.225f, p.z);
                    // Seen from the character's right, the toes point to the right.
                    return new Vector2(Into(charts[part], part == 0 || part == 2 ? along : 1f - along), Mathf.InverseLerp(-0.03f, 0.44f, p.y + (n.y < -0.3f ? -0.7f : 0.7f) * over));
                case ClothesSlot.Bag:
                    return OnBag(part, p, charts);
                default:
                    Box box = Boxes[(int)slot];
                    Vector3 half = (box.high - box.low) * 0.5f;
                    bool glasses = slot == ClothesSlot.Glasses;
                    // The sides of glasses are folded open.
                    float side = glasses ? (p.x < 0f ? -1f : 1f) * (box.high.z - p.z) * Mathf.Clamp01(Mathf.Abs(p.x) / half.x) : 0f;
                    float wide = half.x + (glasses ? half.z * 2f : 0f);
                    return new Vector2(Into(charts[0], 0.5f - 0.5f * (p.x - box.Middle.x + side) / Mathf.Max(0.001f, wide)), Mathf.InverseLerp(box.low.y - 0.002f, box.high.y + 0.002f, p.y));
            }
        }

        /// <summary>The front or the back half of something around the body, rolled flat: 0 to 1 from left to right for who looks at it.</summary>
        private static float Wrapped(int part, Vector3 p, float wide, float deep, float more)
        {
            float z = (part == 0 ? p.z : -p.z) * wide / deep;
            float flat = Mathf.Sqrt(z * z + p.x * p.x);
            float towards = flat > 1e-5f ? z / flat : 1f;
            float across = p.x + (p.x < 0f ? -1f : 1f) * Round * deep * (1f - towards) * Mathf.Clamp01(Mathf.Abs(p.x) * 20f);
            return 0.5f + (part == 0 ? -0.5f : 0.5f) * across / (wide + Round * deep + more);
        }

        private static float OnSleeve(int part, Vector3 p, in CharacterMeshBuilder.Build body)
        {
            bool right = part < 4;
            float x = (right ? p.x : -p.x) - (body.shoulder + body.arm * 0.72f);
            float z = p.z - 0.005f;
            float around = Mathf.Atan2(z, x);
            bool front = (part & 1) == 0;
            if (front && around < -Pi * 0.5f)
            {
                around = Pi;
            }
            else if (!front && around > Pi * 0.5f)
            {
                around = -Pi;
            }
            return 0.5f + (right ? 0.5f : -0.5f) * around / Pi;
        }

        private static Vector2 OnBag(int part, Vector3 p, ClothChart[] charts)
        {
            Box box = Boxes[(int)ClothesSlot.Bag];
            Vector3 middle = box.Middle;
            Vector3 half = (box.high - box.low) * 0.5f;
            bool deep = Deep(box);
            float across = deep ? p.x - middle.x : p.z - middle.z;
            float wide = Mathf.Max(0.001f, deep ? half.x : half.z);
            float thick = deep ? half.z : half.x;
            float away = deep ? p.z - middle.z : p.x - middle.x;
            float outward = (deep ? middle.z : middle.x) < 0f ? -1f : 1f;
            float face = thick - Mathf.Max(0f, (part == 0 ? 1f : -1f) * outward * away);
            across *= 1f + 0.6f * face / wide;
            // Which way is right, for somebody who looks at this side of it.
            float looks = (part == 0 ? 1f : -1f) * outward;
            float right = deep ? -looks : looks;
            return new Vector2(Into(charts[part], 0.5f + 0.5f * right * across / (wide + 0.6f * thick)), Mathf.InverseLerp(box.low.y - 0.002f, box.high.y + 0.002f, p.y));
        }

        // ---------------------------------------------------------------- sizes, for the editor

        /// <summary>How many metres of cloth one dot is, across and up, in the middle of a piece of the pattern. Good enough to keep a round sticker round.</summary>
        public static Vector2 MetresPerDot(ClothesSlot slot, int width, int height)
        {
            CharacterMeshBuilder.Build body = CharacterMeshBuilder.BuildOf(1);
            switch (slot)
            {
                case ClothesSlot.Top:
                case ClothesSlot.Jacket: return new Vector2(2f * (body.shoulder + 0.05f + Round * body.depth) / (0.36f * width), (1.53f - (slot == ClothesSlot.Top ? 0.84f : 0.69f)) / height);
                case ClothesSlot.Bottom: return new Vector2(2f * (body.waist * 1.45f + 0.01f + Round * body.depth) / (0.5f * width), 1.03f / height);
                case ClothesSlot.Hat: return new Vector2(Pi * 0.53f * 2f * 0.118f / (0.5f * width), 0.36f / height);
                case ClothesSlot.Shoes: return new Vector2(0.355f / (0.25f * width), 0.47f / height);
                default:
                    Box box = Boxes[(int)slot];
                    Vector3 size = box.used ? box.high - box.low : new Vector3(0.3f, 0.2f, 0.3f);
                    bool deep = Deep(box);
                    float across = slot == ClothesSlot.Bag ? ((deep ? size.x : size.z) + 0.6f * (deep ? size.z : size.x)) * 2f : slot == ClothesSlot.Glasses ? size.x + 2f * size.z : size.x;
                    return new Vector2(Mathf.Max(0.01f, across) / width, Mathf.Max(0.01f, size.y) / height);
            }
        }
    }
}
