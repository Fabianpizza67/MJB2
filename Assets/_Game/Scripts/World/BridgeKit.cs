using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// The bridge generator: an 8 m flat road bridge and a 4 m arched bike/foot bridge across a canal that
    /// runs along X. Used by City/Build Base (the two original bridges) and by the expansion (the new ones).
    /// All positions are in the parent's space; the canal centre line is at Z = canalZ.
    /// </summary>
    public static class BridgeKit
    {
        public const float RoadBridgeHalf = 4f;
        public const float BikeBridgeHalf = 2f;
        private const float BikeBridgeRise = 1f;
        private const int BikeBridgeSegments = 12;

        public struct Materials
        {
            public Material stone;
            public Material asphalt;
            public Material sidewalk;
            public Material railing;
            public Material bikeLane;
        }

        public static Materials FromPalette(CityPalette palette)
        {
            return new Materials
            {
                stone = palette.Get("Stone_Quay"),
                asphalt = palette.Get("Asphalt"),
                sidewalk = palette.Get("Sidewalk_LightGrey"),
                railing = palette.Get("Railing_Metal"),
                bikeLane = palette.Get("BikeLane_Red")
            };
        }

        public static void Road(Transform parent, float x, float canalZ, Materials m)
        {
            const float kerb = 0.5f;
            float edge = MapLayout.QuayEdge;
            float h = RoadBridgeHalf;
            Block(parent, "Deck", x - h, x + h, -0.5f, 0f, canalZ - edge, canalZ + edge, m.stone);
            Block(parent, "Carriageway", x - h + kerb, x + h - kerb, 0f, MapLayout.RoadTop, canalZ - edge, canalZ + edge, m.asphalt);
            Block(parent, "KerbWest", x - h, x - h + kerb, 0f, MapLayout.SidewalkTop, canalZ - edge, canalZ + edge, m.sidewalk);
            Block(parent, "KerbEast", x + h - kerb, x + h, 0f, MapLayout.SidewalkTop, canalZ - edge, canalZ + edge, m.sidewalk);

            float railX = h - 0.25f;
            StraightRailing(parent, "RailingWest", x - railX, canalZ - edge, canalZ + edge, MapLayout.SidewalkTop, m.railing);
            StraightRailing(parent, "RailingEast", x + railX, canalZ - edge, canalZ + edge, MapLayout.SidewalkTop, m.railing);
        }

        /// <summary>Railing along Z at a fixed X: posts every 1.5 m, two rails and an invisible blocker.</summary>
        public static void StraightRailing(Transform parent, string name, float x, float z0, float z1, float baseY, Material railing)
        {
            Transform group = Group(parent, name);
            float length = z1 - z0;
            int spans = Mathf.CeilToInt(length / 1.5f);
            for (int i = 0; i <= spans; i++)
            {
                float z = z0 + length * i / spans;
                BuildingKit.Box(group, "Post", new Vector3(x, baseY + 0.5f, z), new Vector3(0.08f, 1f, 0.08f), railing, false);
            }
            float zMid = (z0 + z1) * 0.5f;
            BuildingKit.Box(group, "TopRail", new Vector3(x, baseY + 1f, zMid), new Vector3(0.07f, 0.07f, length), railing, false);
            BuildingKit.Box(group, "MidRail", new Vector3(x, baseY + 0.5f, zMid), new Vector3(0.04f, 0.04f, length), railing, false);
            BuildingKit.Blocker(group, "Blocker", new Vector3(x, baseY + 0.55f, zMid), new Vector3(0.12f, 1.1f, length), Quaternion.identity);
        }

        /// <summary>Railing along X at a fixed Z (quay edges, canal openings).</summary>
        public static void RailingAlongX(Transform parent, string name, float z, float x0, float x1, float baseY, Material railing)
        {
            Transform group = Group(parent, name);
            float length = x1 - x0;
            int spans = Mathf.CeilToInt(length / 1.5f);
            for (int i = 0; i <= spans; i++)
            {
                float x = x0 + length * i / spans;
                BuildingKit.Box(group, "Post", new Vector3(x, baseY + 0.5f, z), new Vector3(0.08f, 1f, 0.08f), railing, false);
            }
            float xMid = (x0 + x1) * 0.5f;
            BuildingKit.Box(group, "TopRail", new Vector3(xMid, baseY + 1f, z), new Vector3(length, 0.07f, 0.07f), railing, false);
            BuildingKit.Box(group, "MidRail", new Vector3(xMid, baseY + 0.5f, z), new Vector3(length, 0.04f, 0.04f), railing, false);
            BuildingKit.Blocker(group, "Blocker", new Vector3(xMid, baseY + 0.55f, z), new Vector3(length, 1.1f, 0.12f), Quaternion.identity);
        }

        /// <summary>Height of the arched deck at a distance dz from the canal centre.</summary>
        public static float ArchHeight(float dz)
        {
            float t = dz / MapLayout.QuayEdge;
            return MapLayout.SidewalkTop + BikeBridgeRise * (1f - t * t);
        }

        public static void Bike(Transform parent, float x, float canalZ, Materials m)
        {
            const float deckThickness = 0.3f;
            float edge = MapLayout.QuayEdge;
            float segment = 2f * edge / BikeBridgeSegments;
            float railOffset = BikeBridgeHalf - 0.1f;

            for (int i = 0; i < BikeBridgeSegments; i++)
            {
                float za = -edge + i * segment;
                float zb = za + segment;
                float ya = ArchHeight(za);
                float yb = ArchHeight(zb);
                float length = Mathf.Sqrt(segment * segment + (yb - ya) * (yb - ya));
                Quaternion tilt = Quaternion.Euler(-Mathf.Atan2(yb - ya, segment) * Mathf.Rad2Deg, 0f, 0f);
                Vector3 mid = new Vector3(x, (ya + yb) * 0.5f, canalZ + (za + zb) * 0.5f);

                BuildingKit.Box(parent, "Deck_" + i, mid + tilt * Vector3.down * (deckThickness * 0.5f),
                    new Vector3(BikeBridgeHalf * 2f, deckThickness, length + 0.04f), tilt, m.bikeLane, true);

                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 railMid = mid + new Vector3(s * railOffset, 0f, 0f);
                    BuildingKit.Box(parent, "TopRail", railMid + Vector3.up, new Vector3(0.07f, 0.07f, length + 0.02f), tilt, m.railing, false);
                    BuildingKit.Box(parent, "MidRail", railMid + Vector3.up * 0.5f, new Vector3(0.04f, 0.04f, length + 0.02f), tilt, m.railing, false);
                    BuildingKit.Blocker(parent, "RailBlocker", railMid + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, length + 0.02f), tilt);
                    BuildingKit.Box(parent, "Post", new Vector3(x + s * railOffset, ya + 0.5f, canalZ + za),
                        new Vector3(0.08f, 1f, 0.08f), m.railing, false);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                BuildingKit.Box(parent, "Post", new Vector3(x + s * railOffset, ArchHeight(edge) + 0.5f, canalZ + edge),
                    new Vector3(0.08f, 1f, 0.08f), m.railing, false);
            }
        }

        private static void Block(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material material)
        {
            BuildingKit.Box(parent, name, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, y1 - y0, z1 - z0), material, true);
        }

        private static Transform Group(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
