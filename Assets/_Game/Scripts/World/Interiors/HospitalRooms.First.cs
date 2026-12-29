using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The first floor: intensive care, the room for families, recovery, two operating rooms, the laboratory and where the tools are cleaned.</summary>
    public static partial class HospitalRooms
    {
        private static void First(RoomKit k, List<DeskSpec> desks, float half, float back, float top)
        {
            IntensiveCare(k, desks, half, top);
            FamilyRoom(k, top);
            Recovery(k, desks, half, top);
            Laboratory(k, half, back);
            Sterile(k, back);
            OperatingRoom(k, desks, 0, HospitalPlaces.CoreRight + T, 14f - T, back, top);
            OperatingRoom(k, desks, 1, 14f + T, half, back, top);
        }

        private static void IntensiveCare(RoomKit k, List<DeskSpec> desks, float half, float top)
        {
            CityMesh m = k.mesh;
            const float right = -HospitalPlaces.HallX - T;
            int first = HospitalPlaces.First(BedKind.Intensive);
            k.FloorOn(-half, right, Front, -In, new Look(166, 188, 204, RoomSkin.Linoleum));
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = HospitalPlaces.LocalBed(first + i, out float yaw);
                Bed(k, desks, at, yaw, false);
                BreathingMachine(k, at.x + 1.28f, at.z + 0.85f, 180f);
                Drip(k, at.x - 0.72f, at.z + 0.35f);
                k.Box(at.x - 0.24f, at.x + 0.24f, 2.72f, 3.1f, -In - 0.02f, -In, Blue, false, Faces.Front);
                m.Text((i + 1).ToString(), new Vector3(at.x, 2.91f, -In - 0.03f), 180f, new Vector2(0.4f, 0.3f), Light);
                // Glass between the beds.
                if (i < 3)
                {
                    float x = at.x + 1.86f;
                    k.Box(x - 0.03f, x + 0.03f, 0f, 1.0f, -3.4f, -In, Mint, true, Faces.Bottom);
                    k.Box(x - 0.02f, x + 0.02f, 1.98f, 2.04f, -3.4f, -In, RoomKit.Chrome);
                    k.Box(x - 0.03f, x + 0.03f, 1.0f, 2.04f, -3.42f, -3.36f, RoomKit.Chrome);
                    m.Solid(new Vector3(x - 0.03f, 1.0f, -3.4f), new Vector3(x + 0.03f, 2.04f, -In));
                }
            }
            // From here all hearts are watched.
            k.Counter(-17.3f, -12.3f, 0f, -6.5f, -5.85f, 1.05f, Birch, Enamel);
            k.Box(-17.3f, -12.3f, 0.42f, 0.6f, -5.83f, -5.815f, Blue, false, Faces.Back);
            m.Text("Intensive care", new Vector3(-14.8f, 0.8f, -5.8f), 0f, new Vector2(2.4f, 0.24f), Ink);
            for (int i = 0; i < 4; i++)
            {
                VitalScreen(k, -16.7f + i * 0.75f, 1.08f, -6.05f, 180f);
            }
            k.Computer(-13.0f, 1.05f, -6.25f, 180f);
            k.OfficeChair(-16.0f, 0f, -7.2f, 0f, Seat);
            k.OfficeChair(-13.3f, 0f, -7.2f, 0f, Seat);
            CrashCart(k, -11.2f, -5.6f, 0f);
            Worktop(k, -half, -6.2f, 90f, 3.6f, true);
            k.Bottles(-half + 0.3f, 0.91f, -5.4f, 5, 17);
            Medicines(k, right, -6.6f, 270f, 2.2f, 81);
            k.Basin(right, 0f, -4.6f, 270f);
            k.FloorAgain();
        }

        /// <summary>Above the hall: where families wait for news.</summary>
        private static void FamilyRoom(RoomKit k, float top)
        {
            const float half = HospitalPlaces.HallX - T;
            Look cloth = new Look(94, 118, 148, RoomSkin.Fabric);
            Look warm = new Look(222, 168, 92, RoomSkin.Fabric);
            k.FloorOn(-half, half, Front, -In, new Look(196, 168, 130, RoomSkin.Parquet));
            k.Rug(-4.6f, 0f, -3.2f, 4.0f, 3.4f, new Look(74, 98, 122), new Look(206, 200, 184));
            k.Sofa(-half + 0.02f, 0f, -3.2f, 90f, 2.2f, cloth, warm);
            k.Sofa(-4.6f, 0f, -In - 0.02f, 180f, 2.2f, cloth, warm);
            k.Armchair(-2.6f, 0f, -3.6f, 270f, cloth, warm);
            k.CoffeeTable(-4.6f, 0f, -3.2f, 0.8f, 1.3f, Birch);
            k.FruitBowl(-4.6f, 0.42f, -3.1f);
            k.Kitchen(half, 0f, -2.7f, 270f, 2.4f, Mint, Enamel, Wall);
            k.CoffeeMachine(half - 0.3f, 0.92f, -1.9f, 270f);
            k.RoundTable(3.4f, 0f, -2.6f, 0.6f, Birch);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                k.ChairAt(3.4f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.95f, 0f, -2.6f + Mathf.Cos(a * Mathf.Deg2Rad) * 0.95f, a + 180f, Seat, true, RoomKit.Chrome);
            }
            // A corner for children.
            k.Rug(5.2f, 0f, -7.0f, 2.8f, 2.6f, new Look(226, 176, 84), new Look(96, 164, 172));
            Look[] blocks = { Red, Blue, Orange, new Look(96, 176, 104), new Look(236, 206, 92) };
            for (int i = 0; i < 9; i++)
            {
                float x = 4.6f + i * 7 % 5 * 0.24f;
                float z = -6.4f - i * 3 % 4 * 0.28f;
                k.Box(x, x + 0.13f, 0.015f, 0.145f, z, z + 0.13f, blocks[i % blocks.Length], false, Faces.Bottom);
            }
            k.Table(5.6f, 0f, -8.1f, 0.9f, 0.6f, 0.5f, blocks[4]);
            k.Bookcase(half, 0f, -7.0f, 270f, 1.4f, 1.2f, 3, 44, Birch);
            k.Television(-half + 0.02f, 0f, -6.9f, 90f, 1.4f, Birch);
            for (int i = 0; i < 3; i++)
            {
                k.Chair(-4.6f + i * 0.62f, 0f, -7.9f, 0, 1, Seat);
            }
            k.PictureAt(-3.4f, 1.8f, Front + 0.002f, 0f, 1.6f, 1.0f, new Look(96, 142, 120), new Look(230, 220, 188));
            k.PictureAt(half - 0.002f, 1.75f, -5.0f, 270f, 0.9f, 0.9f, new Look(210, 140, 92), new Look(240, 226, 196));
            k.Plant(-half + 0.5f, 0f, -0.8f, 1.5f);
            k.Plant(1.2f, 0f, -0.75f, 1.2f);
            k.HangingSign(0f, top, Front + 0.45f, 0f, 2.3f, "Liften - Trap", Blue);
            k.FloorAgain();
        }

        private static void Recovery(RoomKit k, List<DeskSpec> desks, float half, float top)
        {
            const float left = HospitalPlaces.HallX + T;
            int first = HospitalPlaces.First(BedKind.Recovery);
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = HospitalPlaces.LocalBed(first + i, out float yaw);
                Bed(k, desks, at, yaw, false);
                VitalScreen(k, at.x + 0.85f, 1.45f, -In - 0.06f, 180f);
                Curtain(k, at.x + 2.3f, -In, 180f, top);
            }
            Curtain(k, 9.2f, -In, 180f, top);
            k.Counter(10.8f, 13.0f, 0f, -6.4f, -5.8f, 1.02f, Birch, Enamel);
            k.Computer(11.9f, 1.02f, -6.15f, 180f);
            k.Papers(11.2f, 1.02f, -6.1f, 9f);
            k.OfficeChair(11.9f, 0f, -7.1f, 0f, Seat);
            Linen(k, half, -6.4f, 270f, 3.4f, 57);
            Medicines(k, left, -6.8f, 90f, 2.2f, 92);
            k.Basin(left, 0f, -4.6f, 90f);
            k.Sofa(20.2f, 0f, -In - 0.02f, 180f, 1.8f, new Look(120, 146, 132, RoomSkin.Fabric), new Look(232, 222, 196, RoomSkin.Fabric));
            k.Plant(half - 0.5f, 0f, -2.6f, 1.3f);
            Trolley(k, 14.0f, -4.6f, 90f);
            k.PictureAt(12.0f, 1.8f, Front + 0.002f, 0f, 1.7f, 1.0f, new Look(110, 156, 170), new Look(232, 226, 206));
        }

        private static void Laboratory(RoomKit k, float half, float back)
        {
            const float right = -12f - T;
            k.FloorOn(-half, right, back, Behind, new Look(206, 212, 208, RoomSkin.FloorTiles));
            Worktop(k, -half, -19.4f, 90f, 9.0f, true);
            Worktop(k, -17f, back, 0f, 6.4f, false);
            float bench = -half + 0.32f;
            for (int i = 0; i < 3; i++)
            {
                Microscope(k, bench, 0.91f, -16.2f - i * 2.1f, 90f);
                k.Stool(-half + 1.05f, 0f, -16.2f - i * 2.1f, 0.6f, Seat);
                Tubes(k, bench - 0.05f, 0.91f, -17.0f - i * 2.1f, 90f);
            }
            Centrifuge(k, bench, 0.91f, -22.8f, 90f);
            Centrifuge(k, -19.0f, 0.91f, back + 0.3f, 0f);
            k.Computer(-17f, 0.91f, back + 0.25f, 0f);
            k.Bottles(-15.6f, 0.91f, back + 0.3f, 6, 27);
            // The table in the middle, with a shelf for bottles in many colours.
            k.Box(-17.6f, -15.6f, 0f, 0.9f, -20.6f, -15.6f, Enamel, true, Faces.Bottom);
            k.Soft(-17.7f, -15.5f, 0.9f, 0.95f, -20.7f, -15.5f, 0.015f, new Look(70, 84, 90));
            k.Box(-16.75f, -16.45f, 1.3f, 1.33f, -20.3f, -15.9f, RoomKit.Steel);
            for (int i = 0; i < 3; i++)
            {
                k.Post(new Vector3(-16.6f, 0.95f, -20.2f + i * 2.1f), 0.02f, 0.36f, RoomKit.Steel);
                Tubes(k, -17.2f, 0.95f, -19.8f + i * 1.6f, 90f);
                k.Bottles(-16.0f, 0.95f, -19.2f + i * 1.7f, 4, 60 + i);
                k.Stool(-15.0f, 0f, -19.6f + i * 1.7f, 0.6f, Seat);
            }
            for (int i = 0; i < 12; i++)
            {
                Look liquid = i % 4 == 0 ? new Look(222, 160, 60) : i % 4 == 1 ? new Look(98, 176, 190) : i % 4 == 2 ? new Look(180, 70, 80) : new Look(220, 224, 214);
                k.Round(-16.6f, 1.33f, -20.1f + i * 0.36f, 0.06f, 0.045f, 0.16f, liquid, 9);
            }
            BloodFridge(k, right, -15.4f, 270f);
            BloodFridge(k, right, -16.4f, 270f);
            Medicines(k, right, -19.4f, 270f, 2.4f, 101);
            k.Coats(right, 0f, -22.4f, 270f, 3, 19);
            k.Poster(right - 0.002f, 1.45f, -24.2f, 270f, 0.7f, 1.0f, "Handschoenen aan", new Look(236, 244, 242), Blue, 5);
            k.FloorAgain();
        }

        /// <summary>Tools are washed, steamed and packed here.</summary>
        private static void Sterile(RoomKit k, float back)
        {
            const float left = -12f + T;
            const float right = HospitalPlaces.CoreLeft - T;
            Look steel = new Look(168, 178, 182, RoomSkin.Metal);
            for (int i = 0; i < 3; i++)
            {
                // Steam ovens.
                k.Begin(left, 0f, -16.2f - i * 1.7f, 90f);
                k.Soft(-0.7f, 0.7f, 0f, 1.95f, 0f, 0.85f, 0.03f, steel);
                k.Box(-0.45f, 0.45f, 0.5f, 1.4f, 0.85f, 0.9f, Enamel, false, Faces.Back);
                k.Box(-0.36f, 0.36f, 0.6f, 1.3f, 0.9f, 0.92f, RoomKit.Steel.Shade(0.8f), false, Faces.Back);
                k.Box(0.36f, 0.42f, 0.8f, 1.1f, 0.92f, 0.98f, RoomKit.Black);
                k.Box(-0.4f, 0.1f, 1.55f, 1.78f, 0.85f, 0.856f, Screen, false, Faces.Back);
                k.Glow(-0.35f, -0.05f, 1.64f, 1.7f, 0.856f, 0.86f, i == 1 ? new Look(240, 120, 110) : new Look(96, 226, 120));
                k.Block(-0.7f, 0.7f, 0f, 1.95f, 0f, 0.9f);
                k.End();
            }
            ScrubSink(k, -8.6f, back, 0f);
            Worktop(k, right, -17.4f, 270f, 5.2f, true);
            for (int i = 0; i < 6; i++)
            {
                k.Box(right - 0.5f, right - 0.1f, 0.91f + i % 2 * 0.09f, 0.99f + i % 2 * 0.09f, -15.2f - i / 2 * 0.7f, -14.7f - i / 2 * 0.7f, new Look(66, 150, 140, RoomSkin.Fabric), false, Faces.Bottom);
            }
            ToolTable(k, -7.8f, -17.0f, 0f);
            ToolTable(k, -7.8f, -19.4f, 0f);
            Linen(k, right, -22.6f, 270f, 3.0f, 77);
            Trolley(k, -10.2f, -23.2f, 90f);
            k.Clock(-5.4f, 2.4f, Behind - 0.005f, 180f);
        }

        /// <summary>First the place to wash hands, then behind glass the operating room itself.</summary>
        private static void OperatingRoom(RoomKit k, List<DeskSpec> desks, int number, float left, float right, float back, float top)
        {
            CityMesh m = k.mesh;
            const float glass = -15.2f;
            Vector3 at = HospitalPlaces.LocalBed(HospitalPlaces.First(BedKind.Surgery) + number, out float yaw);
            GlassX(k, left, at.x - 1.0f, glass);
            GlassX(k, at.x + 1.0f, right, glass);
            k.Box(at.x - 1.0f, at.x + 1.0f, 2.4f, 2.48f, glass - 0.05f, glass + 0.05f, RoomKit.Chrome);
            k.Box(left, right, 2.48f, top, glass - 0.04f, glass + 0.04f, Wall, true, Faces.Top);
            ScrubSink(k, left, -13.65f, 90f);
            k.Coats(right, 0f, -13.6f, 270f, 3, 31 + number);
            k.FloorOn(left, right, back, glass, new Look(150, 184, 176, RoomSkin.Linoleum));
            // Green tiles up to the shoulder.
            k.LowerZ(back, glass - 0.06f, 0f, 1.9f, left, 1f, new Look(170, 208, 196, RoomSkin.FloorTiles), false);
            k.LowerZ(back, glass - 0.06f, 0f, 1.9f, right, -1f, new Look(170, 208, 196, RoomSkin.FloorTiles), false);
            k.LowerX(left, right, 0f, 1.9f, back, 1f, new Look(170, 208, 196, RoomSkin.FloorTiles), false);
            SurgeryTable(k, desks, at, yaw, top);
            BreathingMachine(k, at.x - 0.75f, at.z - 1.9f, 20f);
            ToolTable(k, at.x + 1.5f, at.z + 0.2f, 90f);
            ToolTable(k, at.x + 0.3f, at.z + 1.95f, 180f);
            Drip(k, at.x - 0.75f, at.z - 0.7f);
            CrashCart(k, left + 0.45f, -17.0f, 90f);
            k.Stool(at.x - 1.3f, 0f, at.z + 0.9f, 0.52f, Seat);
            Medicines(k, right - 0.05f, -23.4f, 270f, 2.2f, 111 + number);
            Worktop(k, left + 0.05f, -23.2f, 90f, 3.4f, true);
            LightBox(k, at.x, back + 0.05f, 0f, 3);
            VitalScreen(k, at.x - 2.2f, 1.75f, back + 0.12f, 0f);
            k.Clock(at.x + 2.2f, 2.4f, back + 0.052f, 0f);
            k.Bin(right - 0.4f, 0f, -16.0f, Red);
            k.Bin(right - 0.4f, 0f, -16.6f, new Look(214, 178, 48));
            m.Text("OK " + (number + 1), new Vector3(at.x, 2.75f, glass + 0.05f), 0f, new Vector2(1.2f, 0.36f), Ink);
            k.FloorAgain();
        }
    }
}
