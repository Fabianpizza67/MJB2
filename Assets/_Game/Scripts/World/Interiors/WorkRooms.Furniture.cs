using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The furniture store of the town: corners set up like rooms, with an aisle from the door to the counter at the back. Any thread.</summary>
    public static partial class WorkRooms
    {
        private struct Shown
        {
            public string id;
            public float x;
            public float y;
            public float z;
            public float turn;

            public Shown(string id, float x, float z, float turn, float y = 0f)
            {
                this.id = id;
                this.x = x;
                this.y = y;
                this.z = z;
                this.turn = turn;
            }
        }

        // The left half is for living and sleeping, the right half for eating, working and going out. x = 9.6 and z = -13.6 are the walls.
        private static readonly Shown[] InStore =
        {
            new Shown("f_rug_big", -6.6f, -3.0f, 0f), new Shown("f_sofa3", -6.6f, -1.3f, 180f), new Shown("f_round_coffee", -6.6f, -2.8f, 0f), new Shown("f_lounge", -8.4f, -3.0f, 90f),
            new Shown("f_tv_unit", -6.6f, -4.6f, 0f), new Shown("f_tv", -6.6f, -4.6f, 0f, 0.5f), new Shown("f_lamp_arc", -4.3f, -1.3f, 180f), new Shown("f_vase", -6.5f, -2.8f, 0f, 0.42f),
            new Shown("f_bed_big", -8.3f, -7.6f, 90f), new Shown("f_nightstand", -9.2f, -6.3f, 90f), new Shown("f_lamp_table", -9.2f, -6.3f, 90f, 0.52f), new Shown("f_dresser", -5.2f, -6.2f, 180f),
            new Shown("f_mirror_stand", -5.0f, -8.6f, 300f), new Shown("f_wardrobe_big", -8.4f, -13.2f, 0f), new Shown("f_ladder_shelf", -6.4f, -13.3f, 0f), new Shown("f_egg", -4.6f, -11.0f, 30f),
            new Shown("f_ficus", -9.1f, -10.4f, 0f), new Shown("f_table_long", 6.4f, -2.6f, 0f), new Shown("f_chair_velvet", 5.8f, -1.9f, 180f), new Shown("f_chair_velvet", 7.0f, -1.9f, 180f),
            new Shown("f_chair_modern", 5.8f, -3.35f, 0f), new Shown("f_chair_modern", 7.0f, -3.35f, 0f), new Shown("f_fruit_bowl", 6.4f, -2.6f, 0f, 0.76f), new Shown("f_desk_boss", 7.6f, -6.6f, 270f),
            new Shown("f_chair_boss", 8.7f, -6.6f, 270f), new Shown("f_computer", 7.6f, -6.6f, 90f, 0.77f), new Shown("f_bookcase", 9.4f, -4.7f, 270f), new Shown("f_piano", 9.25f, -9.4f, 270f),
            new Shown("f_aquarium", 4.6f, -6.0f, 0f), new Shown("f_jukebox", 8.9f, -13.2f, 0f), new Shown("f_arcade", 7.7f, -13.1f, 0f), new Shown("f_fireplace", 5.4f, -13.35f, 0f),
            new Shown("f_recliner", 5.2f, -10.9f, 210f), new Shown("f_palm", 3.6f, -13.0f, 0f), new Shown("f_statue_big", 4.3f, -8.6f, 300f)
        };

        private static readonly Shown[] OnStoreWalls =
        {
            new Shown("f_mirror_round", -9.56f, -4.6f, 90f, 1.4f), new Shown("f_shelf_double", -9.5f, -2.0f, 90f, 1.4f), new Shown("f_wall_clock", 9.56f, -2.0f, 270f, 1.7f), new Shown("f_tv_wall", 9.55f, -6.6f, 270f, 1.35f)
        };

        private static void FurnitureHall(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look green = new Look(52, 88, 78);
            Hull(k, b, half, back, top, new Look(188, 154, 112, RoomSkin.Planks), new Look(238, 234, 224, RoomSkin.Plaster), 4, 3, 1.05f, 1, green, false);
            // The aisle.
            k.Box(-1.6f, 1.6f, 0f, 0.006f, back + 3.6f, -0.4f, new Look(214, 210, 200, RoomSkin.FloorTiles), false, Faces.Bottom);
            k.Counter(-2.2f, 2.2f, 0f, back + 1.6f, back + 2.3f, 1.06f, green, RoomKit.Oak);
            DeskAt(desks, DeskKind.FurnitureStore, -2.2f, 2.2f, back + 1.6f, back + 2.3f);
            k.Computer(1.3f, 1.06f, back + 1.95f, 180f);
            k.Papers(-1.1f, 1.06f, back + 1.95f, 8f);
            k.Box(-3.0f, 3.0f, 2.3f, 3.3f, back, back + 0.06f, green);
            m.Text("Meubelhal", new Vector3(0f, 2.92f, back + 0.07f), 0f, new Vector2(3.6f, 0.5f), Light);
            m.Text("Everything for your home and shop", new Vector3(0f, 2.5f, back + 0.07f), 0f, new Vector2(4.0f, 0.2f), Light);
            Stand(k, InStore, true);
            Stand(k, OnStoreWalls, false);
        }

        /// <summary>Real furniture, as somebody has it at home.</summary>
        private static void Stand(RoomKit k, Shown[] list, bool solid)
        {
            for (int i = 0; i < list.Length; i++)
            {
                Shown s = list[i];
                FurnitureDesign d = FurnitureBook.Of(s.id);
                if (d == null)
                {
                    continue;
                }
                k.Begin(s.x, s.y, s.z, s.turn);
                FurnitureLooks.Draw(k, d, 1, null);
                k.End();
                if (solid && !d.Flat && !d.Small)
                {
                    bool across = Mathf.Abs(Mathf.DeltaAngle(s.turn, 90f)) < 31f || Mathf.Abs(Mathf.DeltaAngle(s.turn, 270f)) < 31f;
                    float w = (across ? d.FootDeep : d.FootWide) * 0.5f;
                    float l = (across ? d.FootWide : d.FootDeep) * 0.5f;
                    k.Block(s.x - w, s.x + w, s.y, s.y + d.height, s.z - l, s.z + l);
                }
            }
        }
    }
}
