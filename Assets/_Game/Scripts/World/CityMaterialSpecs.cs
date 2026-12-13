using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    public enum MaterialKind
    {
        Lit,
        Cheap,
        Emissive,
        Glow,
        ShopGlass
    }

    public struct MaterialSpec
    {
        public string name;
        public Color color;
        public float smoothness;
        public MaterialKind kind;

        public MaterialSpec(string name, Color color, float smoothness, MaterialKind kind = MaterialKind.Lit)
        {
            this.name = name;
            this.color = color;
            this.smoothness = smoothness;
            this.kind = kind;
        }
    }

    /// <summary>
    /// Every material the runtime-generated scenery uses, with the exact colours of the existing editor
    /// generators (same asset names, so old and new scenery share one material per surface).
    /// </summary>
    public static class CityMaterialSpecs
    {
        /// <summary>Brick colours of the new canal houses: reds, browns, a yellow, a white and a dark grey-green (8, to keep merged draw calls low).</summary>
        public static readonly Color[] HouseBricks =
        {
            new Color(0.55f, 0.25f, 0.18f), new Color(0.42f, 0.20f, 0.15f), new Color(0.60f, 0.33f, 0.22f),
            new Color(0.35f, 0.17f, 0.13f), new Color(0.50f, 0.28f, 0.20f), new Color(0.66f, 0.52f, 0.36f),
            new Color(0.80f, 0.78f, 0.72f), new Color(0.38f, 0.40f, 0.36f)
        };

        /// <summary>Facade colours of the shop shells (brick and painted plaster).</summary>
        public static readonly Color[] ShopFacades =
        {
            new Color(0.52f, 0.24f, 0.17f), new Color(0.82f, 0.80f, 0.74f), new Color(0.40f, 0.22f, 0.17f),
            new Color(0.70f, 0.66f, 0.56f), new Color(0.56f, 0.30f, 0.21f)
        };

        public static readonly Color TownHallStone = new Color(0.80f, 0.76f, 0.66f);
        public static readonly Color TownHallSign = new Color(0.20f, 0.22f, 0.25f);
        public static readonly Color ShopSign = new Color(0.16f, 0.17f, 0.19f);
        public static readonly Color DefaultAccent = new Color(0.2f, 0.2f, 0.22f);

        /// <summary>Asset name of a per-colour material, e.g. "Brick_8C4030" (same scheme as CityMaterials).</summary>
        public static string ColorName(string prefix, Color color)
        {
            return prefix + "_" + ColorUtility.ToHtmlStringRGB(color);
        }

        public static List<MaterialSpec> All()
        {
            List<MaterialSpec> list = new List<MaterialSpec>
            {
                // Shared with City/Build Base, Buildings and Furniture (identical values).
                new MaterialSpec("Ground_GreyGreen", new Color(0.33f, 0.38f, 0.30f), 0.05f),
                new MaterialSpec("Asphalt", new Color(0.30f, 0.30f, 0.31f), 0.15f),
                new MaterialSpec("BikeLane_Red", new Color(0.55f, 0.19f, 0.16f), 0.15f),
                new MaterialSpec("Sidewalk_LightGrey", new Color(0.68f, 0.67f, 0.64f), 0.1f),
                new MaterialSpec("Stone_Quay", new Color(0.45f, 0.43f, 0.40f), 0.1f),
                new MaterialSpec("CanalBed", new Color(0.14f, 0.15f, 0.13f), 0f),
                new MaterialSpec("Water_Canal", new Color(0.06f, 0.16f, 0.16f), 0f, MaterialKind.Cheap),
                new MaterialSpec("Railing_Metal", new Color(0.12f, 0.15f, 0.13f), 0.4f),
                new MaterialSpec("Trim_White", new Color(0.9f, 0.9f, 0.88f), 0.2f),
                new MaterialSpec("Glass_Dark", new Color(0.06f, 0.08f, 0.09f), 0.85f),
                new MaterialSpec("Door_DarkGreen", new Color(0.09f, 0.19f, 0.14f), 0.35f),
                new MaterialSpec("Roof_Anthracite", new Color(0.17f, 0.17f, 0.19f), 0.2f),
                new MaterialSpec("Slab_Concrete", new Color(0.5f, 0.5f, 0.48f), 0.1f),
                new MaterialSpec("Stone_Light", new Color(0.78f, 0.76f, 0.71f), 0.15f),
                new MaterialSpec("Metal_Grey", new Color(0.25f, 0.26f, 0.27f), 0.45f),
                new MaterialSpec("Lamp_Emissive", new Color(0.85f, 0.82f, 0.7f), 0.5f, MaterialKind.Emissive),
                new MaterialSpec("Lamp_Glow", Color.black, 0f, MaterialKind.Glow),
                new MaterialSpec("Wood_Bench", new Color(0.45f, 0.30f, 0.18f), 0.2f),
                new MaterialSpec("Tree_Bark", new Color(0.28f, 0.20f, 0.14f), 0.05f),
                new MaterialSpec("Tree_LeavesDark", new Color(0.20f, 0.33f, 0.15f), 0.05f),
                new MaterialSpec("Tree_LeavesLight", new Color(0.27f, 0.40f, 0.19f), 0.05f),
                new MaterialSpec("Bollard_RedBrown", new Color(0.33f, 0.13f, 0.10f), 0.3f),
                new MaterialSpec("Glass_Shop_Low", Color.white, 0f, MaterialKind.ShopGlass),

                // New surfaces of the expansion.
                new MaterialSpec("Cobble_Square", new Color(0.50f, 0.48f, 0.45f), 0.1f),
                new MaterialSpec("Paving_Park", new Color(0.62f, 0.58f, 0.50f), 0.05f),
                new MaterialSpec("Hedge_Green", new Color(0.17f, 0.29f, 0.13f), 0.05f),
                new MaterialSpec("Backdrop_Far", new Color(0.50f, 0.53f, 0.58f), 0f, MaterialKind.Cheap),
                new MaterialSpec("Backdrop_FarDark", new Color(0.43f, 0.46f, 0.51f), 0f, MaterialKind.Cheap),
                new MaterialSpec("Boat_Green", new Color(0.10f, 0.25f, 0.18f), 0.3f),
                new MaterialSpec("Boat_Blue", new Color(0.12f, 0.20f, 0.35f), 0.3f),
                new MaterialSpec("Boat_Wood", new Color(0.45f, 0.30f, 0.18f), 0.25f),
                new MaterialSpec("Soil_Dark", new Color(0.24f, 0.17f, 0.11f), 0f),
                new MaterialSpec("Road_Paint", new Color(0.86f, 0.86f, 0.82f), 0.1f),
                new MaterialSpec("Kerb_Grey", new Color(0.62f, 0.62f, 0.60f), 0.1f),
                new MaterialSpec("Bin_Green", new Color(0.16f, 0.30f, 0.20f), 0.3f),
                new MaterialSpec("Sign_Blue", new Color(0.10f, 0.24f, 0.55f), 0.4f),
                new MaterialSpec("Iron_Dark", new Color(0.12f, 0.12f, 0.13f), 0.35f),
                new MaterialSpec("Concrete_Planter", new Color(0.58f, 0.58f, 0.56f), 0.05f),
                new MaterialSpec("Bike_Black", new Color(0.08f, 0.08f, 0.09f), 0.4f),
                new MaterialSpec("Flower_Red", new Color(0.75f, 0.10f, 0.12f), 0.1f),
                new MaterialSpec("Flower_Yellow", new Color(0.92f, 0.78f, 0.12f), 0.1f),
                new MaterialSpec("Flower_Purple", new Color(0.45f, 0.20f, 0.60f), 0.1f),
                new MaterialSpec("Flower_White", new Color(0.92f, 0.92f, 0.88f), 0.1f),
                new MaterialSpec("ShellLight", new Color(0.95f, 0.94f, 0.88f), 0.3f, MaterialKind.Emissive),
                new MaterialSpec("Awning_Red", new Color(0.62f, 0.12f, 0.12f), 0.1f),
                new MaterialSpec("Awning_Green", new Color(0.12f, 0.36f, 0.22f), 0.1f),
                new MaterialSpec("Awning_Blue", new Color(0.14f, 0.24f, 0.45f), 0.1f),
                new MaterialSpec("Awning_Cream", new Color(0.90f, 0.86f, 0.74f), 0.1f),
                new MaterialSpec("Clock_Face", new Color(0.95f, 0.94f, 0.90f), 0.4f),
                new MaterialSpec("Clock_Gold", new Color(0.78f, 0.62f, 0.25f), 0.6f),
                new MaterialSpec("Copper_Green", new Color(0.30f, 0.52f, 0.45f), 0.3f),
            };

            for (int i = 0; i < HouseBricks.Length; i++)
            {
                list.Add(new MaterialSpec(ColorName("Brick", HouseBricks[i]), HouseBricks[i], 0.05f));
            }
            for (int i = 0; i < ShopFacades.Length; i++)
            {
                list.Add(new MaterialSpec(ColorName("Facade", ShopFacades[i]), ShopFacades[i], 0.05f));
            }
            list.Add(new MaterialSpec(ColorName("Facade", TownHallStone), TownHallStone, 0.05f));
            list.Add(new MaterialSpec(ColorName("Accent", TownHallSign), TownHallSign, 0.3f));
            list.Add(new MaterialSpec(ColorName("Accent", ShopSign), ShopSign, 0.3f));
            list.Add(new MaterialSpec(ColorName("Accent", DefaultAccent), DefaultAccent, 0.3f));
            return list;
        }
    }
}
