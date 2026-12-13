using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    public enum GableType
    {
        Step,
        Bell,
        Neck,
        Flat
    }

    /// <summary>
    /// A narrow Dutch canal house built from cubes. Use the Rebuild button in the Inspector after changing fields.
    /// The inside is empty; interiors are added later at the InteriorAnchor.
    /// </summary>
    public class CanalHouse : ProceduralBuilding
    {
        private const float DoorWidth = 1.1f;
        private const float DoorHeight = 2.3f;

        [SerializeField, Range(4.5f, 7f)] private float width = 5.5f;
        [SerializeField, Min(4f)] private float depth = 10f;
        [SerializeField, Range(2, 4)] private int floors = 3;
        [SerializeField, Range(2.6f, 4f)] private float floorHeight = 3f;
        [SerializeField] private Color brickColor = new Color(0.52f, 0.25f, 0.18f);
        [SerializeField] private GableType gableType = GableType.Step;
        [SerializeField] private bool hasDoorLeft = true;

        public override Color WallColor => brickColor;
        public override string WallMaterialPrefix => "Brick";

        public float Width => width;
        public float Depth => depth;
        public int Floors => floors;
        public float FloorHeight => floorHeight;
        public GableType Gable => gableType;
        public bool HasDoorLeft => hasDoorLeft;

        /// <summary>Height of the front wall top (where a gable or flat roof starts).</summary>
        public float EaveHeight => floors * floorHeight;

        /// <summary>Height of the front gable above the eaves (0 for a flat roof).</summary>
        public float GableHeight => gableType == GableType.Flat ? 0f : width * (gableType == GableType.Bell ? 0.8f : 0.75f);

        /// <summary>Height of the pitched roof's ridge above the eaves (0 for a flat roof).</summary>
        public float RidgeHeight => GableHeight * 0.8f;

        /// <summary>Local X of the front door's centre.</summary>
        public float DoorX
        {
            get
            {
                Layout(out _, out float columnWidth, out _, out int doorColumn);
                return ColumnCenter(doorColumn, columnWidth);
            }
        }

        /// <summary>The front windows (door excluded), in local space, ground floor first. Same layout Build uses.</summary>
        public void FrontWindows(List<WallOpening> result)
        {
            result.Clear();
            Layout(out int columns, out float columnWidth, out float windowWidth, out int doorColumn);
            for (int f = 0; f < floors; f++)
            {
                for (int c = 0; c < columns; c++)
                {
                    if (f == 0 && c == doorColumn)
                    {
                        continue;
                    }
                    result.Add(WindowOpening(f, c, columnWidth, windowWidth));
                }
            }
        }

        private void Layout(out int columns, out float columnWidth, out float windowWidth, out int doorColumn)
        {
            columns = width >= 6f ? 3 : 2;
            columnWidth = width / columns;
            windowWidth = Mathf.Min(1.2f, columnWidth - 0.7f);
            doorColumn = hasDoorLeft ? 0 : columns - 1;
        }

        private WallOpening WindowOpening(int floor, int column, float columnWidth, float windowWidth)
        {
            float floorBase = floor * floorHeight;
            float sill = floor == 0 ? 0.8f : floorBase + 0.8f;
            float top = floor == 0 ? GroundFloorTop + DoorHeight : floorBase + floorHeight - 0.5f;
            float cx = ColumnCenter(column, columnWidth);
            return new WallOpening(cx - windowWidth * 0.5f, cx + windowWidth * 0.5f, sill, top);
        }

        public void Configure(float width, float depth, int floors, float floorHeight, Color brickColor, GableType gableType, bool hasDoorLeft)
        {
            this.width = width;
            this.depth = depth;
            this.floors = floors;
            this.floorHeight = floorHeight;
            this.brickColor = brickColor;
            this.gableType = gableType;
            this.hasDoorLeft = hasDoorLeft;
        }

        protected override float Build(Transform root)
        {
            float height = floors * floorHeight;
            Layout(out int columns, out float columnWidth, out float windowWidth, out int doorColumn);
            float doorX = ColumnCenter(doorColumn, columnWidth);

            List<WallOpening> front = new List<WallOpening>();
            List<WallOpening> back = new List<WallOpening>();
            WallOpening door = new WallOpening(doorX - DoorWidth * 0.5f, doorX + DoorWidth * 0.5f, GroundFloorTop, GroundFloorTop + DoorHeight);

            for (int f = 0; f < floors; f++)
            {
                for (int c = 0; c < columns; c++)
                {
                    WallOpening window = WindowOpening(f, c, columnWidth, windowWidth);
                    front.Add(f == 0 && c == doorColumn ? door : window);
                    back.Add(window);
                }
            }

            float half = width * 0.5f;
            BuildingKit.Wall(root, "FrontWall", -half, half, 0f, height, 0f, WallThickness, front, materials.wall);
            BuildingKit.Wall(root, "BackWall", -half, half, 0f, height, depth - WallThickness, WallThickness, back, materials.wall);
            BuildSideWalls(root, width, depth, height);
            BuildSlabs(root, width, depth, floors, floorHeight);

            for (int i = 0; i < front.Count; i++)
            {
                if (front[i].uMin == door.uMin && front[i].vMin == door.vMin)
                {
                    BuildingKit.Door(root, door, 0f, 1f, materials);
                }
                else
                {
                    BuildingKit.Window(root, front[i], 0f, 1f, materials, true);
                }
            }
            for (int i = 0; i < back.Count; i++)
            {
                BuildingKit.Window(root, back[i], depth, -1f, materials, false);
            }

            if (gableType == GableType.Flat)
            {
                BuildFlatRoof(root, width, depth, height);
            }
            else
            {
                BuildGabledRoof(root, height);
            }

            return doorX;
        }

        private float ColumnCenter(int column, float columnWidth)
        {
            return -width * 0.5f + (column + 0.5f) * columnWidth;
        }

        private void BuildGabledRoof(Transform root, float eaveHeight)
        {
            float gableHeight = width * (gableType == GableType.Bell ? 0.8f : 0.75f);

            // Front and back gables. Every slice is at least as wide as the roof triangle at its
            // bottom edge, so the pitched roof behind is always hidden from the street.
            BuildGable(root, "FrontGable", eaveHeight, gableHeight, WallThickness * 0.5f);
            BuildGable(root, "BackGable", eaveHeight, gableHeight, depth - WallThickness * 0.5f);

            float ridge = gableHeight * 0.8f;
            float half = width * 0.5f;
            float slope = Mathf.Atan2(ridge, half) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(half * half + ridge * ridge) + 0.05f;
            float roofDepth = depth - WallThickness;
            const float roofThickness = 0.15f;

            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion rotation = Quaternion.Euler(0f, 0f, -side * slope);
                Vector3 mid = new Vector3(side * half * 0.5f, eaveHeight + ridge * 0.5f, depth * 0.5f);
                Vector3 center = mid + rotation * Vector3.up * (roofThickness * 0.5f);
                BuildingKit.Box(root, side < 0 ? "RoofLeft" : "RoofRight", center,
                    new Vector3(length, roofThickness, roofDepth), rotation, materials.roof, true);
            }
        }

        private void BuildGable(Transform root, string name, float baseY, float gableHeight, float z)
        {
            float half = width * 0.5f;
            switch (gableType)
            {
                case GableType.Step:
                    const int steps = 4;
                    for (int i = 0; i < steps; i++)
                    {
                        float y0 = gableHeight * i / steps;
                        float y1 = gableHeight * (i + 1) / steps;
                        float hw = half * (1f - (float)i / steps);
                        GableSlice(root, name, hw, baseY + y0, baseY + y1, z, materials.wall);
                        GableSlice(root, name + "Cap", hw + 0.04f, baseY + y1, baseY + y1 + 0.08f, z, materials.stone, 0.06f);
                    }
                    break;

                case GableType.Bell:
                    const int slices = 10;
                    for (int i = 0; i < slices; i++)
                    {
                        float t = (float)i / slices;
                        GableSlice(root, name, half * BellProfile(t),
                            baseY + gableHeight * t, baseY + gableHeight * (t + 1f / slices), z, materials.wall);
                    }
                    float topHalf = half * BellProfile(1f);
                    GableSlice(root, name + "Crown", topHalf * 0.75f, baseY + gableHeight, baseY + gableHeight + 0.35f, z, materials.trim, 0.06f);
                    GableSlice(root, name + "Cap", topHalf * 0.9f, baseY + gableHeight + 0.35f, baseY + gableHeight + 0.45f, z, materials.trim, 0.1f);
                    break;

                case GableType.Neck:
                    GableSlice(root, name, half, baseY, baseY + gableHeight * 0.25f, z, materials.wall);
                    GableSlice(root, name + "Cap", half + 0.04f, baseY + gableHeight * 0.25f, baseY + gableHeight * 0.25f + 0.08f, z, materials.trim, 0.06f);
                    GableSlice(root, name, half * 0.75f, baseY + gableHeight * 0.25f, baseY + gableHeight * 0.5f, z, materials.wall);
                    GableSlice(root, name + "Cap", half * 0.75f + 0.04f, baseY + gableHeight * 0.5f, baseY + gableHeight * 0.5f + 0.08f, z, materials.trim, 0.06f);
                    GableSlice(root, name, half * 0.5f, baseY + gableHeight * 0.5f, baseY + gableHeight, z, materials.wall);
                    GableSlice(root, name + "Pediment", half * 0.5f + 0.08f, baseY + gableHeight, baseY + gableHeight + 0.2f, z, materials.trim, 0.1f);
                    GableSlice(root, name + "Crown", half * 0.25f, baseY + gableHeight + 0.2f, baseY + gableHeight + 0.5f, z, materials.trim, 0.06f);
                    break;
            }
        }

        /// <summary>Half-width factor of a bell gable: rounded shoulders that curve into a straight neck.</summary>
        private static float BellProfile(float t)
        {
            const float neck = 0.42f;
            const float shoulderEnd = 0.58f;
            if (t >= shoulderEnd)
            {
                return neck;
            }
            float s = t / shoulderEnd;
            return 1f - (1f - neck) * s * s;
        }

        private static void GableSlice(Transform root, string name, float halfWidth, float y0, float y1, float z, Material material, float extraDepth = 0f)
        {
            BuildingKit.Box(root, name, new Vector3(0f, (y0 + y1) * 0.5f, z),
                new Vector3(halfWidth * 2f, y1 - y0, WallThickness + extraDepth), material, true);
        }
    }
}
