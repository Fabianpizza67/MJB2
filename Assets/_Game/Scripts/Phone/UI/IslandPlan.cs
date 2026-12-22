using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The map of the island, drawn from the street data: it is right even when the island is far away and not loaded.</summary>
    public static class IslandPlan
    {
        private const int Width = 768;

        private static readonly Color32 Path = new Color32(168, 92, 78, 255);

        /// <summary>One of the places in Island.json as a place on the map.</summary>
        public static PhoneMap.Place Named(string name)
        {
            NamedPlace[] places = IslandData.Current.places;
            for (int i = 0; i < places.Length; i++)
            {
                if (places[i].name == name)
                {
                    return new PhoneMap.Place(name, places[i].x, places[i].z);
                }
            }
            Debug.LogError("[World] Island.json has no place called " + name + ".");
            return new PhoneMap.Place(name, 0f, 0f);
        }

        private static bool Special(IslandBuilding b)
        {
            return b.kind != "canal" && b.kind != "row" && b.kind != "canalhome" && b.kind != "rowhome" && b.kind != "units" && b.kind != "farm";
        }

        private static Color32 ColourOf(GroundKind kind)
        {
            switch (kind)
            {
                case GroundKind.Road: return PhoneMap.Road;
                case GroundKind.Lot: return new Color32(96, 100, 110, 255);
                case GroundKind.Bike:
                case GroundKind.Path: return Path;
                case GroundKind.Walk:
                case GroundKind.LowKerb:
                case GroundKind.Square:
                case GroundKind.Concrete: return PhoneMap.Paving;
                case GroundKind.Sand: return new Color32(226, 208, 160, 255);
                case GroundKind.Wheat: return new Color32(196, 176, 100, 255);
                case GroundKind.Soil: return new Color32(120, 96, 72, 255);
                case GroundKind.Greens: return new Color32(76, 118, 66, 255);
                default: return PhoneMap.Green;
            }
        }

        public static Texture2D Draw(Rect covers)
        {
            int height = Mathf.RoundToInt(Width * covers.height / covers.width);
            Color32[] pixels = new Color32[Width * height];
            float scale = Width / covers.width;
            void Fill(float x0, float x1, float z0, float z1, Color32 colour)
            {
                int left = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(x0, x1) - covers.xMin) * scale), 0, Width);
                int right = Mathf.Clamp(Mathf.RoundToInt((Mathf.Max(x0, x1) - covers.xMin) * scale), 0, Width);
                int low = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(z0, z1) - covers.yMin) * scale), 0, height);
                int high = Mathf.Clamp(Mathf.RoundToInt((Mathf.Max(z0, z1) - covers.yMin) * scale), 0, height);
                for (int y = low; y < high; y++)
                {
                    for (int x = left; x < right; x++)
                    {
                        pixels[y * Width + x] = colour;
                    }
                }
            }

            Fill(covers.xMin, covers.xMax, covers.yMin, covers.yMax, PhoneMap.Water);
            for (int side = -1; side <= 1; side += 2)
            {
                Fill(MapLayout.IslandWestX, MapLayout.IslandEastX, side * MapLayout.QuayEdge, side * MapLayout.PlayHalfZ, PhoneMap.Green);
                Fill(covers.xMin, MapLayout.PlayHalfX, side * MapLayout.QuayEdge, side * MapLayout.PlayHalfZ, PhoneMap.Paving);
                Fill(covers.xMin, 332f, side * MapLayout.QuayEdge, side * 21f, PhoneMap.Paving);
                Fill(172f, 331f, side * 51.5f, side * 64.5f, PhoneMap.Paving);
                for (int i = 0; i < IslandTerrain.Lanes.Length; i++)
                {
                    Fill(IslandTerrain.Lanes[i] - 6f, IslandTerrain.Lanes[i] + 6f, side * 21f, side * 52f, PhoneMap.Paving);
                }
            }
            MainlandData main = MainlandData.Current;
            for (int pass = 0; pass < 2; pass++)
            {
                float[] pieces = pass == 0 ? main.ground : main.covers;
                for (int i = 0; i + 5 <= pieces.Length; i += 5)
                {
                    Fill(pieces[i + 1], pieces[i + 2], pieces[i + 3], pieces[i + 4], ColourOf((GroundKind)(int)pieces[i]));
                }
            }
            Fill(MapLayout.PrisonWestX, MapLayout.PrisonEastX, MapLayout.PrisonSouthZ, MapLayout.PrisonNorthZ, PhoneMap.Green);
            Fill(MapLayout.MainEastX, 1104f, MapLayout.PrisonBridgeZ - 3f, MapLayout.PrisonBridgeZ + 3f, PhoneMap.Road);
            for (int i = 0; i < MapLayout.SouthBridges.Length; i++)
            {
                Fill(MapLayout.SouthBridges[i] - 3f, MapLayout.SouthBridges[i] + 3f, -MapLayout.WorldHalfZ, -58f, PhoneMap.Road);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Fill(332f, MapLayout.EastWorldX, side * MapLayout.QuayEdge, side * 21f, PhoneMap.Paving);
            }
            IslandData data = IslandData.Current;
            for (int i = 0; i < data.buildings.Length; i++)
            {
                IslandBuilding b = data.buildings[i];
                Vector3 a = b.World(new Vector3(-b.width * 0.5f, 0f, 0f));
                Vector3 c = b.World(new Vector3(b.width * 0.5f, 0f, -b.depth));
                Fill(a.x, c.x, a.z, c.z, Special(b) ? PhoneMap.Building : PhoneMap.Houses);
            }
            for (int i = 0; i < data.streets.Length; i++)
            {
                StreetLine s = data.streets[i];
                bool path = s.kind == "path";
                float half = path ? 1.5f : s.width * 0.5f;
                for (int p = 0; p + 3 < s.points.Length; p += 2)
                {
                    Fill(Mathf.Min(s.points[p], s.points[p + 2]) - half, Mathf.Max(s.points[p], s.points[p + 2]) + half,
                        Mathf.Min(s.points[p + 1], s.points[p + 3]) - half, Mathf.Max(s.points[p + 1], s.points[p + 3]) + half, path ? Path : PhoneMap.Road);
                }
            }
            Texture2D texture = new Texture2D(Width, height, TextureFormat.RGBA32, false)
            {
                name = "PhoneMapPlan_Island", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
