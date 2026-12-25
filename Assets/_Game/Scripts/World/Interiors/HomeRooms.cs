using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Homes from templates: the ground floor of a row house or a canal house in three layouts, and a block with a hall and two apartments. The
    /// colours, the layout, what hangs on the walls and what lies on the tables come from the number of the house, so few are the same. A plan is
    /// drawn for a front door on the right and mirrored for one on the left. Any thread.
    /// </summary>
    public sealed partial class HomeRooms
    {
        private const float In = HomeBuilder.Wall + 0.035f;
        private const float Thin = 0.1f;
        private const float HoleHigh = 2.1f;
        private const float UnitDoorZ = -4.2f;
        private const float UnitHall = 2.1f;

        private readonly RoomKit k;
        private readonly CityMesh m;
        private readonly HomeStyle style;
        private readonly System.Random random;

        /// <summary>1 or -1: which way the plan is mirrored, and where its middle is.</summary>
        private readonly float side;
        private readonly float middle;
        private readonly float top;

        /// <summary>Somebody lives here (or it was let empty): only what belongs to the house is there, for the furniture of who lives in it.</summary>
        private readonly bool bare;
        private readonly int number;
        private readonly List<DeskSpec> desks;

        private HomeRooms(RoomKit k, HomeStyle style, System.Random random, float side, float middle, float top, bool bare = false, int number = 0, List<DeskSpec> desks = null)
        {
            this.bare = bare;
            this.number = number;
            this.desks = desks;
            this.k = k;
            m = k.mesh;
            this.style = style;
            this.random = random;
            this.side = side;
            this.middle = middle;
            this.top = top;
        }

        // ---------------------------------------------------------------- the mirrored plan

        private float X(float u)
        {
            return middle + side * u;
        }

        private float Turn(float turn)
        {
            return side > 0f ? turn : 360f - turn;
        }

        private void Strip(float u0, float u1, float y0, float y1, float z0, float z1, Look look, Faces hide = Faces.None)
        {
            k.Box(Mathf.Min(X(u0), X(u1)), Mathf.Max(X(u0), X(u1)), y0, y1, z0, z1, look, false, hide);
        }

        /// <summary>Something of the house that can be used; its box is given for the unmirrored plan.</summary>
        private void Use(DeskKind kind, float u0, float u1, float y1, float z0, float z1)
        {
            desks?.Add(new DeskSpec { kind = kind, flat = number, min = new Vector3(Mathf.Min(X(u0), X(u1)), 0f, z0), max = new Vector3(Mathf.Max(X(u0), X(u1)), y1, z1) });
        }

        /// <summary>The rooms of a home in the building's space, walls not included.</summary>
        public static Bounds Inside(IslandBuilding b, int side)
        {
            float h = b.width * 0.5f - In;
            float from = side > 0 ? UnitHall + 0.07f : -h;
            float to = side < 0 ? -UnitHall - 0.07f : h;
            Bounds bounds = new Bounds();
            bounds.SetMinMax(new Vector3(from, 0f, -b.depth + In), new Vector3(to, TownBuilder.RoomHeight(b), -In));
            return bounds;
        }

        private void Ground(float u0, float u1, float z0, float z1, Look look)
        {
            k.FloorOn(Mathf.Min(X(u0), X(u1)), Mathf.Max(X(u0), X(u1)), z0, z1, look);
        }

        private void WallX(float u0, float u1, float z, float hole, params float[] doors)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                doors[i] = X(doors[i]);
            }
            if (side < 0f)
            {
                System.Array.Reverse(doors);
            }
            k.WallAlongX(Mathf.Min(X(u0), X(u1)), Mathf.Max(X(u0), X(u1)), 0f, top, z, Thin, style.wall, hole, HoleHigh, doors);
        }

        private void WallZ(float z0, float z1, float u, float hole, params float[] doors)
        {
            k.WallAlongZ(z0, z1, 0f, top, X(u), Thin, style.wall, hole, HoleHigh, doors);
        }

        /// <summary>Wallpaper on a wall along z, a hair in front of it. <paramref name="looks"/>: 1 when the room is on the +u side.</summary>
        private void PaperZ(float z0, float z1, float u, float looks)
        {
            Strip(u, u + looks * 0.006f, SkirtTop, top - 0.07f, z0, z1, style.paper, Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
        }

        private const float SkirtTop = 0.11f;

        /// <summary>A door that stays shut: to the stairs, a cupboard or a lift. The way it looks is given for the unmirrored plan.</summary>
        private void ShutDoor(float u, float z, float turn, Look look, float width = 0.84f)
        {
            k.Begin(X(u), 0f, z, Turn(turn));
            float w = width * 0.5f;
            k.Box(-w - 0.08f, w + 0.08f, 0f, 2.13f, 0f, 0.03f, k.Trim, false, Faces.Back | Faces.Bottom);
            k.Box(-w, w, 0.01f, 2.05f, 0.03f, 0.045f, look, false, Faces.Back | Faces.Bottom);
            k.Box(-w + 0.12f, w - 0.12f, 1.05f, 1.93f, 0.045f, 0.05f, look.Shade(0.92f), false, Faces.Back);
            k.Box(-w + 0.12f, w - 0.12f, 0.16f, 0.92f, 0.045f, 0.05f, look.Shade(0.92f), false, Faces.Back);
            k.Box(w - 0.16f, w - 0.05f, 0.98f, 1.01f, 0.045f, 0.1f, RoomKit.Brass, false, Faces.Back);
            k.End();
        }

        private void Lamp(float u, float z, int kind)
        {
            if (kind == 0) k.CeilingLamp(X(u), top, z);
            else if (kind == 1) k.Pendant(X(u), top, z, 0.75f, style.shade);
        }

        private Look Picture(int i)
        {
            Look[] looks = { new Look(96, 140, 92), new Look(182, 134, 84), new Look(80, 116, 140), new Look(150, 86, 74), new Look(120, 132, 90) };
            return looks[(i + random.Next(5)) % looks.Length];
        }

        private void Art(float u, float y, float z, float turn, bool tall = false)
        {
            float w = tall ? 0.5f : 0.7f + 0.4f * (float)random.NextDouble();
            k.PictureAt(X(u), y, z, Turn(turn), w, tall ? 0.7f : w * 0.68f, Picture(1), Picture(3).Shade(1.5f));
        }

        // ---------------------------------------------------------------- groups of furniture

        /// <summary>A sofa, a table, a rug and a television across from it. The sofa has its back at the place given; <paramref name="gap"/> is the way to the television.</summary>
        private void Sitting(float u, float z, float turn, float gap, float width)
        {
            if (bare)
            {
                return;
            }
            k.Begin(X(u), 0f, z, Turn(turn));
            k.Sofa(0f, 0f, 0f, 0f, width, style.sofa, style.pillow);
            float rug = Mathf.Min(1.9f, gap - 1.4f);
            if (!bare) k.Rug(0f, 0f, 0.8f + rug * 0.5f, width + 0.2f, rug, style.rug, style.pillow);
            if (!bare) k.CoffeeTable(0f, 0f, 1.42f, 1.0f, 0.55f, style.wood);
            k.Television(0f, 0f, gap, 180f, 1.4f, style.wood);
            k.FloorLamp(-width * 0.5f - 0.24f, 0f, 0.3f, style.shade);
            k.PictureAt(0f, 1.65f, 0.004f, 0f, 1.0f, 0.62f, Picture(0), Picture(2).Shade(1.4f));
            k.End();
        }

        /// <summary>A table with four chairs under a lamp, and what is left of breakfast.</summary>
        private void Dining(float u, float z, bool alongZ)
        {
            float x = X(u);
            if (bare)
            {
                k.Pendant(x, top, z, 0.85f, style.shade);
                return;
            }
            k.Table(x, 0f, z, alongZ ? 0.8f : 1.35f, alongZ ? 1.35f : 0.8f, 0.75f, style.wood);
            for (int i = 0; i < 4; i++)
            {
                float a = i < 2 ? -0.33f : 0.33f;
                float b = i % 2 == 0 ? -0.62f : 0.62f;
                float cx = alongZ ? x + b : x + a;
                float cz = alongZ ? z + a : z + b;
                float turn = alongZ ? b > 0f ? 270f : 90f : b > 0f ? 180f : 0f;
                if (!bare) k.ChairAt(cx, 0f, cz, turn + random.Next(-7, 8), style.cloth, true, style.wood);
            }
            k.Pendant(x, top, z, 0.85f, style.shade);
            switch (random.Next(3))
            {
                case 0:
                    if (!bare) k.FruitBowl(x, 0.75f, z);
                    break;
                case 1:
                    if (!bare) k.Vase(x, 0.75f, z, RoomKit.White, style.pillow);
                    break;
                default:
                    k.Plate(x + 0.2f, 0.75f, z - 0.15f, new Look(208, 152, 86));
                    if (!bare) k.Mug(x - 0.1f, 0.75f, z - 0.2f, style.kitchen);
                    k.Books(x - 0.2f, 0.75f, z + 0.16f, 30f, 2, random.Next(99));
                    break;
            }
        }

        /// <summary>A bed with its head at the place given, night tables with lamps, a rug and a picture.</summary>
        private void Sleeping(float u, float z, float turn, float width, bool both)
        {
            if (bare)
            {
                return;
            }
            k.Begin(X(u), 0f, z, Turn(turn));
            k.BedAt(0f, 0f, 0f, 0f, width, 2.02f, style.cloth, style.wood);
            for (int s = -1; s <= 1; s += 2)
            {
                if (s < 0 || both)
                {
                    float nx = s * (width * 0.5f + 0.27f);
                    if (!bare) k.Dresser(nx, 0f, 0f, 0f, 0.42f, 0.5f, 2, style.wood);
                    if (!bare) k.TableLamp(nx, 0.5f, 0.2f, style.pillow, style.shade);
                }
            }
            k.PictureAt(0f, 1.6f, 0.004f, 0f, 0.8f, 0.55f, Picture(2), Picture(4).Shade(1.4f));
            k.End();
        }

        /// <summary>A bathroom in a rectangle: tiles all around, a shower, a basin, a toilet and a washing machine if it fits.</summary>
        private void Bathroom(float u0, float u1, float z0, float z1)
        {
            Ground(u0, u1, z0, z1, style.bath);
            Strip(u0, u1, 0f, 1.5f, z0, z0 + 0.012f, HomeStyle.Tiles, Faces.Back | Faces.Bottom);
            float t = 0.012f;
            Strip(u1 - t, u1, 0f, 1.5f, z0, z1, HomeStyle.Tiles, Faces.Bottom | (side > 0f ? Faces.Right : Faces.Left));
            k.Shower(X(u1 - 0.47f), 0f, z0 + 0.013f, 0f);
            Use(DeskKind.HomeBath, u1 - 0.95f, u1, 2f, z0, z0 + 0.95f);
            k.Toilet(X(u1 - 0.02f), 0f, z0 + 1.5f, Turn(270f));
            k.Basin(X(u0 + 0.4f), 0f, z0 + 0.014f, 0f);
            if (z1 - z0 > 2.7f)
            {
                k.Washer(X(u1 - 0.02f), 0f, z0 + 2.3f, Turn(270f));
            }
            Lamp((u0 + u1) * 0.5f, (z0 + z1) * 0.5f, 0);
            k.FloorAgain();
        }

        // ---------------------------------------------------------------- row houses and canal houses

        public static void House(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            int number = HomeBook.NumberOf(b, 0);
            HomeLook look = HomeLooks.Of(number);
            System.Random random = new System.Random(b.seed * 7 + 3);
            RoomKit k = new RoomKit(m, b, 0.46f);
            HomeStyle style = new HomeStyle(random, look);
            float side = b.door >= 0f ? 1f : -1f;
            float h = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            HomeRooms home = new HomeRooms(k, style, random, side, 0f, top, look.lived, number, desks);
            int plan = random.Next(3);
            float door = Mathf.Abs(b.door);
            k.LightFrom(new Vector3(home.X(-0.8f), top - 0.6f, -2.4f), 0.75f);
            k.LightFrom(new Vector3(home.X(door), top - 0.4f, -2.4f), 0.5f, false);
            k.LightFrom(new Vector3(home.X(-h * 0.45f), top - 0.7f, back + 2.0f), 0.75f);
            k.LightFrom(new Vector3(home.X(h * 0.5f), top - 0.5f, back + 1.7f), 0.6f);
            k.Room(-h, h, back, -In, 0f, top, style.floor, style.wall, HomeStyle.Ceiling, false, front: false);
            k.FrontInside(-h, h, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, style.wall);
            switch (plan)
            {
                case 0: home.Family(h, door, back); break;
                case 1: home.Open(h, door, back); break;
                default: home.Sleeper(h, door, back); break;
            }
        }

        /// <summary>A hall, the living room at the street and the kitchen with a dining table at the back.</summary>
        private void Family(float h, float door, float back)
        {
            float hall = door - 0.68f;
            float end = -4.5f;
            WallZ(end, -In, hall, 0.9f, -1.35f);
            WallX(hall, h, end, 1f);
            ShutDoor(door + 0.02f, end + 0.05f, 0f, style.wood);
            Use(DeskKind.HomeBath, door - 0.44f, door + 0.48f, 2.1f, end + 0.05f, end + 0.12f);
            float opening = (hall - h) * 0.5f;
            WallX(-h, hall, end, 1.7f, opening);
            Hallway(hall, h, door, end);
            PaperZ(end + 0.05f, -In, -h, 1f);
            float room = hall + h;
            Sitting(-h + 0.02f, -2.45f, 90f, room - 0.07f, room > 3.5f ? 1.9f : 1.7f);
            if (!bare) k.Bookcase(X(-h + 0.42f), 0f, end + 0.06f, 0f, 0.8f, 1.9f, 5, random.Next(999), style.wood);
            if (!bare) k.Plant(X(-h + 0.4f), 0f, -0.75f, 1.1f);
            FrontWindow(-h, hall, door);
            // The back of the house.
            k.Kitchen(X(h - 1.3f), 0f, back, 0f, 2.3f, style.kitchen, style.top, HomeStyle.Tiles);
            Use(DeskKind.HomeKitchen, h - 2.45f, h - 0.15f, 1f, back, back + 0.66f);
            if (!bare) k.Fridge(X(h - 0.02f), 0f, back + 1.05f, Turn(270f), RoomKit.White);
            Dining(-h * 0.42f, back + 1.9f, false);
            BackWindow(-h * 0.5f, back);
            if (!bare) k.Dresser(X(-h + 0.02f), 0f, (end + back) * 0.5f, Turn(90f), 1.1f, 0.85f, 3, style.wood);
            if (!bare) k.Vase(X(-h + 0.2f), 0.85f, (end + back) * 0.5f + 0.2f, style.pillow, new Look(236, 190, 90));
            if (!bare) Art(-h + 0.004f, 1.6f, (end + back) * 0.5f, 90f);
            if (!bare) Art(h - 0.004f, 1.6f, (end + back) * 0.5f + 0.4f, 270f, true);
            if (!bare) k.Clock(X(h - 0.004f), 2.05f, end - 0.9f, Turn(270f));
        }

        /// <summary>No hall: the kitchen and the table at the street, the sofas at the back near the garden.</summary>
        private void Open(float h, float door, float back)
        {
            PaperZ(back, -In, h, -1f);
            if (!bare) k.Coats(X(h - 0.008f), 0f, -1.7f, Turn(270f), 3, random.Next(99));
            if (!bare) k.Shoes(X(h - 0.3f), 0f, -2.2f, Turn(250f), RoomKit.Black);
            if (!bare) k.Shoes(X(h - 0.32f), 0f, -1.75f, Turn(280f), new Look(186, 92, 60));
            ShutDoor(h - 0.006f, -3.3f, 270f, style.wood);
            Use(DeskKind.HomeBath, h - 0.08f, h, 2.1f, -3.76f, -2.84f);
            k.Kitchen(X(-h), 0f, -2.55f, Turn(90f), 2.5f, style.kitchen, style.top, HomeStyle.Tiles);
            Use(DeskKind.HomeKitchen, -h, -h + 0.66f, 1f, -3.8f, -1.3f);
            if (!bare) k.Fridge(X(-h), 0f, -4.15f, Turn(90f), RoomKit.Steel);
            // A bar between the kitchen and the rest.
            float bar = -h + 1.75f;
            if (!bare) k.Counter(Mathf.Min(X(bar), X(bar + 0.5f)), Mathf.Max(X(bar), X(bar + 0.5f)), 0f, -3.5f, -1.7f, 0.95f, style.kitchen, style.top);
            if (!bare) k.Stool(X(bar + 0.78f), 0f, -2.1f, 0.66f, style.cloth);
            if (!bare) k.Stool(X(bar + 0.78f), 0f, -2.8f, 0.66f, style.cloth);
            if (!bare) k.FruitBowl(X(bar + 0.25f), 0.95f, -2.2f);
            if (!bare) k.Mug(X(bar + 0.2f), 0.95f, -2.9f, style.pillow);
            k.Pendant(X(bar + 0.25f), top, -2.6f, 0.8f, style.shade);
            FrontWindow(-h, door - 0.7f, door);
            // The living room: the sofa on the side wall.
            float mid = back + (back < -9.5f ? 2.3f : 2.0f);
            Sitting(-h + 0.02f, mid, 90f, h * 2f - 0.05f, 1.9f);
            BackWindow(0f, back);
            if (!bare) k.Bookcase(X(h - 0.008f), 0f, back + 0.65f, Turn(270f), 0.9f, 2.0f, 5, random.Next(999), style.wood);
            if (!bare) k.Plant(X(-h + 0.42f), 0f, back + 0.42f, 1.25f);
            if (!bare) k.Rug(X(door), 0f, -2.6f, 1.0f, 2.4f, style.rug, style.pillow);
            Lamp(0.2f, back + 2.2f, 0);
            if (!bare) Art(h - 0.01f, 1.6f, -4.6f, 270f);
        }

        /// <summary>For one or two people: living room and kitchen at the street, the bedroom and the bathroom at the back.</summary>
        private void Sleeper(float h, float door, float back)
        {
            float wall = back + 3.7f;
            float bath = h - 1.95f;
            WallX(-h, h, wall, 0.9f, -h + 0.75f, bath + 0.55f);
            WallZ(back, wall, bath, 1f);
            PaperZ(back, wall - 0.05f, -h, 1f);
            // At the street.
            k.Kitchen(X(h), 0f, wall + 1.35f, Turn(270f), 1.9f, style.kitchen, style.top, HomeStyle.Tiles);
            Use(DeskKind.HomeKitchen, h - 0.66f, h, 1f, wall + 0.4f, wall + 2.3f);
            if (!bare) k.Coats(X(h - 0.004f), 0f, -1.2f, Turn(270f), 2, random.Next(99));
            if (!bare) k.RoundTable(X(0.55f), 0f, wall + 1.3f, 0.42f, style.wood);
            if (!bare) k.ChairAt(X(0.55f), 0f, wall + 0.62f, 0f, style.cloth, true, style.wood);
            if (!bare) k.ChairAt(X(-0.15f), 0f, wall + 1.3f, Turn(90f), style.cloth, true, style.wood);
            k.Pendant(X(0.55f), top, wall + 1.3f, 0.8f, style.shade);
            if (!bare) k.Vase(X(0.55f), 0.75f, wall + 1.3f, RoomKit.White, style.pillow);
            k.Begin(X(-h + 0.02f), 0f, -2.2f, Turn(90f));
            if (!bare) k.Sofa(0f, 0f, 0f, 0f, 1.7f, style.sofa, style.pillow);
            if (!bare) k.Rug(0f, 0f, 1.55f, 1.8f, 1.4f, style.rug, style.pillow);
            if (!bare) k.CoffeeTable(0f, 0f, 1.45f, 0.9f, 0.5f, style.wood);
            k.End();
            if (!bare) Art(-h + 0.004f, 1.65f, -2.2f, 90f);
            if (!bare) k.Dresser(X(-h + 0.02f), 0f, wall + 0.75f, Turn(90f), 1.0f, 0.8f, 3, style.wood);
            if (!bare) k.TableLamp(X(-h + 0.22f), 0.8f, wall + 0.6f, style.pillow, style.shade);
            FrontWindow(-h, door - 0.7f, door);
            // The bedroom: the bed under the wallpaper, a wardrobe across.
            Sleeping(-h + 0.01f, back + 1.45f, 90f, bath + h > 3f ? 1.4f : 1.0f, false);
            if (!bare) k.Wardrobe(X(bath - 0.05f), 0f, back + 0.75f, Turn(270f), 1.1f, style.wood);
            BackWindow(-h + (bath + h) * 0.55f, back);
            Lamp((-h + bath) * 0.5f, back + 2f, 0);
            Bathroom(bath + 0.05f, h, back, wall - 0.05f);
        }

        private void Hallway(float hall, float h, float door, float end)
        {
            Look tiles = random.Next(2) == 0 ? new Look(190, 184, 172, RoomSkin.FloorTiles) : new Look(150, 132, 118, RoomSkin.FloorTiles);
            Ground(hall + 0.05f, h, end + 0.05f, -1.2f, tiles);
            if (!bare) k.Coats(X(h), 0f, -2.6f, Turn(270f), 4, random.Next(99));
            if (!bare) k.Shoes(X(h - 0.22f), 0f, -2.3f, Turn(262f), new Look(96, 70, 52));
            if (!bare) k.Shoes(X(h - 0.24f), 0f, -2.7f, Turn(275f), style.pillow);
            if (!bare) k.Shoes(X(h - 0.22f), 0f, -3.1f, Turn(268f), RoomKit.Black);
            if (!bare) k.Mirror(X(hall + 0.05f), 0.9f, -3.2f, Turn(90f), 0.5f, 1.0f);
            Lamp(door, -2.6f, 0);
            k.FloorAgain();
        }

        private void FrontWindow(float u0, float u1, float door)
        {
            float w = Mathf.Min(1.8f, u1 - u0 - 1.1f);
            if (w > 0.7f)
            {
                k.Window(X((u0 + u1) * 0.5f), 0.7f, -In, w, 1.6f, false, -1f, true, style.cloth);
                k.Radiator(X((u0 + u1) * 0.5f), 0f, -In, 180f, w * 0.8f);
            }
        }

        private void BackWindow(float u, float back)
        {
            k.Window(X(u), 0.95f, back, 1.3f, 1.25f, false, 1f, random.Next(3) > 0, style.cloth, true);
        }
    }
}
