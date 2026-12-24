using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Every shop its own face: the ceiling, the lower wall and the lamps go by the seed, the signs, posters and things on the floor by what it sells.
    /// </summary>
    public static partial class WorkRooms
    {
        private static void ShopDecor(RoomKit k, IslandBuilding b, float half, float back, float top, float side, Look wood, Look accent)
        {
            float free = -side;
            float counterWall = side > 0f ? 270f : 90f;
            float freeWall = side > 0f ? 90f : 270f;
            Look beam = b.seed % 3 == 0 ? new Look(232, 226, 210, RoomSkin.Plaster) : new Look(116, 78, 54, RoomSkin.WoodGrain);
            if (b.seed % 2 == 0)
            {
                k.Coffers(-half, half, back, -In, top, 3, 4, beam, 0.12f);
            }
            else
            {
                for (float z = -1.6f; z > back + 0.8f; z -= 1.7f)
                {
                    k.Box(-half, half, top - 0.15f, top, z - 0.08f, z + 0.08f, beam, false, Faces.Top | Faces.Left | Faces.Right);
                }
            }
            // Boards on the lower wall with a rail; the shelves stand in front of them.
            Look lower = b.seed % 4 < 2 ? new Look(226, 220, 204, RoomSkin.Boards) : new Look(accent.Shade(0.85f).colour, RoomSkin.Boards);
            k.Band(-half, half, back, -In, 0.11f, 0.95f, lower);
            k.Band(-half, half, back, -In, 0.95f, 1.0f, wood, 0.035f);
            k.StringLights(new Vector3(-half + 0.1f, top - 0.18f, -0.9f), new Vector3(half - 0.1f, top - 0.18f, -0.9f), 0.2f, 14);
            k.HangingPlant(free * (half - 0.45f), top, -1.3f, 0.55f, b.seed % 7);
            Signs(b.name, out string group, out string offer, out string poster);
            k.HangingSign(free * half * 0.45f, top - 0.12f, -3.2f, 0f, 1.3f, group, accent, 0.3f);
            k.ChalkStand(side * (half - 0.75f), -1.35f, side > 0f ? 215f : 145f, "Vandaag", offer);
            k.Poster(side * (half - 0.012f), 1.2f, back + 5.8f, counterWall, 0.55f, 0.8f, poster, new Look(240, 232, 210), accent.Shade(0.8f), b.seed % 11);
            k.WallSign(free * (half - 0.012f), top - 0.75f, back + 1.5f, freeWall, 1.3f, 0.32f, "Welkom", accent.Shade(0.85f), wood);
            float cx = side * (half - 1.9f);
            // Tape, a bell and a jar on the counter; a runner before it.
            k.Round(cx + side * 1.25f, 1.02f, back + 1.72f, 0.06f, 0.06f, 0.14f, new Look(206, 226, 226), 10);
            k.Round(cx + side * 1.25f, 1.16f, back + 1.72f, 0.065f, 0.05f, 0.03f, wood, 10);
            k.Papers(cx + side * 0.55f, 1.02f, back + 1.95f, 12f);
            k.Rug(cx, 0f, back + 2.75f, 2.6f, 0.8f, accent.Shade(0.75f), wood.Shade(0.9f));
            switch (b.name)
            {
                case "Bakkerij":
                    k.Basket(cx - side * 1.25f, 1.02f, back + 1.8f, 0.4f, 0.34f, new Look(214, 160, 92), 1);
                    BreadTable(k, free * 0.5f, -2.15f, wood);
                    break;
                case "Kleding":
                    k.Dummy(-half + 0.95f, -1.35f, 20f, accent, true);
                    k.Dummy(free * 0.9f, back + 3.1f, 10f, new Look(70, 98, 136, RoomSkin.Fabric), false);
                    k.FloorOn(-0.9f - free * 0.6f, 0.9f - free * 0.6f, back * 0.42f - 0.8f, back * 0.42f + 0.8f, new Look(166, 150, 132, RoomSkin.Carpet));
                    k.FloorAgain();
                    Curtain(k, free * half, back, free, accent);
                    break;
                case "Boekhandel":
                    k.FloorLamp(-1.3f * free, 0f, -1.7f, new Look(236, 214, 160));
                    BookTable(k, free * 0.3f, back * 0.55f, wood, b.seed);
                    break;
                case "Fietsen":
                    k.PinBoard(side * (half - 0.012f), 1.2f, -2.6f, counterWall, 1.4f, 0.9f, 6);
                    ToolWall(k, cx, back, wood);
                    break;
                case "Bloemen":
                    for (int i = 0; i < 4; i++)
                    {
                        k.HangingPlant(-half + 1.2f + i * (half - 1.2f) * 0.66f, top, back + 3.2f - 0.5f * (i % 2), 0.5f + 0.15f * (i % 2), i * 5 + 1);
                    }
                    break;
                case "Speelgoed":
                    Blocks(k, free * 0.4f, -2.1f);
                    break;
                case "Muziek":
                    k.Rug(0f, 0f, -2.3f, 2.2f, 1.7f, new Look(120, 48, 44), new Look(206, 170, 100));
                    Drum(k, free * 0.3f, -2.3f, accent);
                    break;
                case "Schoenen":
                    k.Poster(side * (half - 0.012f), 1.2f, back + 7.2f, counterWall, 0.55f, 0.8f, "Goed voor je voeten", new Look(240, 232, 210), accent, 9);
                    break;
                default:
                    BreadTable(k, free * 0.5f, -2.15f, wood, b.name == "Kaaswinkel" ? new Look(236, 192, 88) : b.name == "Thee en Koffie" ? new Look(120, 78, 52) : new Look(176, 196, 168));
                    break;
            }
        }

        private static void Signs(string name, out string group, out string offer, out string poster)
        {
            switch (name)
            {
                case "Bakkerij": group = "Vers brood"; offer = "Appeltaart"; poster = "Uit eigen oven"; break;
                case "Bloemen": group = "Boeketten"; offer = "Tulpen"; poster = "Zeg het met bloemen"; break;
                case "Boekhandel": group = "Romans"; offer = "Tweede halve prijs"; poster = "Lees meer"; break;
                case "Fietsen": group = "Werkplaats"; offer = "Band plakken"; poster = "Licht aan"; break;
                case "Kleding": group = "Nieuw"; offer = "Truien"; poster = "Winterjassen"; break;
                case "Schoenen": group = "Dames en heren"; offer = "Laarzen"; poster = "Passen mag"; break;
                case "Muziek": group = "Platen"; offer = "Snaren"; poster = "Speel mee"; break;
                case "Kaaswinkel": group = "Oud en jong"; offer = "Proeven mag"; poster = "Van de boer"; break;
                case "Thee en Koffie": group = "Melanges"; offer = "Vers gebrand"; poster = "Kopje rust"; break;
                case "Drogist": group = "Verzorging"; offer = "Zeep"; poster = "Blijf gezond"; break;
                case "Speelgoed": group = "Spellen"; offer = "Blokken"; poster = "Kom spelen"; break;
                default: group = "Huis en tuin"; offer = "Zaden"; poster = "Lente in huis"; break;
            }
        }

        private static void BreadTable(RoomKit k, float x, float z, Look wood, Look? goods = null)
        {
            Look food = goods ?? new Look(210, 154, 88);
            k.Table(x, 0f, z, 1.4f, 0.75f, 0.76f, wood);
            for (int i = 0; i < 3; i++)
            {
                k.Basket(x - 0.44f + i * 0.44f, 0.76f, z + 0.02f, 0.4f, 0.5f, food.Shade(0.9f + 0.1f * i), i * 4);
            }
        }

        private static void BookTable(RoomKit k, float x, float z, Look wood, int seed)
        {
            k.Table(x, 0f, z, 1.5f, 0.9f, 0.74f, wood);
            Look[] covers = { new Look(158, 58, 48), new Look(52, 92, 122), new Look(222, 176, 82), new Look(76, 116, 84), new Look(226, 216, 194) };
            for (int i = 0; i < 8; i++)
            {
                float px = x - 0.55f + i % 4 * 0.36f;
                float pz = z - 0.2f + i / 4 * 0.4f;
                int high = 2 + (i * 5 + seed) % 5;
                for (int l = 0; l < high; l++)
                {
                    float j = 0.012f * ((i + l * 3) % 3 - 1);
                    k.Box(px - 0.08f + j, px + 0.08f + j, 0.74f + l * 0.032f, 0.77f + l * 0.032f, pz - 0.115f, pz + 0.115f, covers[(i + l) % covers.Length], false, Faces.Bottom);
                }
            }
        }

        private static void Curtain(RoomKit k, float wallX, float back, float free, Look accent)
        {
            // A fitting room in the corner.
            Look cloth = new Look(accent.Shade(0.8f).colour, RoomSkin.Fabric);
            float x0 = Mathf.Min(wallX, wallX - free * 1.1f);
            for (int i = 0; i < 12; i++)
            {
                k.Box(x0 + i * 0.092f, x0 + i * 0.092f + 0.085f, 0.12f, 2.05f, back + 1.05f + 0.025f * (i % 2), back + 1.09f + 0.025f * (i % 2), i % 2 == 0 ? cloth : cloth.Shade(0.88f), false, Faces.Bottom);
            }
            k.Box(x0, x0 + 1.1f, 2.05f, 2.08f, back + 1.06f, back + 1.09f, RoomKit.Chrome);
            float inner = wallX - free * 1.1f;
            k.Box(inner - 0.03f, inner + 0.03f, 0f, 2.1f, back, back + 1.1f, RoomKit.White, true, Faces.Bottom);
            k.Block(x0, x0 + 1.1f, 0f, 2.05f, back + 1.04f, back + 1.12f);
        }

        private static void ToolWall(RoomKit k, float x, float back, Look wood)
        {
            k.Begin(x + (x > 0f ? -2.35f : 2.35f), 1.1f, back, 0f);
            k.Box(-0.65f, 0.65f, 0f, 1.0f, 0f, 0.03f, wood, false, Faces.Back);
            for (int i = 0; i < 9; i++)
            {
                float tx = -0.52f + i * 0.13f;
                float high = 0.18f + 0.05f * (i % 4);
                k.Box(tx - 0.012f, tx + 0.012f, 0.62f - high, 0.66f, 0.03f, 0.05f, i % 2 == 0 ? RoomKit.Chrome : new Look(200, 60, 44), false, Faces.Back);
                k.Box(tx - 0.03f, tx + 0.03f, 0.62f, 0.72f, 0.03f, 0.05f, RoomKit.Steel, false, Faces.Back);
            }
            k.End();
        }

        private static void Blocks(RoomKit k, float x, float z)
        {
            k.FloorOn(x - 0.9f, x + 0.9f, z - 0.7f, z + 0.7f, new Look(94, 150, 170, RoomSkin.Carpet));
            Look[] colours = { new Look(214, 68, 56), new Look(238, 186, 62), new Look(72, 136, 190), new Look(88, 160, 92) };
            for (int i = 0; i < 10; i++)
            {
                int level = i < 5 ? 0 : i < 8 ? 1 : 2;
                float at = i < 5 ? i : i < 8 ? i - 4f : i - 6.5f;
                float px = x - 0.42f + at * 0.21f;
                k.Box(px - 0.1f, px + 0.1f, 0.02f + level * 0.2f, 0.22f + level * 0.2f, z - 0.1f, z + 0.1f, colours[(i * 3 + 1) % 4], false, Faces.Bottom);
            }
            k.Block(x - 0.52f, x + 0.52f, 0f, 0.6f, z - 0.1f, z + 0.1f);
            // A bear that watches it.
            Look fur = new Look(166, 116, 70, RoomSkin.Carpet);
            k.Round(x + 0.68f, 0.02f, z + 0.25f, 0.1f, 0.14f, 0.14f, fur, 10, false);
            k.Round(x + 0.68f, 0.16f, z + 0.25f, 0.14f, 0.07f, 0.12f, fur, 10);
            k.Round(x + 0.68f, 0.28f, z + 0.25f, 0.07f, 0.1f, 0.08f, fur, 10, false);
            k.Round(x + 0.68f, 0.36f, z + 0.25f, 0.1f, 0.04f, 0.09f, fur, 10);
            k.FloorAgain();
        }

        private static void Drum(RoomKit k, float x, float z, Look accent)
        {
            k.Round(x, 0.012f, z, 0.26f, 0.26f, 0.42f, accent, 16);
            k.Round(x, 0.43f, z, 0.27f, 0.27f, 0.03f, RoomKit.Chrome, 16);
            k.Round(x + 0.5f, 0.5f, z - 0.05f, 0.17f, 0.17f, 0.16f, accent, 14);
            k.Round(x + 0.5f, 0.012f, z - 0.05f, 0.02f, 0.02f, 0.5f, RoomKit.Chrome, 6, false);
            k.Round(x - 0.48f, 0.012f, z - 0.1f, 0.012f, 0.012f, 0.95f, RoomKit.Chrome, 6, false);
            k.Round(x - 0.48f, 0.95f, z - 0.1f, 0.24f, 0.03f, 0.03f, RoomKit.Brass, 16);
            k.Block(x - 0.3f, x + 0.65f, 0f, 0.7f, z - 0.27f, z + 0.27f);
        }

        /// <summary>A shop to rent: beams, boards and lamps, but the floor stays free for what the owner puts there.</summary>
        private static void EmptyShopDecor(RoomKit k, float half, float back, float top)
        {
            for (float z = -1.6f; z > back + 0.8f; z -= 1.7f)
            {
                k.Box(-half, half, top - 0.15f, top, z - 0.08f, z + 0.08f, new Look(116, 78, 54, RoomSkin.WoodGrain), false, Faces.Top | Faces.Left | Faces.Right);
            }
            k.Band(-half, half, back, -In, 0.11f, 0.95f, new Look(214, 212, 196, RoomSkin.Boards));
            k.Band(-half, half, back, -In, 0.95f, 1.0f, RoomKit.Oak, 0.03f);
            k.StringLights(new Vector3(-half + 0.1f, top - 0.18f, -0.9f), new Vector3(half - 0.1f, top - 0.18f, -0.9f), 0.2f, 14);
            k.HangingPlant(-half + 0.4f, top, -1.3f, 0.5f, 2);
            k.HangingPlant(half - 0.4f, top, -1.3f, 0.5f, 5);
        }
    }
}
