using UnityEngine;
using UnityEngine.Rendering;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// Ground, canals, quays, streets, alleys, bridges and canal steps of the expansion. Everything joins the
    /// original neighbourhood (X -80..80, Z -50..50) edge to edge, without gaps or overlapping top faces.
    /// </summary>
    public static class TerrainPart
    {
        private const float StreetEnd = PlayHalfX - HedgeInner - 0.2f; // streets stop at the boundary hedge

        public static void Build(Transform root, CityPalette p)
        {
            BuildGround(PropKit.Group(root, "Ground"), p);
            BuildCanals(PropKit.Group(root, "Canals"), p);
            BuildStreets(PropKit.Group(root, "Streets"), p);
            BuildBridges(PropKit.Group(root, "Bridges"), p);
        }

        private static void BuildGround(Transform parent, CityPalette p)
        {
            Material grass = p.Get("Ground_GreyGreen");
            // East and west of the original neighbourhood, between the main canal and the new canals.
            for (int s = -1; s <= 1; s += 2)
            {
                float x0 = s > 0 ? BaseHalfX : -PlayHalfX;
                float x1 = s > 0 ? PlayHalfX : -BaseHalfX;
                string side = s > 0 ? "East" : "West";
                PropKit.Block(parent, "Ground" + side + "_N", x0, x1, -0.5f, 0f, QuayEdge, BaseHalfZ, grass);
                PropKit.Block(parent, "Ground" + side + "_S", x0, x1, -0.5f, 0f, -BaseHalfZ, -QuayEdge, grass);
            }
            // North and south districts beyond the new canals.
            PropKit.Block(parent, "GroundNorthDistrict", -PlayHalfX, PlayHalfX, -0.5f, 0f, NorthCanalZ + QuayEdge, PlayHalfZ, grass);
            PropKit.Block(parent, "GroundSouthDistrict", -PlayHalfX, PlayHalfX, -0.5f, 0f, -PlayHalfZ, SouthCanalZ - QuayEdge, grass);
        }

        private static void BuildCanals(Transform parent, CityPalette p)
        {
            Material stone = p.Get("Stone_Quay");
            Material bed = p.Get("CanalBed");
            Material water = p.Get("Water_Canal");
            float ringInner = PlayHalfX + QuayWall;   // 151.2: where the outer canal water starts

            // Main canal continuation, east and west.
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s > 0 ? "East" : "West";
                float x0 = s > 0 ? BaseHalfX : -ringInner;
                float x1 = s > 0 ? ringInner : -BaseHalfX;
                Transform group = PropKit.Group(parent, "MainCanal" + side);
                WaterRect(group, "Water", x0, x1, -CanalHalf, CanalHalf, water, bed);
                float wallX0 = s > 0 ? BaseHalfX : -PlayHalfX;
                float wallX1 = s > 0 ? PlayHalfX : -BaseHalfX;
                QuayWallsAlongX(group, wallX0, wallX1, 0f, s * 115f, stone);
            }

            // The two new canals parallel to the main one.
            float[] canals = { NorthCanalZ, SouthCanalZ };
            string[] names = { "NorthCanal", "SouthCanal" };
            for (int c = 0; c < canals.Length; c++)
            {
                Transform group = PropKit.Group(parent, names[c]);
                WaterRect(group, "Water", -ringInner, ringInner, canals[c] - CanalHalf, canals[c] + CanalHalf, water, bed);
                QuayWallsAlongX(group, -PlayHalfX, PlayHalfX, canals[c], 0f, stone);
            }

            BuildOuterRing(PropKit.Group(parent, "OuterCanal"), stone, bed, water);
            BuildSteps(PropKit.Group(parent, "QuaySteps"), stone);
        }

        /// <summary>The ring of water around the play area, its inner quay walls and the far bank's quay wall.</summary>
        private static void BuildOuterRing(Transform parent, Material stone, Material bed, Material water)
        {
            float ringInner = PlayHalfX + QuayWall;
            float ringOuterX = WorldHalfX - QuayWall;   // 161.2
            float ringInnerZ = PlayHalfZ + QuayWall;    // 94
            float ringOuterZ = WorldHalfZ - QuayWall;   // 104

            float far = EastWorldX - QuayWall;          // 372.4: the ring goes around the island in the east
            WaterRect(parent, "WaterNorth", -ringOuterX, far, ringInnerZ, ringOuterZ, water, bed);
            WaterRect(parent, "WaterSouth", -ringOuterX, far, -ringOuterZ, -ringInnerZ, water, bed);
            WaterRect(parent, "WaterEast", ringInner, ringOuterX, -ringInnerZ, ringInnerZ, water, bed);
            WaterRect(parent, "WaterWest", -ringOuterX, -ringInner, -ringInnerZ, ringInnerZ, water, bed);

            // Inner walls along X (north and south) span the full width including the corners.
            Wall(parent, "InnerWallNorth", -ringInner, ringInner, PlayHalfZ, ringInnerZ, stone);
            Wall(parent, "InnerWallSouth", -ringInner, ringInner, -ringInnerZ, -PlayHalfZ, stone);

            // Inner walls along Z (east and west), open where the three canals flow into the ring.
            float[] cuts =
            {
                -PlayHalfZ, SouthCanalZ - CanalHalf, SouthCanalZ + CanalHalf, -CanalHalf, CanalHalf,
                NorthCanalZ - CanalHalf, NorthCanalZ + CanalHalf, PlayHalfZ
            };
            for (int i = 0; i < cuts.Length; i += 2)
            {
                InnerWallEast(parent, i, ringInner, cuts[i], cuts[i + 1], stone);
                Wall(parent, "InnerWallWest_" + i, -ringInner, -PlayHalfX, cuts[i], cuts[i + 1], stone);
            }

            // The quays of the big part in the south and the east, lower under the bridges; in the north and the west is the sea.
            float from = -WorldHalfX;
            for (int i = 0; i <= SouthBridges.Length; i++)
            {
                float to = i < SouthBridges.Length ? SouthBridges[i] - BridgeKit.RoadBridgeHalf : EastWorldX;
                Wall(parent, "FarWallSouth_" + i, from, to, -WorldHalfZ, -ringOuterZ, stone);
                if (i < SouthBridges.Length)
                {
                    from = SouthBridges[i] + BridgeKit.RoadBridgeHalf;
                    PropKit.Block(parent, "FarWallSouth_UnderBridge_" + i, to, from, CanalBottom, -0.5f, -WorldHalfZ, -ringOuterZ, stone);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float end = side > 0 ? WorldHalfZ : ringOuterZ;
                Wall(parent, "FarWallEast_" + side, far, EastWorldX, Mathf.Min(side * CrossingOuter, side * end), Mathf.Max(side * CrossingOuter, side * end), stone);
                PropKit.Block(parent, "FarWallEast_UnderBridge_" + side, far, EastWorldX, CanalBottom, -0.5f, Mathf.Min(side * CanalHalf, side * CrossingOuter),
                    Mathf.Max(side * CanalHalf, side * CrossingOuter), stone);
            }
        }

        /// <summary>The quay in the east, lower where the bridges to the island start.</summary>
        private static void InnerWallEast(Transform parent, int index, float ringInner, float z0, float z1, Material stone)
        {
            float a = Mathf.Max(z0, -CrossingOuter);
            float b = Mathf.Min(z1, -QuayEdge);
            if (z0 >= 0f)
            {
                a = Mathf.Max(z0, QuayEdge);
                b = Mathf.Min(z1, CrossingOuter);
            }
            if (b <= a)
            {
                Wall(parent, "InnerWallEast_" + index, PlayHalfX, ringInner, z0, z1, stone);
                return;
            }
            Wall(parent, "InnerWallEast_" + index + "_A", PlayHalfX, ringInner, z0, a, stone);
            PropKit.Block(parent, "InnerWallEast_" + index + "_UnderBridge", PlayHalfX, ringInner, CanalBottom, -0.5f, a, b, stone);
            Wall(parent, "InnerWallEast_" + index + "_B", PlayHalfX, ringInner, b, z1, stone);
        }

        /// <summary>Quay walls on both sides of a canal along X, lowered under an 8 m road bridge at bridgeX (if any).</summary>
        private static void QuayWallsAlongX(Transform parent, float x0, float x1, float canalZ, float bridgeX, Material stone)
        {
            bool hasBridge = bridgeX > x0 && bridgeX < x1 && HasRoadBridge(bridgeX, canalZ);
            for (int side = -1; side <= 1; side += 2)
            {
                float z0 = side > 0 ? canalZ + CanalHalf : canalZ - QuayEdge;
                float z1 = side > 0 ? canalZ + QuayEdge : canalZ - CanalHalf;
                string label = side > 0 ? "North" : "South";
                if (!hasBridge)
                {
                    Wall(parent, "QuayWall" + label, x0, x1, z0, z1, stone);
                    continue;
                }
                float b0 = bridgeX - BridgeKit.RoadBridgeHalf;
                float b1 = bridgeX + BridgeKit.RoadBridgeHalf;
                Wall(parent, "QuayWall" + label + "_A", x0, b0, z0, z1, stone);
                PropKit.Block(parent, "QuayWall" + label + "_UnderBridge", b0, b1, CanalBottom, 0f, z0, z1, stone);
                Wall(parent, "QuayWall" + label + "_B", b1, x1, z0, z1, stone);
            }
        }

        private static bool HasRoadBridge(float x, float canalZ)
        {
            for (int i = 0; i < NewBridges.Length; i++)
            {
                if (NewBridges[i].type == BridgeType.Road && Mathf.Approximately(NewBridges[i].x, x)
                    && Mathf.Approximately(NewBridges[i].canalZ, canalZ))
                {
                    return true;
                }
            }
            return false;
        }

        public static void Wall(Transform parent, string name, float x0, float x1, float z0, float z1, Material stone)
        {
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f)
            {
                return;
            }
            PropKit.Block(parent, name, x0, x1, CanalBottom, SidewalkTop, z0, z1, stone);
        }

        /// <summary>Canal bed plus a water plane (no collider on the water, a trigger like the original canal).</summary>
        public static void WaterRect(Transform parent, string name, float x0, float x1, float z0, float z1, Material water, Material bed)
        {
            PropKit.Block(parent, name + "_Bed", x0, x1, CanalBottom - 0.3f, CanalBottom, z0, z1, bed);
            GameObject plane = new GameObject(name);
            plane.transform.SetParent(parent, false);
            plane.transform.localPosition = new Vector3((x0 + x1) * 0.5f, WaterLevel, (z0 + z1) * 0.5f);
            plane.transform.localScale = new Vector3(x1 - x0, 1f, z1 - z0);
            plane.AddComponent<MeshFilter>().sharedMesh = WaterQuad.Mesh;
            MeshRenderer renderer = plane.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Stone steps against the quay walls so anyone who falls in can climb out (like the original canal).</summary>
        private static void BuildSteps(Transform parent, Material stone)
        {
            // (x start, canal z, side): side +1 = against the north wall, -1 = against the south wall.
            Vector3[] spots =
            {
                new Vector3(95f, 0f, 1f), new Vector3(135f, 0f, -1f), new Vector3(-100f, 0f, -1f), new Vector3(-140f, 0f, 1f),
                new Vector3(-110f, NorthCanalZ, 1f), new Vector3(-75f, NorthCanalZ, -1f), new Vector3(25f, NorthCanalZ, 1f),
                new Vector3(95f, NorthCanalZ, -1f), new Vector3(130f, NorthCanalZ, 1f),
                new Vector3(-125f, SouthCanalZ, -1f), new Vector3(-20f, SouthCanalZ, 1f), new Vector3(20f, SouthCanalZ, -1f),
                new Vector3(120f, SouthCanalZ, 1f)
            };
            for (int s = 0; s < spots.Length; s++)
            {
                StepsAt(PropKit.Group(parent, "Steps_" + s), spots[s].x, spots[s].y, spots[s].z > 0f, stone);
            }
        }

        /// <summary>One flight of steps up from the canal bed along the north or the south quay wall.</summary>
        public static void StepsAt(Transform group, float x0, float canalZ, bool north, Material stone)
        {
            const int steps = 8;
            const float run = 0.45f;
            float rise = (SidewalkTop - CanalBottom) / steps;
            float z0 = north ? canalZ + CanalHalf - 1f : canalZ - CanalHalf;
            for (int i = 0; i < steps; i++)
            {
                float x = x0 + i * run;
                PropKit.Block(group, "Step_" + i, x, x + run, CanalBottom, CanalBottom + (i + 1) * rise, z0, z0 + 1f, stone);
            }
        }

        private static void BuildStreets(Transform parent, CityPalette p)
        {
            Material asphalt = p.Get("Asphalt");
            Material bike = p.Get("BikeLane_Red");
            Material walk = p.Get("Sidewalk_LightGrey");
            Material cobble = p.Get("Cobble_Square");

            // Main canal streets continue east and west with the original section.
            for (int s = -1; s <= 1; s += 2)
            {
                float x0 = s > 0 ? BaseHalfX : -StreetEnd;
                float x1 = s > 0 ? StreetEnd : -BaseHalfX;
                float bridgeX = s * 115f;
                Transform group = PropKit.Group(parent, s > 0 ? "MainStreetEast" : "MainStreetWest");
                for (int side = -1; side <= 1; side += 2)
                {
                    float lo = Mathf.Min(x0, x1);
                    float hi = Mathf.Max(x0, x1);
                    float b0 = bridgeX - BridgeKit.RoadBridgeHalf;
                    float b1 = bridgeX + BridgeKit.RoadBridgeHalf;
                    Band(group, "QuaySidewalk_A", lo, b0, SidewalkTop, side, QuayEdge, 8f, walk);
                    Band(group, "CrossingRoad", b0, b1, RoadTop, side, QuayEdge, 8f, asphalt);
                    Band(group, "QuaySidewalk_B", b1, hi, SidewalkTop, side, QuayEdge, 8f, walk);
                    Band(group, "BikeLaneCanalSide", lo, hi, RoadTop, side, 8f, 10f, bike);
                    Band(group, "Road", lo, hi, RoadTop, side, 10f, 16f, asphalt);
                    Band(group, "BikeLaneHouseSide", lo, hi, RoadTop, side, 16f, 18f, bike);
                    Band(group, "HouseSidewalk", lo, hi, SidewalkTop, side, 18f, 21f, walk);
                }
            }

            // Paved alleys from the house-side sidewalks (Z +/-21) to the quays of the new canals (Z +/-47..50).
            Transform alleys = PropKit.Group(parent, "Alleys");
            for (int i = 0; i < Connectors.Length; i++)
            {
                float half = Connectors[i].y * 0.5f;
                float x = Connectors[i].x;
                PropKit.Block(alleys, "AlleyNorth_" + i, x - half, x + half, 0f, SidewalkTop, 21f, BaseHalfZ - 3f, walk);
                PropKit.Block(alleys, "AlleySouth_" + i, x - half, x + half, 0f, SidewalkTop, -BaseHalfZ + 3f, -21f, walk);
            }

            // Quay promenades on the near side of the new canals.
            Transform near = PropKit.Group(parent, "NearQuays");
            PropKit.Block(near, "PromenadeNorth", -StreetEnd, StreetEnd, 0f, SidewalkTop, BaseHalfZ - 3f, BaseHalfZ, walk);
            PropKit.Block(near, "PromenadeSouth", -StreetEnd, StreetEnd, 0f, SidewalkTop, -BaseHalfZ, -BaseHalfZ + 3f, walk);

            // Far side: quay sidewalk, road, house sidewalk (north and south district).
            for (int side = -1; side <= 1; side += 2)
            {
                Transform group = PropKit.Group(parent, side > 0 ? "NorthQuayStreet" : "SouthQuayStreet");
                float quay = NorthQuayStreetStart;
                if (side > 0)
                {
                    // The town hall square interrupts sidewalk and road; it is paved with cobbles instead.
                    Band(group, "QuaySidewalk_W", -StreetEnd, SquareMinX, SidewalkTop, side, quay, NorthRoadStart, walk);
                    Band(group, "QuaySidewalk_E", SquareMaxX, StreetEnd, SidewalkTop, side, quay, NorthRoadStart, walk);
                    Band(group, "Road_W", -StreetEnd, SquareMinX, RoadTop, side, NorthRoadStart, NorthRoadEnd, asphalt);
                    Band(group, "Road_E", SquareMaxX, StreetEnd, RoadTop, side, NorthRoadStart, NorthRoadEnd, asphalt);
                    Band(group, "HouseSidewalk_W", -StreetEnd, SquareMinX, SidewalkTop, side, NorthRoadEnd, NorthFrontLine, walk);
                    Band(group, "HouseSidewalk_E", SquareMaxX, StreetEnd, SidewalkTop, side, NorthRoadEnd, NorthFrontLine, walk);
                    PropKit.Block(group, "TownHallSquare", SquareMinX, SquareMaxX, 0f, SidewalkTop, quay, TownHallFrontZ - 2.8f, cobble);
                }
                else
                {
                    Band(group, "QuaySidewalk", -StreetEnd, StreetEnd, SidewalkTop, side, quay, NorthRoadStart, walk);
                    Band(group, "Road", -StreetEnd, StreetEnd, RoadTop, side, NorthRoadStart, NorthRoadEnd, asphalt);
                    Band(group, "HouseSidewalk", -StreetEnd, StreetEnd, SidewalkTop, side, NorthRoadEnd, NorthFrontLine, walk);
                }
            }
        }

        /// <summary>A band between two distances from Z = 0 on one side (+1 north, -1 south).</summary>
        public static void Band(Transform parent, string name, float x0, float x1, float top, float side, float near, float far, Material material, float bottom = 0f)
        {
            if (x1 - x0 < 0.01f)
            {
                return;
            }
            float z0 = Mathf.Min(side * near, side * far);
            float z1 = Mathf.Max(side * near, side * far);
            PropKit.Block(parent, name, x0, x1, bottom, top, z0, z1, material);
        }

        private static void BuildBridges(Transform parent, CityPalette p)
        {
            BridgeKit.Materials materials = BridgeKit.FromPalette(p);
            for (int i = 0; i < NewBridges.Length; i++)
            {
                BridgeSpot spot = NewBridges[i];
                Transform group = PropKit.Group(parent, spot.name);
                if (spot.type == BridgeType.Road)
                {
                    BridgeKit.Road(group, spot.x, spot.canalZ, materials);
                }
                else
                {
                    BridgeKit.Bike(group, spot.x, spot.canalZ, materials);
                }
            }
        }
    }
}
