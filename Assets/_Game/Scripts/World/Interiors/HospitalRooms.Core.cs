using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The middle of the building, the same on every floor: the stairs, two lifts and a quiet corner behind them.</summary>
    public static partial class HospitalRooms
    {
        private static void Core(RoomKit k, List<DeskSpec> desks, int floor, float back, float top, float high)
        {
            const float foot = HospitalPlaces.StairFoot;
            const float head = HospitalPlaces.StairHead;
            const float edge = HospitalPlaces.StairRight;
            bool last = floor == HospitalPlaces.Floors - 1;
            Look stone = new Look(188, 196, 194, RoomSkin.Stone);
            if (!last)
            {
                k.Stairs(HospitalPlaces.StairLeft + 0.03f, edge - 0.08f, foot, 0f, head, high, stone, true);
                // The sides of the hole, up to the floor above.
                k.Box(HospitalPlaces.StairLeft, edge, top, high, foot, foot + 0.02f, Wall, false, Faces.Top | Faces.Bottom);
                k.Box(HospitalPlaces.StairLeft, edge, top, high, head - 0.02f, head, Wall, false, Faces.Top | Faces.Bottom);
                k.Box(edge, edge + 0.02f, top, high, head, foot, Wall, false, Faces.Top | Faces.Bottom);
            }
            if (floor > 0)
            {
                k.Rail(edge, 0f, head, foot);
            }
            if (last)
            {
                k.Begin(HospitalPlaces.StairLeft, 0f, foot, 90f);
                k.Rail(0f, 0f, 0f, edge - HospitalPlaces.StairLeft);
                k.End();
            }
            for (int i = 0; i < HospitalPlaces.Lifts; i++)
            {
                Cabin(k, desks, i, floor, top);
            }
            // Between and beside the cabins, and behind them.
            const float wall = HospitalPlaces.LiftBack - 0.12f;
            float left = HospitalPlaces.LiftX(0) - HospitalPlaces.LiftHalf;
            k.Box(left - 0.14f, left, 0f, top, wall, Behind, Wall, true, Faces.Top | Faces.Bottom);
            k.Box(HospitalPlaces.LiftX(0) + HospitalPlaces.LiftHalf, HospitalPlaces.LiftX(1) - HospitalPlaces.LiftHalf, 0f, top, wall, Behind, Wall, true, Faces.Top | Faces.Bottom);
            k.Box(HospitalPlaces.LiftX(1) + HospitalPlaces.LiftHalf, HospitalPlaces.CoreRight - T, 0f, top, wall, Behind, Wall, true, Faces.Top | Faces.Bottom);
            k.Box(left - 0.14f, HospitalPlaces.CoreRight - T, 0f, top, wall, HospitalPlaces.LiftBack, Wall, true, Faces.Top | Faces.Bottom);
            Guide(k, floor, left - 0.15f);
            Corner(k, floor, back, wall);
        }

        /// <summary>One cabin. It is the same on every storey, so a ride is not more than a closed door and a moment of waiting.</summary>
        private static void Cabin(RoomKit k, List<DeskSpec> desks, int lift, int floor, float top)
        {
            float x = HospitalPlaces.LiftX(lift);
            const float w = HospitalPlaces.LiftHalf;
            const float z0 = HospitalPlaces.LiftBack;
            const float z1 = HospitalPlaces.BackZ - T;
            const float roof = 2.5f;
            Look steel = new Look(176, 186, 190, RoomSkin.Metal);
            k.LightFrom(new Vector3(x, roof - 0.3f, (z0 + z1) * 0.5f), 1.0f, false);
            k.FloorOn(x - w, x + w, z0, z1, new Look(112, 124, 128, RoomSkin.Linoleum));
            k.Box(x - w, x + w, roof, top, z0, z1, steel, false, Faces.Top | Faces.Sides);
            k.Box(x - w, x - w + 0.03f, 0f, roof, z0, z1, steel, false, Faces.Bottom | Faces.Left);
            k.Box(x + w - 0.03f, x + w, 0f, roof, z0, z1, steel, false, Faces.Bottom | Faces.Right);
            k.Box(x - w, x + w, 0f, roof, z0, z0 + 0.03f, steel.Shade(0.94f), false, Faces.Bottom | Faces.Back);
            k.Glow(x - 0.7f, x + 0.7f, roof - 0.02f, roof, -13.9f, -12.8f, new Look(255, 250, 236));
            k.Mirror(x, 0.95f, z0 + 0.03f, 0f, 1.5f, 1.2f);
            k.Box(x - w + 0.1f, x + w - 0.1f, 0.84f, 0.88f, z0 + 0.06f, z0 + 0.1f, RoomKit.Chrome);
            // The buttons, on the right hand of somebody who came in.
            float panel = x - w + 0.03f;
            k.Box(panel, panel + 0.03f, 0.95f, 1.65f, -12.95f, -12.6f, RoomKit.Steel, false, Faces.Left);
            for (int i = 0; i < HospitalPlaces.Floors; i++)
            {
                k.Glow(panel + 0.03f, panel + 0.036f, 1.06f + i * 0.17f, 1.17f + i * 0.17f, -12.84f, -12.73f, i == floor ? new Look(255, 196, 92) : new Look(206, 216, 220));
                k.mesh.Text(i.ToString(), new Vector3(panel + 0.045f, 1.115f + i * 0.17f, -12.785f), 90f, new Vector2(0.09f, 0.08f), Ink);
            }
            desks.Add(new DeskSpec { kind = DeskKind.Lift, min = new Vector3(panel, 0.85f, -13.1f), max = new Vector3(panel + 0.1f, 1.75f, -12.45f) });
            k.Box(x - 0.24f, x + 0.24f, 2.2f, 2.4f, z1 - 0.03f, z1, Screen, false, Faces.Front);
            k.mesh.Text(floor.ToString(), new Vector3(x, 2.3f, z1 - 0.04f), 180f, new Vector2(0.4f, 0.16f), new Color32(255, 176, 72, 255));
            k.FloorAgain();
            // On the corridor: a frame of steel and the number of the storey.
            const float face = HospitalPlaces.BackZ + T;
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(x + s * 0.8f - 0.09f, x + s * 0.8f + 0.09f, 0f, 2.28f, face, face + 0.05f, RoomKit.Steel, false, Faces.Bottom | Faces.Back);
            }
            k.Box(x - 0.89f, x + 0.89f, 2.12f, 2.34f, face, face + 0.05f, RoomKit.Steel, false, Faces.Back);
            k.mesh.Text(floor.ToString(), new Vector3(x, 2.23f, face + 0.06f), 0f, new Vector2(0.4f, 0.16f), Light);
        }

        /// <summary>Beside the lifts: what is on which floor.</summary>
        private static void Guide(RoomKit k, int floor, float x)
        {
            string[] names = { "Hal, spoed, r\u00F6ntgen, scan", "Operatiekamers, IC, lab", "Kamers, personeel, directie" };
            Look[] looks = { Teal, Blue, Orange };
            // On the wall of the lifts, seen from the foot of the stairs.
            k.Begin(x, 0f, -13.35f, 270f);
            k.Box(-1.05f, 1.05f, 1.0f, 2.1f, 0f, 0.02f, Enamel, false, Faces.Back);
            for (int i = 0; i < names.Length; i++)
            {
                float y = 1.04f + i * 0.35f;
                k.Box(0.68f, 1.01f, y, y + 0.31f, 0.02f, 0.03f, looks[i], false, Faces.Back);
                k.mesh.Text(i.ToString(), new Vector3(0.845f, y + 0.155f, 0.035f), 0f, new Vector2(0.24f, 0.22f), Light);
                k.mesh.Text(names[i], new Vector3(-0.18f, y + 0.155f, 0.026f), 0f, new Vector2(1.5f, i == floor ? 0.15f : 0.12f), Ink);
            }
            k.End();
        }

        /// <summary>Behind the lifts, at the windows: somewhere to sit and wait, a little different on every floor.</summary>
        private static void Corner(RoomKit k, int floor, float back, float wall)
        {
            const float right = HospitalPlaces.CoreRight - T;
            Look cloth = floor == 0 ? new Look(62, 104, 112, RoomSkin.Fabric) : floor == 1 ? new Look(74, 98, 138, RoomSkin.Fabric) : new Look(176, 112, 70, RoomSkin.Fabric);
            k.Rug(3.2f, 0f, -21.4f, 3.4f, 2.8f, cloth.Shade(0.8f), new Look(196, 206, 200));
            k.Sofa(right - 0.02f, 0f, -21.4f, 270f, 2.1f, cloth, new Look(222, 168, 92, RoomSkin.Fabric));
            k.Armchair(1.5f, 0f, -20.3f, 125f, cloth, new Look(222, 214, 192, RoomSkin.Fabric));
            k.Armchair(1.5f, 0f, -22.5f, 60f, cloth, new Look(222, 214, 192, RoomSkin.Fabric));
            k.CoffeeTable(3.3f, 0f, -21.4f, 0.7f, 1.2f, Birch);
            k.Vase(3.3f, 0.42f, -21.2f, RoomKit.White, floor == 1 ? new Look(96, 140, 206) : new Look(226, 150, 70));
            k.Plant(right - 0.5f, 0f, back + 0.6f, 1.5f);
            k.Plant(-2.9f, 0f, back + 0.6f, 1.2f);
            k.Vending(right, -16.2f, 270f, floor == 0 ? Teal : floor == 1 ? Blue : Orange, 11 + floor);
            k.WaterCooler(right, -17.6f, 270f);
            k.LeafletRack(HospitalPlaces.CoreLeft + T, -22.6f, 90f, 9 + floor);
            k.PictureAt(3.2f, 1.75f, wall - 0.002f, 180f, 1.9f, 1.1f, new Look((byte)(74 + floor * 40), 128, 140), new Look(224, 214, 190));
            k.PictureAt(right - 0.002f, 1.8f, -19.2f, 270f, 0.8f, 0.8f, new Look(206, 150, 90), new Look(236, 226, 200));
            k.Bin(right - 0.3f, 0f, -18.5f, RoomKit.Steel);
        }
    }
}
