using System.Collections.Generic;
using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// The park south of the south canal (paths, pond, bandstand, flower beds, trees of varied size, benches
    /// and lamp posts) and the fountain on the town hall square.
    /// </summary>
    public static class ParkPart
    {
        private const float PathTop = 0.05f;
        private const float MainPathZ = -76.5f;
        private static readonly float[] CrossPathsX = { -60f, 0f, 60f };
        private static readonly Vector2 PondCenter = new Vector2(-30f, -85.5f);
        private const float PondRadius = 4.5f;
        private static readonly Vector2 BandstandCenter = new Vector2(30f, -85f);
        private static readonly Vector2[] FlowerBeds =
        {
            new Vector2(-82f, -85f), new Vector2(-15f, -84f), new Vector2(15f, -84f), new Vector2(80f, -85f),
            new Vector2(-45f, -88f), new Vector2(48f, -88f)
        };

        /// <summary>In the park every kind stands next to the others.</summary>
        private static readonly Nature.TreeKind[] ParkKinds =
        {
            Nature.TreeKind.Oak, Nature.TreeKind.Birch, Nature.TreeKind.Pine, Nature.TreeKind.PollardWillow, Nature.TreeKind.Linden, Nature.TreeKind.Cherry,
            Nature.TreeKind.WeepingWillow, Nature.TreeKind.CopperBeech, Nature.TreeKind.Spruce, Nature.TreeKind.Birch, Nature.TreeKind.Chestnut, Nature.TreeKind.Magnolia,
            Nature.TreeKind.Alder, Nature.TreeKind.Hawthorn, Nature.TreeKind.Maple, Nature.TreeKind.Pine, Nature.TreeKind.Poplar
        };

        public static void Build(Transform root, CityPalette p)
        {
            Transform park = PropKit.Group(root, "Park");
            BuildPaths(PropKit.Group(park, "Paths"), p.Get("Paving_Park"));
            BuildPond(PropKit.Group(park, "Pond"), p);
            BuildBandstand(PropKit.Group(park, "Bandstand"), p);
            BuildFlowerBeds(PropKit.Group(park, "FlowerBeds"), p);
            Transform trees = PropKit.Group(park, "Trees");
            BuildTrees(trees, p);
            BuildTufts(PropKit.Group(park, "Grass"), trees, p);
            BuildBenchesAndLamps(PropKit.Group(park, "Furniture"), p);
            BuildFountain(PropKit.Group(root, "SquareFountain"), p);
        }

        private static void BuildPaths(Transform parent, Material paving)
        {
            PropKit.Block(parent, "MainPath", ParkMinX, ParkMaxX, 0f, PathTop, MainPathZ - 1.5f, MainPathZ + 1.5f, paving);
            for (int i = 0; i < CrossPathsX.Length; i++)
            {
                float x = CrossPathsX[i];
                PropKit.Block(parent, "CrossPathNorth_" + i, x - 1.5f, x + 1.5f, 0f, PathTop, MainPathZ + 1.5f, ParkNorthZ, paving);
                PropKit.Block(parent, "CrossPathSouth_" + i, x - 1.5f, x + 1.5f, 0f, PathTop, ParkSouthZ + 0.5f, MainPathZ - 1.5f, paving);
            }
        }

        private static void BuildPond(Transform parent, CityPalette p)
        {
            Vector3 center = new Vector3(PondCenter.x, 0f, PondCenter.y);
            PropKit.Disc(parent, "PondWater", center + Vector3.up * 0.04f, Quaternion.identity, PondRadius * 2f, 0.02f, p.Get("Water_Canal"));
            Material stone = p.Get("Stone_Light");
            const int segments = 18;
            float rimRadius = PondRadius + 0.2f;
            float segment = 2f * Mathf.PI * rimRadius / segments + 0.05f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 360f / segments;
                Quaternion rotation = Quaternion.Euler(0f, angle, 0f);
                Vector3 position = center + rotation * Vector3.forward * rimRadius + Vector3.up * 0.125f;
                BuildingKit.Box(parent, "Rim", position, new Vector3(segment, 0.25f, 0.4f), rotation, stone, true);
            }
        }

        private static void BuildBandstand(Transform parent, CityPalette p)
        {
            Vector3 c = new Vector3(BandstandCenter.x, 0f, BandstandCenter.y);
            Material stone = p.Get("Stone_Light");
            Material trim = p.Get("Trim_White");
            Material roof = p.Get("Copper_Green");
            const float baseTop = 0.6f;
            // Octagonal platform (apothem 2.9 m) with two 0.2 m steps on the north side, towards the main path.
            PropKit.Octagon(parent, "Base", c + new Vector3(0f, baseTop * 0.5f, 0f), 2.9f, baseTop, stone, true);
            BuildingKit.Box(parent, "StepUpper", c + new Vector3(0f, 0.2f, 3.15f), new Vector3(2f, 0.4f, 0.6f), stone, true);
            BuildingKit.Box(parent, "StepLower", c + new Vector3(0f, 0.1f, 3.75f), new Vector3(2f, 0.2f, 0.6f), stone, true);

            for (int i = 0; i < 8; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 22.5f + i * 45f, 0f) * Vector3.forward * 2.6f;
                BuildingKit.Column(parent, "Post", c + offset + Vector3.up * baseTop, 0.09f, 2.8f, trim);
            }
            float roofY = baseTop + 2.8f;
            PropKit.Octagon(parent, "Roof", c + new Vector3(0f, roofY + 0.08f, 0f), 3.2f, 0.16f, roof, false);
            float y = roofY + 0.16f;
            for (int tier = 0; tier < 3; tier++)
            {
                float apothem = 2.3f - tier * 0.7f;
                PropKit.Octagon(parent, "RoofTier", c + new Vector3(0f, y + 0.25f, 0f), apothem, 0.5f, roof, false);
                y += 0.5f;
            }
            PropKit.Sphere(parent, "Finial", c + new Vector3(0f, y + 0.2f, 0f), Vector3.one * 0.4f, p.Get("Clock_Gold"));
        }

        private static void BuildFlowerBeds(Transform parent, CityPalette p)
        {
            string[] colors = { "Flower_Red", "Flower_Yellow", "Flower_Purple", "Flower_White" };
            System.Random random = new System.Random(55);
            Material soil = p.Get("Soil_Dark");
            Material border = p.Get("Stone_Light");
            for (int b = 0; b < FlowerBeds.Length; b++)
            {
                Transform bed = PropKit.Group(parent, "FlowerBed_" + b);
                bed.localPosition = new Vector3(FlowerBeds[b].x, 0f, FlowerBeds[b].y);
                BuildingKit.Box(bed, "Border", new Vector3(0f, 0.1f, 0f), new Vector3(5.3f, 0.2f, 2.3f), border, true);
                BuildingKit.Box(bed, "Soil", new Vector3(0f, 0.11f, 0f), new Vector3(5f, 0.2f, 2f), soil, false);
                Transform flowers = PropKit.Group(bed, "Flowers");
                for (int i = 0; i < 27; i++)
                {
                    float x = -2.2f + (i % 9) * 0.53f + (float)random.NextDouble() * 0.2f;
                    float z = -0.6f + (i / 9) * 0.6f + (float)random.NextDouble() * 0.15f;
                    float h = 0.18f + (float)random.NextDouble() * 0.15f;
                    Nature.Greenery.Flower(flowers, new Vector3(x, 0.2f, z), h, p.Get(colors[(b + i / 9) % colors.Length]), b * 18 + i, p);
                }
                PropKit.SetLayer(flowers, CityLayers.Props);
            }
        }

        private static void BuildTrees(Transform parent, CityPalette p)
        {
            System.Random random = new System.Random(99);
            List<Vector2> placed = new List<Vector2>();
            int attempts = 0;
            while (placed.Count < 34 && attempts < 600)
            {
                attempts++;
                float x = Mathf.Lerp(ParkMinX + 3f, ParkMaxX - 3f, (float)random.NextDouble());
                float z = Mathf.Lerp(ParkSouthZ + 2f, ParkNorthZ - 1.5f, (float)random.NextDouble());
                Vector2 spot = new Vector2(x, z);
                if (!FreeForTree(spot, placed))
                {
                    continue;
                }
                placed.Add(spot);
                float scale = 0.6f + (float)random.NextDouble() * 1.0f;
                PropKit.Tree(parent, new Vector3(x, 0f, z), random, scale, p, ParkKinds[placed.Count % ParkKinds.Length]);
            }
        }

        /// <summary>Long grass round the trees and along the edges, where a mower does not come (Medium and High).</summary>
        private static void BuildTufts(Transform parent, Transform trees, CityPalette p)
        {
            System.Random random = new System.Random(23);
            for (int t = 0; t < trees.childCount; t++)
            {
                Vector3 at = trees.GetChild(t).localPosition;
                for (int i = 0; i < 5; i++)
                {
                    float angle = (float)random.NextDouble() * 6.28f;
                    float away = 0.25f + (float)random.NextDouble() * 0.45f;
                    Nature.Greenery.Tuft(parent, at + new Vector3(Mathf.Cos(angle) * away, 0f, Mathf.Sin(angle) * away), 0.8f + (float)random.NextDouble() * 0.5f, random.Next(1000), p);
                }
            }
            for (float x = ParkMinX + 1f; x < ParkMaxX - 1f; x += 0.9f)
            {
                Vector2 spot = new Vector2(x, ParkSouthZ + 0.3f + (float)random.NextDouble() * 0.7f);
                bool path = false;
                for (int i = 0; i < CrossPathsX.Length; i++)
                {
                    path |= Mathf.Abs(spot.x - CrossPathsX[i]) < 1.8f;
                }
                if (!path)
                {
                    Nature.Greenery.Tuft(parent, new Vector3(spot.x, 0f, spot.y), 0.9f + (float)random.NextDouble() * 0.6f, random.Next(1000), p);
                }
            }
        }

        private static bool FreeForTree(Vector2 spot, List<Vector2> placed)
        {
            if (Mathf.Abs(spot.y - MainPathZ) < 3.5f)
            {
                return false;
            }
            for (int i = 0; i < CrossPathsX.Length; i++)
            {
                if (Mathf.Abs(spot.x - CrossPathsX[i]) < 3.5f)
                {
                    return false;
                }
            }
            if (Vector2.Distance(spot, PondCenter) < PondRadius + 3f || Vector2.Distance(spot, BandstandCenter) < 7f)
            {
                return false;
            }
            for (int i = 0; i < FlowerBeds.Length; i++)
            {
                if (Mathf.Abs(spot.x - FlowerBeds[i].x) < 4.5f && Mathf.Abs(spot.y - FlowerBeds[i].y) < 2.8f)
                {
                    return false;
                }
            }
            for (int i = 0; i < placed.Count; i++)
            {
                if (Vector2.Distance(spot, placed[i]) < 5f)
                {
                    return false;
                }
            }
            return true;
        }

        private static void BuildBenchesAndLamps(Transform parent, CityPalette p)
        {
            for (float x = -90f; x <= 90f; x += 20f)
            {
                bool cross = false;
                for (int i = 0; i < CrossPathsX.Length; i++)
                {
                    cross |= Mathf.Abs(x - CrossPathsX[i]) < 4f;
                }
                if (cross || Mathf.Abs(x - BandstandCenter.x) < 5f)
                {
                    continue;
                }
                PropKit.Bench(parent, new Vector3(x, 0f, MainPathZ - 2.4f), Vector3.forward, p);
                PropKit.ParkLamp(parent, new Vector3(x + 10f, 0f, MainPathZ - 2.1f), p);
            }
            // Benches looking at the pond.
            for (int i = 0; i < 4; i++)
            {
                Quaternion around = Quaternion.Euler(0f, 45f + i * 90f, 0f);
                Vector3 offset = around * Vector3.forward * (PondRadius + 2.2f);
                Vector3 position = new Vector3(PondCenter.x, 0f, PondCenter.y) + offset;
                PropKit.Bench(parent, position, -offset.normalized, p);
            }
        }

        /// <summary>Fountain placeholder: round basin, water, a column and a top bowl (box collider on the basin).</summary>
        private static void BuildFountain(Transform parent, CityPalette p)
        {
            Vector3 c = new Vector3(TownHallX, SidewalkTop, 71f);
            Material stone = p.Get("Stone_Light");
            // Low stone base, the water surface just above it and a raised rim ring (no coplanar faces).
            PropKit.Disc(parent, "Basin", c + Vector3.up * 0.25f, Quaternion.identity, 6f, 0.5f, stone);
            PropKit.Disc(parent, "Water", c + Vector3.up * 0.53f, Quaternion.identity, 5.5f, 0.04f, p.Get("Water_Canal"));
            const int rimSegments = 16;
            const float rimRadius = 2.85f;
            float rimLength = 2f * Mathf.PI * rimRadius / rimSegments + 0.06f;
            for (int i = 0; i < rimSegments; i++)
            {
                Quaternion rotation = Quaternion.Euler(0f, i * 360f / rimSegments, 0f);
                BuildingKit.Box(parent, "Rim", c + rotation * Vector3.forward * rimRadius + Vector3.up * 0.35f,
                    new Vector3(rimLength, 0.7f, 0.3f), rotation, stone, false);
            }
            BuildingKit.Blocker(parent, "BasinCollider", c + Vector3.up * 0.35f, new Vector3(5.6f, 0.7f, 5.6f), Quaternion.identity);
            BuildingKit.Blocker(parent, "BasinCollider45", c + Vector3.up * 0.35f, new Vector3(5.6f, 0.7f, 5.6f), Quaternion.Euler(0f, 45f, 0f));
            BuildingKit.Column(parent, "Column", c + Vector3.up * 0.5f, 0.3f, 1.7f, stone);
            PropKit.Disc(parent, "Bowl", c + Vector3.up * 2.2f, Quaternion.identity, 1.8f, 0.25f, stone);
            PropKit.Sphere(parent, "Top", c + Vector3.up * 2.55f, Vector3.one * 0.4f, stone);
        }
    }
}
