using CityGame.Boats;
using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>A rack where a bike can stand: everybody's own, and rental bikes.</summary>
    public struct BikeRack
    {
        public string name;
        public Vector3 at;

        /// <summary>Where the front wheels point.</summary>
        public float yaw;

        /// <summary>Rental bikes that live here.</summary>
        public int rentals;

        public Vector3 Slot(int i)
        {
            return at + Quaternion.Euler(0f, yaw, 0f) * new Vector3((i - (BikePlaces.Slots - 1) * 0.5f) * BikePlaces.SlotWidth, 0f, 0f);
        }
    }

    /// <summary>A shed: bikes in it are not in the world and cannot be stolen.</summary>
    public struct BikeShed
    {
        public string name;
        public Vector3 at;

        /// <summary>Which way the doors look.</summary>
        public float yaw;

        public Vector3 Front(float metres, float side = 0f)
        {
            return at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, 0f, 2f + metres);
        }
    }

    /// <summary>The bike shop, racks and sheds, and what can be aimed at there. The spots were checked against everything solid in the city.</summary>
    public static class BikePlaces
    {
        public const int Slots = 6;
        public const float SlotWidth = 0.7f;
        public const float DeskReach = 5f;

        /// <summary>The middle of the hut; the counter looks north over the market square.</summary>
        public static readonly Vector3 Shop = new Vector3(600f, 0.15f, -139f);
        public static readonly Vector3 ShopDesk = new Vector3(600f, 0.15f, -135.4f);

        public static readonly BikeRack[] Racks =
        {
            new BikeRack { name = "Town hall square", at = new Vector3(-22f, 0.15f, 71f), rentals = 3 }, new BikeRack { name = "Noordergracht", at = new Vector3(28f, 0.15f, 20f), rentals = 2 },
            new BikeRack { name = "Parkweg", at = new Vector3(26f, 0.15f, -71f), rentals = 2 }, new BikeRack { name = "Lindenkade", at = new Vector3(232f, 0.15f, 20f), rentals = 2 },
            new BikeRack { name = "Tulpenstraat", at = new Vector3(398.2f, 0.15f, 48f), yaw = 90f, rentals = 2 }, new BikeRack { name = "Marktstraat", at = new Vector3(480f, 0.15f, -112f), rentals = 2 },
            new BikeRack { name = "Market square", at = new Vector3(606f, 0.15f, -142f), rentals = 3 }, new BikeRack { name = "Police station", at = new Vector3(714.3f, 0f, -62f), yaw = 270f, rentals = 2 },
            new BikeRack { name = "Harbour", at = new Vector3(800f, 0.15f, 95f), rentals = 3 }, new BikeRack { name = "Marina", at = new Vector3(665f, 0.03f, 127f), rentals = 2 },
            new BikeRack { name = "Racetrack", at = new Vector3(740f, 0.03f, -412f), rentals = 2 }
        };

        public static readonly BikeShed[] Sheds =
        {
            new BikeShed { name = "Town hall square", at = new Vector3(-26f, 0.15f, 66.1f) }, new BikeShed { name = "Zonnekade", at = new Vector3(531f, 0f, 37f), yaw = 270f },
            new BikeShed { name = "Harbour", at = new Vector3(805.5f, 0.15f, 97f), yaw = 180f }, new BikeShed { name = "Parkweg", at = new Vector3(120f, 0f, -86f), yaw = 180f }
        };

        private static GameObject uses;
        private static Mesh rackMesh;

        // ---------------------------------------------------------------- the solid things

        public static void Build(Transform parent, CityPalette p)
        {
            Material wood = p.Get("Wood_Bench");
            Material dark = p.Get("Boat_Wood");
            Transform shop = At(parent, "BikeShop", Shop, 0f);
            PropKit.Block(shop, "Floor_Wood", -3f, 3f, -0.1f, 0.04f, -2.4f, 2.4f, dark);
            PropKit.Block(shop, "Back_Wood", -3f, 3f, 0f, 2.7f, -2.4f, -2.28f, wood);
            PropKit.Block(shop, "Side_Wood", -3f, -2.88f, 0f, 2.7f, -2.4f, 2.4f, wood);
            PropKit.Block(shop, "Side_Wood", 2.88f, 3f, 0f, 2.7f, -2.4f, 2.4f, wood);
            PropKit.Block(shop, "Counter_Wood", -1.4f, 2.88f, 0f, 1.05f, 1.95f, 2.4f, dark);
            PropKit.Block(shop, "Roof_Wood", -3.3f, 3.3f, 2.7f, 2.85f, -2.7f, 3.3f, dark);
            PropKit.Block(shop, "Board_Wood", -1.8f, 1.8f, 2.2f, 2.7f, 3.26f, 3.32f, dark, false);
            for (int i = 0; i < Sheds.Length; i++)
            {
                Transform shed = At(parent, "BikeShed", Sheds[i].at, Sheds[i].yaw);
                PropKit.Block(shed, "Walls_Wood", -1.9f, 1.9f, 0f, 2.3f, -1.9f, 1.75f, wood);
                PropKit.Block(shed, "Door_Wood", -1.3f, -0.03f, 0.05f, 2.05f, 1.75f, 1.82f, dark);
                PropKit.Block(shed, "Door_Wood", 0.03f, 1.3f, 0.05f, 2.05f, 1.75f, 1.82f, dark);
                PropKit.Block(shed, "Roof_Wood", -2.05f, 2.05f, 2.3f, 2.44f, -2.05f, 2.15f, dark);
            }
        }

        /// <summary>The hoops and the sign of every rack: one mesh, shared.</summary>
        private static Mesh RackMesh
        {
            get
            {
                if (rackMesh == null)
                {
                    Color32 metal = new Color32(120, 126, 130, 0);
                    CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
                    m.Place(Vector3.zero, 0f);
                    for (int s = 0; s < Slots; s++)
                    {
                        float x = (s - (Slots - 1) * 0.5f + 0.5f) * SlotWidth;
                        m.Box(new Vector3(x - 0.02f, 0f, 0.1f), new Vector3(x + 0.02f, 0.62f, 0.14f), metal);
                        m.Box(new Vector3(x - 0.02f, 0f, 0.66f), new Vector3(x + 0.02f, 0.62f, 0.7f), metal);
                        m.Box(new Vector3(x - 0.02f, 0.6f, 0.1f), new Vector3(x + 0.02f, 0.64f, 0.7f), metal);
                    }
                    float end = -(Slots * 0.5f + 0.4f) * SlotWidth;
                    m.Box(new Vector3(end - 0.03f, 0f, 0.4f), new Vector3(end + 0.03f, 2.1f, 0.46f), metal);
                    m.Box(new Vector3(end - 0.04f, 1.6f, 0.13f), new Vector3(end + 0.04f, 2.1f, 0.73f), BikePaints.RentalColour);
                    // A small white bike sign: two wheels and a bar.
                    for (int k = -1; k <= 1; k += 2)
                    {
                        m.Box(new Vector3(end - 0.05f, 1.72f, 0.43f + k * 0.14f - 0.07f), new Vector3(end + 0.05f, 1.86f, 0.43f + k * 0.14f + 0.07f), new Color32(236, 236, 230, 0));
                    }
                    m.Box(new Vector3(end - 0.05f, 1.86f, 0.3f), new Vector3(end + 0.05f, 1.92f, 0.56f), new Color32(236, 236, 230, 0));
                    rackMesh = m.ToMesh("BikeRack");
                }
                return rackMesh;
            }
        }

        private static Transform At(Transform parent, string name, Vector3 at, float yaw)
        {
            Transform t = PropKit.Group(parent, name);
            t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        // ---------------------------------------------------------------- what a player can aim at

        public static void MakeUses()
        {
            if (uses != null)
            {
                return;
            }
            uses = new GameObject("BikePlaces");
            Use("bikeshop", "E: Buy or sell a bike", Shop + new Vector3(0.7f, 1.05f, 2.2f), new Vector3(4.4f, 1.6f, 0.9f), 0f);
            WorldSign.Make(uses.transform, "Bike shop", Shop + new Vector3(0f, 2.45f, 3.34f), 0f, 0.36f);
            for (int i = 0; i < Sheds.Length; i++)
            {
                Use("bikeshed:" + i, "E: Bike shed", Sheds[i].Front(-0.2f) + Vector3.up * 1.1f, new Vector3(2.8f, 2.1f, 0.5f), Sheds[i].yaw);
                WorldSign.Make(uses.transform, "Bike shed", Sheds[i].Front(-0.13f) + Vector3.up * 2.17f, Sheds[i].yaw, 0.2f);
            }
            for (int i = 0; i < Racks.Length; i++)
            {
                GameObject rack = IslandWorld.MeshObject(uses.transform, "BikeRack", RackMesh, IslandWorld.Material, false);
                rack.transform.SetPositionAndRotation(Racks[i].at, Quaternion.Euler(0f, Racks[i].yaw, 0f));
                rack.layer = CityLayers.Props;
            }
            for (int i = 0; i < 4; i++)
            {
                GameObject show = IslandWorld.MeshObject(uses.transform, "ShowBike", BikeMesh.Of(BikeSpec.All[i], i + 1), IslandWorld.Material, false);
                show.transform.SetPositionAndRotation(Shop + new Vector3(-2.2f + i * 1.3f, 0.04f, -1.1f), Quaternion.Euler(0f, 25f, 0f));
                show.layer = CityLayers.Props;
            }
        }

        private static void Use(string key, string prompt, Vector3 at, Vector3 size, float yaw)
        {
            GameObject go = new GameObject(key);
            go.transform.SetParent(uses.transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            go.AddComponent<PageUse>().Set(key, prompt);
        }

        public static void ClearUses()
        {
            if (uses != null)
            {
                Object.Destroy(uses);
                uses = null;
            }
        }
    }
}
