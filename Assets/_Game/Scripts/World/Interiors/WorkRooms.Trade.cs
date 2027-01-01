using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The car dealer, the garage and the driving school. The cars themselves are drawn by the car code (see ShowroomCars). Any thread.</summary>
    public static partial class WorkRooms
    {
        /// <summary>A car that stands in a room, in the space of the building.</summary>
        public struct ShownCar
        {
            public string building;
            public string model;
            public Vector3 at;
            public float yaw;
            public int paint;
        }

        private const float LiftHeight = 1.35f;

        public static readonly ShownCar[] ShownCars =
        {
            new ShownCar { building = CityPlaces.Dealer, model = "velcore_fulmine", at = new Vector3(-6.2f, 0.12f, -5.2f), yaw = 0f, paint = 12 },
            new ShownCar { building = CityPlaces.Dealer, model = "lindro_sedan", at = new Vector3(6.2f, 0.12f, -5.2f), yaw = 0f, paint = 10 },
            new ShownCar { building = CityPlaces.Dealer, model = "zeppa_uno", at = new Vector3(-7.6f, 0.12f, -13.2f), yaw = 90f, paint = 6 },
            new ShownCar { building = CityPlaces.Dealer, model = "corvane_eq", at = new Vector3(7.6f, 0.12f, -13.2f), yaw = -90f, paint = 15 },
            new ShownCar { building = CityPlaces.Garage, model = "lindro_familia", at = new Vector3(-6.4f, LiftHeight, -9.5f), yaw = 0f, paint = 9 },
            new ShownCar { building = CityPlaces.Garage, model = "orvik_e", at = new Vector3(6.4f, 0.12f, -9.5f), yaw = 0f, paint = 0 }
        };

        /// <summary>True when this is one of them and it was built.</summary>
        private static bool Trade(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            switch (b.name)
            {
                case CityPlaces.Dealer: Showroom(k, b, desks, half, back, top); return true;
                case CityPlaces.Garage: GarageHall(k, b, desks, half, back, top); return true;
                case CityPlaces.DrivingSchool: School(k, b, desks, half, back, top); return true;
                case CityPlaces.FurnitureStore: FurnitureHall(k, b, desks, half, back, top); return true;
                default: return false;
            }
        }

        private static void DeskAt(List<DeskSpec> desks, DeskKind kind, float x0, float x1, float z0, float z1)
        {
            desks.Add(new DeskSpec { kind = kind, min = new Vector3(x0, 0f, z0), max = new Vector3(x1, 1.06f, z1) });
        }

        /// <summary>The few real lights of a room hang low beside the cars, because only those shine on them; the walls have their light in the mesh.</summary>
        private static void LightCars(RoomKit k, IslandBuilding b)
        {
            for (int i = 0; i < ShownCars.Length; i++)
            {
                if (ShownCars[i].building == b.name)
                {
                    Vector3 c = ShownCars[i].at;
                    k.mesh.Lamp(new Vector3(c.x - Mathf.Sign(c.x) * 2.6f, c.y + 2.2f, c.z + 1.2f));
                }
            }
        }

        private static void Showroom(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look blue = new Look(38, 78, 118);
            Look podium = new Look(222, 224, 222, RoomSkin.Stone);
            Look cloth = new Look(66, 84, 106, RoomSkin.Fabric);
            Hull(k, b, half, back, top, new Look(204, 204, 198, RoomSkin.FloorTiles), new Look(236, 236, 230, RoomSkin.Plaster), 4, 3, 1.1f, 0, RoomKit.White, false);
            LightCars(k, b);
            for (int i = 0; i < ShownCars.Length; i++)
            {
                if (ShownCars[i].building != b.name)
                {
                    continue;
                }
                Vector3 c = ShownCars[i].at;
                bool across = Mathf.Abs(ShownCars[i].yaw) > 45f;
                float w = across ? 2.7f : 1.35f;
                float l = across ? 1.35f : 2.7f;
                k.Box(c.x - w, c.x + w, 0f, c.y, c.z - l, c.z + l, podium, false, Faces.Bottom);
                k.Block(c.x - w + 0.3f, c.x + w - 0.3f, 0f, 1.5f, c.z - l + 0.3f, c.z + l - 0.3f);
            }
            k.Counter(-2.4f, 2.4f, 0f, back + 2.6f, back + 3.4f, 1.06f, blue, RoomKit.White);
            DeskAt(desks, DeskKind.CarDealer, -2.4f, 2.4f, back + 2.6f, back + 3.4f);
            k.Computer(1.2f, 1.06f, back + 3.0f, 180f);
            k.Papers(-1.1f, 1.06f, back + 3.05f, 12f);
            k.OfficeChair(1.3f, 0f, back + 1.6f, 0f, cloth);
            k.Box(-3.2f, 3.2f, 2.3f, 3.3f, back, back + 0.06f, blue);
            m.Text("Autohuis", new Vector3(0f, 2.92f, back + 0.07f), 0f, new Vector2(3.4f, 0.5f), Light);
            m.Text("New cars and trade-in", new Vector3(0f, 2.5f, back + 0.07f), 0f, new Vector2(3.2f, 0.2f), Light);
            k.Sofa(-half + 0.02f, 0f, -9.4f, 90f, 1.8f, cloth, new Look(214, 150, 66, RoomSkin.Fabric));
            k.CoffeeTable(-half + 1.6f, 0f, -9.4f, 0.6f, 1.1f, RoomKit.Oak);
            k.Plant(-half + 0.6f, 0f, -0.9f, 1.4f);
            k.Plant(half - 0.6f, 0f, -0.9f, 1.4f);
            k.Plant(3.4f, 0f, back + 0.6f, 1.2f);
            k.PictureAt(half - 0.004f, 1.9f, -9.2f, 270f, 2.2f, 1.2f, new Look(60, 92, 120), new Look(222, 206, 170));
            k.Rug(0f, 0f, -1.1f, 2.4f, 1.2f, new Look(62, 66, 72), new Look(44, 48, 54));
        }

        private static void GarageHall(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look red = new Look(170, 54, 44, RoomSkin.Metal);
            Look yellow = new Look(228, 184, 52);
            k.Skirting = false;
            Hull(k, b, half, back, top, new Look(150, 152, 150, RoomSkin.Concrete), new Look(206, 210, 208, RoomSkin.Metal), 4, 3, 1.05f, 2, new Look(82, 104, 120, RoomSkin.Metal), false);
            LightCars(k, b);
            // Two bays: a car on a lift, and one on the floor that waits.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 6.4f;
                k.Box(x - 1.9f, x - 1.82f, 0.012f, 0.018f, -13f, -6f, yellow, false, Faces.Bottom);
                k.Box(x + 1.82f, x + 1.9f, 0.012f, 0.018f, -13f, -6f, yellow, false, Faces.Bottom);
                float ground = s < 0 ? LiftHeight : 0.12f;
                for (int e = -1; e <= 1; e += 2)
                {
                    k.Box(x + e * 1.42f - 0.14f, x + e * 1.42f + 0.14f, 0f, 2.7f, -9.7f, -9.3f, red, true, Faces.Bottom);
                    k.Box(x + e * 0.72f - 0.68f, x + e * 0.72f + 0.68f, ground - 0.1f, ground - 0.02f, -10.4f, -8.6f, RoomKit.Steel);
                }
                k.Block(x - 1f, x + 1f, 0f, s < 0 ? 2.8f : 1.6f, -11.7f, -7.3f);
            }
            k.Counter(-2.3f, 2.3f, 0f, back + 2.2f, back + 2.9f, 1.06f, new Look(66, 72, 78, RoomSkin.Metal), RoomKit.Oak);
            DeskAt(desks, DeskKind.Garage, -2.3f, 2.3f, back + 2.2f, back + 2.9f);
            k.Computer(1.3f, 1.06f, back + 2.55f, 180f);
            k.Papers(-1.0f, 1.06f, back + 2.55f, 9f);
            k.Mug(-0.3f, 1.06f, back + 2.6f, red);
            k.Box(-3f, 3f, 2.4f, 3.2f, back, back + 0.06f, new Look(44, 50, 56));
            m.Text("Garage", new Vector3(0f, 2.8f, back + 0.07f), 0f, new Vector2(2.6f, 0.5f), Light);
            // A bench with tools, cabinets and piles of tyres along the walls.
            k.Lockers(half, 0f, -4.4f, 270f, 5, red);
            k.Table(-half + 0.5f, 0f, -4.6f, 0.9f, 2.6f, 0.92f, RoomKit.Oak);
            for (int i = 0; i < 9; i++)
            {
                k.Box(-half, -half + 0.03f, 1.5f + i % 3 * 0.14f, 1.86f + i % 2 * 0.1f, -5.7f + i * 0.26f, -5.64f + i * 0.26f, i % 3 == 0 ? red : RoomKit.Steel);
            }
            for (int p = 0; p < 4; p++)
            {
                float x = p < 2 ? -half + 0.6f + p * 0.85f : half - 0.6f - (p - 2) * 0.85f;
                for (int i = 0; i < 4 - p % 2; i++)
                {
                    k.Round(x, i * 0.22f, back + 0.6f, 0.36f, 0.36f, 0.2f, new Look(38, 38, 42), 14);
                }
                k.Block(x - 0.34f, x + 0.34f, 0f, 0.88f, back + 0.26f, back + 0.94f);
            }
            k.PalletRack(half - 0.6f, 0f, -14.6f, 270f, 3.4f, 2, 31);
            k.Clock(4.2f, 2.6f, back + 0.004f, 0f);
        }

        private static void School(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look blue = new Look(40, 92, 150);
            Look cloth = new Look(60, 98, 140, RoomSkin.Fabric);
            Hull(k, b, half, back, top, new Look(186, 146, 100, RoomSkin.Planks), new Look(236, 234, 222, RoomSkin.Plaster), 3, 3, 0.8f, 0, RoomKit.White);
            OfficeWindows(k, b, half);
            k.Counter(-6.6f, -3.0f, 0f, -6.2f, -5.5f, 1.06f, blue, RoomKit.Oak);
            DeskAt(desks, DeskKind.DrivingSchool, -6.6f, -3.0f, -6.2f, -5.5f);
            k.Computer(-3.9f, 1.06f, -5.85f, 180f);
            k.Papers(-5.6f, 1.06f, -5.85f, 8f);
            k.OfficeChair(-4.0f, 0f, -7.1f, 0f, cloth);
            m.Text("Rijschool  -  Driving school", new Vector3(-4.8f, 0.6f, -5.46f), 0f, new Vector2(2.9f, 0.24f), Light);
            k.Filing(-6.4f, 0f, back, 0f, RoomKit.Steel);
            k.PinBoard(-half, 1.2f, -8.6f, 90f, 1.6f, 1.0f, 23);
            // The classroom: a board with road signs and rows of tables.
            k.Box(1.0f, 6.4f, 0.95f, 2.55f, back, back + 0.05f, RoomKit.DarkWood);
            k.Box(1.08f, 6.32f, 1.03f, 2.47f, back + 0.05f, back + 0.055f, new Look(246, 246, 240));
            Sign(k, 1.9f, 1.75f, back + 0.06f, new Look(204, 44, 40), "50");
            Sign(k, 3.1f, 1.75f, back + 0.06f, new Look(204, 44, 40), "30");
            k.Box(3.95f, 4.75f, 1.35f, 2.15f, back + 0.056f, back + 0.066f, blue);
            m.Text("P", new Vector3(4.35f, 1.75f, back + 0.07f), 0f, new Vector2(0.5f, 0.55f), Light);
            k.Box(5.2f, 6.0f, 1.35f, 2.15f, back + 0.056f, back + 0.066f, new Look(228, 184, 52));
            m.Text("STOP", new Vector3(5.6f, 1.75f, back + 0.07f), 0f, new Vector2(0.66f, 0.26f), Ink);
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 2; column++)
                {
                    float x = 2.5f + column * 2.6f;
                    float z = back + 2.4f + row * 1.9f;
                    k.Table(x, 0f, z, 1.5f, 0.6f, 0.74f, RoomKit.Oak);
                    k.ChairAt(x, 0f, z + 0.65f, 180f, cloth);
                    k.Papers(x + 0.2f, 0.74f, z, row * 5f);
                }
            }
            k.Plant(half - 0.5f, 0f, -0.8f, 1.2f);
            k.Bench(-half + 0.02f, 0f, -2.6f, 90f, 1.8f, RoomKit.Oak);
            k.Clock(-0.4f, 2.4f, back + 0.004f, 0f);
        }

        /// <summary>A round sign on the board.</summary>
        private static void Sign(RoomKit k, float x, float y, float z, Look edge, string text)
        {
            for (int i = 0; i < 2; i++)
            {
                float r = i == 0 ? 0.42f : 0.33f;
                Look look = i == 0 ? edge : new Look(250, 250, 246);
                float front = z + i * 0.004f;
                // Three boxes make a shape that is round enough on a school board.
                k.Box(x - r, x + r, y - r * 0.42f, y + r * 0.42f, z - 0.004f, front, look);
                k.Box(x - r * 0.42f, x + r * 0.42f, y - r, y + r, z - 0.004f, front, look);
                k.Box(x - r * 0.76f, x + r * 0.76f, y - r * 0.76f, y + r * 0.76f, z - 0.004f, front, look);
            }
            k.mesh.Text(text, new Vector3(x, y, z + 0.012f), 0f, new Vector2(0.46f, 0.32f), Ink);
        }
    }
}
