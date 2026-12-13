using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// A wider public building (shop, bank, police station) with a centred door, flat roof,
    /// optional big glass shop front, optional front pillars and a TextMeshPro sign.
    /// </summary>
    public class PublicBuilding : ProceduralBuilding
    {
        private const float WindowSill = 0.8f;
        private const float SignDepth = 0.12f;

        [SerializeField, Min(6f)] private float width = 10f;
        [SerializeField, Min(6f)] private float depth = 12f;
        [SerializeField, Range(1, 5)] private int floors = 2;
        [SerializeField, Range(2.6f, 5f)] private float floorHeight = 3.2f;
        [SerializeField] private Color wallColor = new Color(0.6f, 0.6f, 0.6f);
        [SerializeField, Tooltip("Large glass shop front on the ground floor instead of windows.")]
        private bool glassFront;
        [SerializeField, Range(0, 8)] private int pillarCount;
        [SerializeField, Min(1f)] private float doorWidth = 1.6f;

        [Header("Sign")]
        [SerializeField] private string signText = "Shop";
        [SerializeField] private Color signColor = new Color(0.2f, 0.2f, 0.22f);
        [SerializeField] private Color signTextColor = Color.white;

        public override Color WallColor => wallColor;
        public override Color AccentColor => signColor;
        public override string WallMaterialPrefix => "Facade";

        public float Width => width;

        /// <summary>True when the ground floor is a big glass shop front.</summary>
        public bool GlassFront => glassFront;

        public void Configure(float width, float depth, int floors, float floorHeight, Color wallColor,
            bool glassFront, int pillarCount, float doorWidth, string signText, Color signColor, Color signTextColor)
        {
            this.width = width;
            this.depth = depth;
            this.floors = floors;
            this.floorHeight = floorHeight;
            this.wallColor = wallColor;
            this.glassFront = glassFront;
            this.pillarCount = pillarCount;
            this.doorWidth = doorWidth;
            this.signText = signText;
            this.signColor = signColor;
            this.signTextColor = signTextColor;
        }

        protected override float Build(Transform root)
        {
            float height = floors * floorHeight;
            float half = width * 0.5f;
            int columns = Mathf.Max(3, Mathf.FloorToInt(width / 2.6f));
            if (columns % 2 == 0)
            {
                columns--; // odd, so the middle column is the door
            }
            float columnWidth = width / columns;
            float windowWidth = Mathf.Min(1.4f, columnWidth - 0.8f);
            int doorColumn = columns / 2;

            float groundTop = glassFront ? floorHeight - 1.1f : GroundFloorTop + 2.45f;
            WallOpening door = new WallOpening(-doorWidth * 0.5f, doorWidth * 0.5f, GroundFloorTop, GroundFloorTop + 2.4f);
            WallOpening shopFront = new WallOpening(-half + 0.6f, half - 0.6f, GroundFloorTop + 0.25f, groundTop);
            if (glassFront)
            {
                shopFront.vMin = GroundFloorTop;
            }

            List<WallOpening> front = new List<WallOpening>();
            List<WallOpening> frontWindows = new List<WallOpening>();
            List<WallOpening> back = new List<WallOpening>();

            for (int f = 0; f < floors; f++)
            {
                float floorBase = f * floorHeight;
                float sill = floorBase + WindowSill;
                float top = f == 0 ? groundTop : floorBase + floorHeight - 0.5f;
                for (int c = 0; c < columns; c++)
                {
                    float cx = -half + (c + 0.5f) * columnWidth;
                    WallOpening window = new WallOpening(cx - windowWidth * 0.5f, cx + windowWidth * 0.5f, sill, top);
                    back.Add(window);
                    if (f == 0 && (glassFront || c == doorColumn))
                    {
                        continue;
                    }
                    front.Add(window);
                    frontWindows.Add(window);
                }
            }
            front.Add(glassFront ? shopFront : door);

            BuildingKit.Wall(root, "FrontWall", -half, half, 0f, height, 0f, WallThickness, front, materials.wall);
            BuildingKit.Wall(root, "BackWall", -half, half, 0f, height, depth - WallThickness, WallThickness, back, materials.wall);
            BuildSideWalls(root, width, depth, height);
            BuildSlabs(root, width, depth, floors, floorHeight);
            BuildFlatRoof(root, width, depth, height);

            for (int i = 0; i < frontWindows.Count; i++)
            {
                BuildingKit.Window(root, frontWindows[i], 0f, 1f, materials, true);
            }
            for (int i = 0; i < back.Count; i++)
            {
                BuildingKit.Window(root, back[i], depth, -1f, materials, false);
            }

            if (glassFront)
            {
                BuildShopFront(root, shopFront);
            }
            else
            {
                BuildingKit.Door(root, door, 0f, 1f, materials);
            }

            float signFrontZ = 0f;
            float signY = groundTop + 0.5f;
            if (pillarCount > 0)
            {
                signFrontZ = BuildPortico(root, door);
                signY = 2f * floorHeight + 0.25f;
            }
            BuildSign(root, signY, signFrontZ, pillarCount > 0 ? 0.45f : 0.7f);

            return 0f;
        }

        /// <summary>Glass panes left and right of a glass double door, with a transom and mullions.</summary>
        private void BuildShopFront(Transform root, WallOpening o)
        {
            const float z = 0.17f;
            float doorHalf = doorWidth * 0.5f;
            float doorTop = GroundFloorTop + 2.4f;

            BuildingKit.Box(root, "ShopGlassLeft", new Vector3((o.uMin - doorHalf) * 0.5f, o.CenterV, z),
                new Vector3(-doorHalf - o.uMin, o.Height, 0.04f), materials.ShopGlass, true);
            BuildingKit.Box(root, "ShopGlassRight", new Vector3((o.uMax + doorHalf) * 0.5f, o.CenterV, z),
                new Vector3(o.uMax - doorHalf, o.Height, 0.04f), materials.ShopGlass, true);
            BuildingKit.Box(root, "ShopTransom", new Vector3(0f, (doorTop + o.vMax) * 0.5f, z),
                new Vector3(doorWidth, o.vMax - doorTop, 0.04f), materials.ShopGlass, true);
            BuildingKit.Box(root, "ShopDoorLeft", new Vector3(-doorHalf * 0.5f, (GroundFloorTop + doorTop) * 0.5f, 0.12f),
                new Vector3(doorHalf - 0.02f, doorTop - GroundFloorTop, 0.05f), materials.ShopGlass, true);
            BuildingKit.Box(root, "ShopDoorRight", new Vector3(doorHalf * 0.5f, (GroundFloorTop + doorTop) * 0.5f, 0.12f),
                new Vector3(doorHalf - 0.02f, doorTop - GroundFloorTop, 0.05f), materials.ShopGlass, true);

            BuildingKit.Frame(root, o, 0.1f, materials.trim, true);
            BuildingKit.Frame(root, new WallOpening(-doorHalf, doorHalf, GroundFloorTop, doorTop), 0.08f, materials.trim, false);

            int mullions = Mathf.Max(1, Mathf.RoundToInt(o.Width / 2f));
            for (int i = 1; i < mullions; i++)
            {
                float x = o.uMin + o.Width * i / mullions;
                if (Mathf.Abs(x) < doorHalf + 0.3f)
                {
                    continue;
                }
                BuildingKit.Box(root, "ShopMullion", new Vector3(x, o.CenterV, 0.1f),
                    new Vector3(0.08f, o.Height, 0.1f), materials.trim, false);
            }
        }

        /// <summary>Front steps, pillars over two floors and an entablature. Returns the entablature's front z.</summary>
        private float BuildPortico(Transform root, WallOpening door)
        {
            const float porticoDepth = 1.6f;
            const float stepHeight = 0.3f;
            const float radius = 0.3f;
            float half = width * 0.5f;
            float pillarHeight = 2f * floorHeight - stepHeight;
            float pillarZ = -porticoDepth + 0.5f;

            BuildingKit.Box(root, "PorticoStep", new Vector3(0f, stepHeight * 0.5f, -porticoDepth * 0.5f),
                new Vector3(width, stepHeight, porticoDepth), materials.stone, true);

            for (int i = 0; i < pillarCount; i++)
            {
                float x = -half + (i + 0.5f) * width / pillarCount;
                if (Mathf.Abs(x) < door.Width * 0.5f + radius + 0.2f)
                {
                    continue; // never block the door
                }
                Vector3 bottom = new Vector3(x, stepHeight, pillarZ);
                BuildingKit.Box(root, "PillarBase", bottom + new Vector3(0f, 0.1f, 0f), new Vector3(0.8f, 0.2f, 0.8f), materials.stone, true);
                BuildingKit.Column(root, "Pillar", bottom, radius, pillarHeight, materials.stone);
                BuildingKit.Box(root, "PillarCapital", bottom + new Vector3(0f, pillarHeight - 0.12f, 0f), new Vector3(0.8f, 0.24f, 0.8f), materials.stone, true);
            }

            float entablatureTop = 2f * floorHeight + 0.5f;
            BuildingKit.Box(root, "Entablature", new Vector3(0f, 2f * floorHeight + 0.25f, -porticoDepth * 0.5f),
                new Vector3(width, 0.5f, porticoDepth), materials.stone, true);
            BuildingKit.Box(root, "EntablatureCornice", new Vector3(0f, entablatureTop + 0.06f, -porticoDepth * 0.5f - 0.05f),
                new Vector3(width + 0.1f, 0.12f, porticoDepth + 0.1f), materials.trim, true);
            return -porticoDepth;
        }

        private void BuildSign(Transform root, float centerY, float frontZ, float boardHeight)
        {
            float boardWidth = glassFront ? width - 2f : Mathf.Min(width * 0.6f, 5f);
            float boardZ = frontZ - SignDepth * 0.5f;

            BuildingKit.Box(root, "SignBoard", new Vector3(0f, centerY, boardZ),
                new Vector3(boardWidth, boardHeight, SignDepth), materials.accent, false);

            GameObject textObject = new GameObject("SignText");
            textObject.transform.SetParent(root, false);
            textObject.transform.localPosition = new Vector3(0f, centerY, frontZ - SignDepth - 0.01f);

            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.text = signText;
            text.color = signTextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 1f;
            text.fontSizeMax = 6f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(boardWidth - 0.3f, boardHeight - 0.15f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
