using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CityGame.World.Details
{
    /// <summary>
    /// Facade and roof details for one canal house, built in the house's local space (front face at z = 0,
    /// street at -Z) under a "Details" child so they merge with the house:
    /// - Detail (Medium and High): downpipe with a short gutter, chimney, dormer on a side roof slope,
    ///   door step, door canopy, hanging sign.
    /// - DetailSmall (High only): window sills, flower boxes with flowers, shutters, street name plate.
    /// Every choice is hashed from the house position, so each machine builds the same details.
    /// </summary>
    public static class HouseDetails
    {
        public const string GroupName = "Details";

        private static readonly string[] FlowerColors = { "Flower_Red", "Flower_Yellow", "Flower_Purple", "Flower_White" };
        private static readonly string[] ShutterColors = { "Door_DarkGreen", "Boat_Blue", "Awning_Red" };
        private static readonly string[] SignColors = { "Awning_Cream", "Awning_Red", "Awning_Blue", "Awning_Green" };

        private static readonly string[] StreetNames =
        {
            "Lindengracht", "Bakkerskade", "Molenstraat", "Kerksloot", "Zoutkade", "Rozenpad", "Visserskade",
            "Wevershof", "Ankerkade", "Torenstraat", "Kaasmarkt", "Schippersgracht", "Lijnbaan", "Pottenkade"
        };

        private static readonly List<WallOpening> windows = new List<WallOpening>();

        /// <summary>Builds the details of one house. Returns the number of objects made.</summary>
        public static int Build(CanalHouse house, CityPalette p)
        {
            Transform t = house.transform;
            BuildingKit.RemoveChild(t, GroupName);
            Transform d = PropKit.Group(t, GroupName);
            Vector3 key = t.position;
            int before = d.childCount;

            house.FrontWindows(windows);
            Material stone = p.Get("Stone_Light");
            Material wall = house.Materials.wall != null ? house.Materials.wall : p.Get("Stone_Light");
            Material roof = house.Materials.roof != null ? house.Materials.roof : p.Get("Roof_Anthracite");
            Material iron = p.Get("Iron_Dark");

            Sills(d, stone);
            if (DetailKit.Hash(key, 1) < 0.35f)
            {
                FlowerBoxes(d, house, key, p);
            }
            if (DetailKit.Hash(key, 2) < 0.3f)
            {
                Shutters(d, house, p.Get(ShutterColors[(int)(DetailKit.Hash(key, 3) * ShutterColors.Length) % ShutterColors.Length]));
            }
            Downpipe(d, house, key, iron);
            Chimney(d, house, key, wall);
            if (house.Gable != GableType.Flat && house.Width >= 5.5f && DetailKit.Hash(key, 4) < 0.5f)
            {
                Dormer(d, house, key, wall, roof, p.Get("Glass_Dark"), p.Get("Trim_White"));
            }
            DoorStep(d, house, stone);
            if (DetailKit.Hash(key, 5) < 0.25f)
            {
                Canopy(d, house, p.Get("Copper_Green"), iron);
            }
            if (DetailKit.Hash(key, 6) < 0.12f)
            {
                HangingSign(d, house, key, iron, p.Get(SignColors[(int)(DetailKit.Hash(key, 7) * SignColors.Length) % SignColors.Length]));
            }
            else if (DetailKit.Hash(key, 8) < 0.15f)
            {
                Awning(d, p.Get(SignColors[(int)(DetailKit.Hash(key, 9) * SignColors.Length) % SignColors.Length]), iron);
            }
            return d.childCount - before;
        }

        /// <summary>Small sloped fabric awning over the ground-floor window(s).</summary>
        private static void Awning(Transform d, Material fabric, Material iron)
        {
            for (int i = 0; i < windows.Count; i++)
            {
                WallOpening w = windows[i];
                if (w.vMin > 1f)
                {
                    continue;
                }
                float cx = (w.uMin + w.uMax) * 0.5f;
                float width = w.uMax - w.uMin + 0.3f;
                float y = w.vMax + 0.12f;
                DetailKit.Box(d, "Awning", new Vector3(cx, y - 0.25f, -0.45f), new Vector3(width, 0.04f, 0.95f),
                    Quaternion.Euler(-28f, 0f, 0f), fabric, CityLayers.Detail, true);
                DetailKit.Box(d, "AwningValance", new Vector3(cx, y - 0.6f, -0.88f), new Vector3(width, 0.2f, 0.03f), fabric, CityLayers.Detail);
                DetailKit.Box(d, "AwningRail", new Vector3(cx, y + 0.02f, -0.04f), new Vector3(width, 0.06f, 0.08f), iron, CityLayers.Detail);
            }
        }

        private static void Sills(Transform d, Material stone)
        {
            for (int i = 0; i < windows.Count; i++)
            {
                WallOpening w = windows[i];
                DetailKit.Box(d, "Sill", new Vector3((w.uMin + w.uMax) * 0.5f, w.vMin - 0.03f, -0.07f),
                    new Vector3(w.uMax - w.uMin + 0.14f, 0.06f, 0.14f), stone, CityLayers.DetailSmall);
            }
        }

        /// <summary>Flower boxes under the first-floor windows.</summary>
        private static void FlowerBoxes(Transform d, CanalHouse house, Vector3 key, CityPalette p)
        {
            Material box = p.Get("Door_DarkGreen");
            float firstFloorSill = house.FloorHeight + 0.8f;
            for (int i = 0; i < windows.Count; i++)
            {
                WallOpening w = windows[i];
                if (Mathf.Abs(w.vMin - firstFloorSill) > 0.05f)
                {
                    continue;
                }
                float cx = (w.uMin + w.uMax) * 0.5f;
                float width = (w.uMax - w.uMin) * 0.9f;
                DetailKit.Box(d, "FlowerBox", new Vector3(cx, w.vMin + 0.03f, -0.2f), new Vector3(width, 0.18f, 0.2f), box, CityLayers.DetailSmall);
                Material flowers = p.Get(FlowerColors[(int)(DetailKit.Hash(key, 10 + i) * FlowerColors.Length) % FlowerColors.Length]);
                DetailKit.Sphere(d, "Flowers", new Vector3(cx, w.vMin + 0.17f, -0.2f), new Vector3(width * 0.95f, 0.18f, 0.2f), flowers, CityLayers.DetailSmall);
            }
        }

        /// <summary>A pair of shutters beside every upper-floor window.</summary>
        private static void Shutters(Transform d, CanalHouse house, Material paint)
        {
            for (int i = 0; i < windows.Count; i++)
            {
                WallOpening w = windows[i];
                if (w.vMin < house.FloorHeight)
                {
                    continue;
                }
                float panel = (w.uMax - w.uMin) * 0.5f;
                float height = w.vMax - w.vMin;
                float cy = (w.vMin + w.vMax) * 0.5f;
                if (w.uMin - panel < -house.Width * 0.5f + 0.05f || w.uMax + panel > house.Width * 0.5f - 0.05f)
                {
                    continue;
                }
                DetailKit.Box(d, "Shutter", new Vector3(w.uMin - panel * 0.5f - 0.02f, cy, -0.03f), new Vector3(panel, height, 0.04f), paint, CityLayers.DetailSmall);
                DetailKit.Box(d, "Shutter", new Vector3(w.uMax + panel * 0.5f + 0.02f, cy, -0.03f), new Vector3(panel, height, 0.04f), paint, CityLayers.DetailSmall);
            }
        }

        /// <summary>Downpipe on one front corner from the eaves to the pavement, with a short gutter piece.</summary>
        private static void Downpipe(Transform d, CanalHouse house, Vector3 key, Material iron)
        {
            float side = DetailKit.Hash(key, 20) < 0.5f ? -1f : 1f;
            float x = side * (house.Width * 0.5f - 0.1f);
            float top = house.EaveHeight;
            DetailKit.Box(d, "Downpipe", new Vector3(x, top * 0.5f, -0.07f), new Vector3(0.08f, top, 0.08f), iron, CityLayers.Detail);
            DetailKit.Box(d, "Gutter", new Vector3(x - side * 0.3f, top - 0.06f, -0.09f), new Vector3(0.7f, 0.12f, 0.14f), iron, CityLayers.Detail);
            DetailKit.Box(d, "PipeShoe", new Vector3(x, 0.08f, -0.12f), new Vector3(0.1f, 0.12f, 0.16f), iron, CityLayers.Detail);
        }

        private static void Chimney(Transform d, CanalHouse house, Vector3 key, Material wall)
        {
            float half = house.Width * 0.5f;
            float z = house.Depth * (0.55f + 0.25f * DetailKit.Hash(key, 21));
            float x = (DetailKit.Hash(key, 22) < 0.5f ? -1f : 1f) * half * 0.35f;
            float roofY = house.EaveHeight + house.RidgeHeight * (1f - Mathf.Abs(x) / half);
            float topY = house.Gable == GableType.Flat ? house.EaveHeight + 1.3f : house.EaveHeight + house.RidgeHeight + 0.7f;
            float bottom = roofY - 0.4f;
            DetailKit.Box(d, "Chimney", new Vector3(x, (bottom + topY) * 0.5f, z), new Vector3(0.55f, topY - bottom, 0.7f), wall, CityLayers.Detail, true);
            DetailKit.Box(d, "ChimneyCap", new Vector3(x, topY + 0.05f, z), new Vector3(0.7f, 0.1f, 0.85f), wall, CityLayers.Detail, true);
        }

        /// <summary>Box dormer on one side slope of the pitched roof, with a window facing sideways.</summary>
        private static void Dormer(Transform d, CanalHouse house, Vector3 key, Material wall, Material roof, Material glass, Material trim)
        {
            float half = house.Width * 0.5f;
            float side = DetailKit.Hash(key, 23) < 0.5f ? -1f : 1f;
            float outer = half * 0.62f;
            float inner = half * 0.12f;
            float baseY = house.EaveHeight + house.RidgeHeight * (1f - outer / half);
            float top = Mathf.Min(baseY + 1.3f, house.EaveHeight + house.RidgeHeight - 0.25f);
            float z = house.Depth * 0.45f;
            const float length = 1.6f;
            float cx = side * (outer + inner) * 0.5f;
            DetailKit.Box(d, "Dormer", new Vector3(cx, (baseY - 0.1f + top) * 0.5f, z), new Vector3(outer - inner, top - baseY + 0.1f, length), wall, CityLayers.Detail, true);
            DetailKit.Box(d, "DormerRoof", new Vector3(cx, top + 0.05f, z), new Vector3(outer - inner + 0.15f, 0.1f, length + 0.2f), roof, CityLayers.Detail, true);
            float windowHeight = Mathf.Max(0.4f, top - baseY - 0.45f);
            DetailKit.Box(d, "DormerWindow", new Vector3(side * (outer + 0.01f), baseY + 0.2f + windowHeight * 0.5f, z),
                new Vector3(0.04f, windowHeight, length * 0.6f), glass, CityLayers.Detail);
            DetailKit.Box(d, "DormerFrame", new Vector3(side * (outer + 0.02f), baseY + 0.15f, z), new Vector3(0.05f, 0.08f, length * 0.7f), trim, CityLayers.Detail);
        }

        private static void DoorStep(Transform d, CanalHouse house, Material stone)
        {
            DetailKit.Box(d, "DoorStep", new Vector3(house.DoorX, 0.08f, -0.22f), new Vector3(1.5f, 0.16f, 0.44f), stone, CityLayers.Detail);
        }

        private static void Canopy(Transform d, CanalHouse house, Material copper, Material iron)
        {
            const float top = 2.85f;
            DetailKit.Box(d, "Canopy", new Vector3(house.DoorX, top, -0.35f), new Vector3(1.6f, 0.06f, 0.75f),
                Quaternion.Euler(-14f, 0f, 0f), copper, CityLayers.Detail, true);
            DetailKit.Bar(d, "CanopyRod", new Vector3(house.DoorX - 0.7f, top - 0.45f, -0.01f), new Vector3(house.DoorX - 0.7f, top - 0.08f, -0.68f), 0.025f, iron, CityLayers.Detail);
            DetailKit.Bar(d, "CanopyRod", new Vector3(house.DoorX + 0.7f, top - 0.45f, -0.01f), new Vector3(house.DoorX + 0.7f, top - 0.08f, -0.68f), 0.025f, iron, CityLayers.Detail);
        }

        /// <summary>Old-fashioned sign hanging from an iron bracket next to the door.</summary>
        private static void HangingSign(Transform d, CanalHouse house, Vector3 key, Material iron, Material board)
        {
            float side = house.DoorX < 0f ? 1f : -1f;
            float x = house.DoorX + side * 1.0f;
            DetailKit.Box(d, "SignBracket", new Vector3(x, 3.0f, -0.45f), new Vector3(0.05f, 0.05f, 0.9f), iron, CityLayers.Detail);
            DetailKit.Box(d, "SignBoard", new Vector3(x, 2.65f, -0.6f), new Vector3(0.05f, 0.5f, 0.6f), board, CityLayers.Detail);
        }

        /// <summary>Blue street name plates on the outer corners of a row of houses (plate High only, text a label).</summary>
        public static int StreetPlates(IList<CanalHouse> row, string rowKey, CityPalette p)
        {
            if (row.Count == 0)
            {
                return 0;
            }
            Vector3 along = row[0].transform.right;
            CanalHouse first = row[0];
            CanalHouse last = row[0];
            for (int i = 1; i < row.Count; i++)
            {
                float d = Vector3.Dot(row[i].transform.position, along);
                if (d < Vector3.Dot(first.transform.position, along))
                {
                    first = row[i];
                }
                if (d > Vector3.Dot(last.transform.position, along))
                {
                    last = row[i];
                }
            }
            int hash = 0;
            for (int i = 0; i < rowKey.Length; i++)
            {
                hash = hash * 31 + rowKey[i];
            }
            string street = StreetNames[Mathf.Abs(hash) % StreetNames.Length];
            Plate(first, -1f, street, p);
            if (last != first)
            {
                Plate(last, 1f, street, p);
            }
            return last != first ? 2 : 1;
        }

        private static void Plate(CanalHouse house, float side, string street, CityPalette p)
        {
            Transform d = house.transform.Find(GroupName);
            if (d == null)
            {
                d = PropKit.Group(house.transform, GroupName);
            }
            float x = side * (house.Width * 0.5f - 0.5f);
            const float y = 3.1f;
            DetailKit.Box(d, "StreetPlate", new Vector3(x, y, -0.03f), new Vector3(0.78f, 0.24f, 0.03f), p.Get("Sign_Blue"), CityLayers.DetailSmall);
            DetailKit.Box(d, "StreetPlateRim", new Vector3(x, y, -0.02f), new Vector3(0.82f, 0.28f, 0.02f), p.Get("Trim_White"), CityLayers.DetailSmall);

            GameObject textObject = new GameObject("StreetName");
            textObject.layer = CityLayers.Labels;
            textObject.transform.SetParent(d, false);
            textObject.transform.localPosition = new Vector3(x, y, -0.05f);
            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.text = street;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.3f;
            text.fontSizeMax = 1.2f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(0.7f, 0.18f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
