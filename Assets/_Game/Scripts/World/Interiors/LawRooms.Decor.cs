using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The police station as a busy, tidy workplace; the prison as an old, worn building with pipes, bars and painted brick.</summary>
    public static partial class LawRooms
    {
        private static readonly Look Navy = new Look(40, 66, 112);
        private static readonly Look Orange = new Look(232, 116, 40);
        private static readonly Look Yellow = new Look(226, 182, 54);

        /// <summary>A painted band with a thin line above it on one wall face.</summary>
        private static void Stripe(RoomKit k, float x, float z, float turn, float length, float y)
        {
            k.Begin(x, y, z, turn);
            k.Box(0f, length, 0f, 0.2f, 0f, 0.006f, Navy, false, Faces.Back);
            k.Box(0f, length, 0.23f, 0.27f, 0f, 0.006f, Orange, false, Faces.Back);
            k.End();
        }

        private static void StationDecor(RoomKit k, float half, float back, float top)
        {
            // The lobby.
            Stripe(k, -WingX + 0.075f, -0.05f, 90f, 6.1f, 1.02f);
            Stripe(k, WingX - 0.075f, -6.1f, 270f, 6.1f, 1.02f);
            k.Vending(-WingX + 0.075f, -5.55f, 90f, Navy, 2);
            k.WaterCooler(WingX - 0.075f, -5.3f, 270f);
            k.LeafletRack(2.6f, -In, 180f, 2);
            k.mesh.Text("Aangifte", new Vector3(-1.4f, 0.62f, DeskZ + 0.4f), 0f, new Vector2(1.3f, 0.2f), Light);
            k.mesh.Text("Verloren voorwerpen", new Vector3(3.2f, 0.62f, DeskZ + 0.4f), 0f, new Vector2(2.2f, 0.2f), Light);
            k.Poster(-WingX + 0.075f, 1.4f, -3.7f, 90f, 0.6f, 0.85f, "Gezocht", new Look(240, 236, 222), new Look(60, 62, 70), 2);
            k.Poster(-WingX + 0.075f, 1.4f, -1.0f, 90f, 0.6f, 0.85f, "Bel 112", new Look(240, 236, 222), new Look(196, 52, 44), 5);
            k.Poster(WingX - 0.075f, 1.4f, -4.1f, 270f, 0.6f, 0.85f, "Fiets op slot", new Look(240, 236, 222), new Look(66, 122, 96), 7);
            k.Extinguisher(-2.0f, -In, 180f);
            k.Watcher(-WingX + 0.08f, top - 0.3f, -0.4f, 135f);
            k.Watcher(WingX - 0.08f, top - 0.3f, -5.9f, 315f);
            for (int i = 0; i < 3; i++)
            {
                k.FloorLine(-1.9f + i * 2.2f, -0.5f + i * 2.2f, -4.95f, -4.88f, Yellow);
            }
            // The office: a board with a case, radios, trays, a flag and coats.
            Stripe(k, -WingX + 0.075f, -8.2f, 90f, 3.6f, 1.02f);
            Stripe(k, WingX - 0.075f, -17.5f, 270f, 6.6f, 1.02f);
            CaseBoard(k, WingX - 0.075f, 1.25f, -12.6f, 270f);
            k.WallSign(0f, 2.98f, back, 0f, 1.7f, 0.3f, "Meldkamer", Navy, RoomKit.Steel);
            RadioDesk(k, -3.1f, back);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -2.4f : 2.4f;
                float z = i < 2 ? -10.4f : -14.4f;
                k.Box(x + 0.46f, x + 0.76f, 0.76f, 0.79f, z - 0.2f, z + 0.18f, RoomKit.Black);
                k.Papers(x + 0.61f, 0.79f, z, i * 13f);
                k.Books(x - 0.7f, 0.76f, z, 180f, 3 + i % 2, 30 + i);
                k.Mug(x - 0.34f, 0.76f, z + 0.2f, i % 2 == 0 ? Navy : RoomKit.White);
            }
            k.Rug(0f, 0f, -12.4f, 3.2f, 2.4f, new Look(56, 78, 112), new Look(160, 170, 184));
            k.Plant(WingX - 0.5f, 0f, -11.2f, 1.1f);
            k.Coats(WingX - 0.075f, 0f, -14.8f, 270f, 4, 9);
            k.Extinguisher(-WingX + 0.075f, -9.0f, 90f);
            // The briefing room: a map, a lectern and the photos of the teams.
            k.FloorOn(-half, -WingX - 0.075f, -9.12f, -In, new Look(96, 112, 134, RoomSkin.Carpet));
            k.FloorAgain();
            k.PictureAt(-WingX - 0.075f, 1.75f, -3.0f, 270f, 1.7f, 1.1f, new Look(118, 156, 104), new Look(160, 200, 220));
            k.PinBoard(-WingX - 0.075f, 1.2f, -5.2f, 270f, 1.5f, 1.0f, 8);
            k.Television(-9.9f, 0f, -9.12f, 0f, 1.2f, RoomKit.Oak);
            k.Clock(-half + 0.004f, 2.6f, -4.8f, 90f);
            k.Extinguisher(-WingX - 0.075f, -1.2f, 270f);
            // The locker room gets tiles, towels on hooks and a row of helmets.
            k.FloorOn(-half + 0.5f, -WingX - 0.075f, back + 0.5f, -9.28f, new Look(176, 190, 196, RoomSkin.HexTiles));
            k.FloorAgain();
            k.Coats(-WingX - 0.075f, 0f, -13.3f, 270f, 5, 3);
            k.WallSign(-WingX - 0.075f, 2.2f, -13.3f, 270f, 1.2f, 0.22f, "Uniformen", Navy, RoomKit.Steel);
            for (int i = 0; i < 8; i++)
            {
                float z = -10.7f - i * 0.42f;
                k.Round(-half + 0.25f, 1.9f, z, 0.13f, 0.11f, 0.06f, RoomKit.White, 10, false);
                k.Round(-half + 0.25f, 1.96f, z, 0.11f, 0.03f, 0.09f, RoomKit.White, 10);
                k.Box(-half + 0.35f, -half + 0.385f, 1.92f, 1.97f, z - 0.07f, z + 0.07f, Navy);
            }
            // The interview room: sound panels, a recorder and one hard lamp.
            for (int i = 0; i < 6; i++)
            {
                float x = 6.0f + i * 1.55f;
                k.Box(x, x + 1.35f, 1.0f, 2.3f, -8.63f, -8.59f, i % 2 == 0 ? new Look(92, 102, 116, RoomSkin.Carpet) : new Look(116, 126, 138, RoomSkin.Carpet), false, Faces.Back);
            }
            k.Box(10.1f, 10.45f, 0.76f, 0.84f, -4.2f, -3.95f, RoomKit.Black);
            k.Glow(10.14f, 10.18f, 0.84f, 0.845f, -4.1f, -4.06f, new Look(230, 60, 50));
            k.Pendant(9.8f, top, -4.4f, 0.9f, RoomKit.Black);
            k.Watcher(WingX + 0.08f, top - 0.35f, -8.3f, 45f);
            k.Mug(9.2f, 0.76f, -4.1f, RoomKit.White);
            // The corridor to the cells: a grey-green lower wall, warning lines and a hatch in every door frame.
            Look paint = new Look(112, 132, 126, RoomSkin.Plaster);
            k.Box(WingX + 0.07f, WingX + 0.078f, 0.1f, 1.25f, back, -10.8f, paint, false, Faces.Left);
            k.Box(half - 0.008f, half, 0.1f, 1.25f, back, -8.8f, paint, false, Faces.Right);
            for (int i = 0; i < CellZ.Length; i++)
            {
                k.FloorLine(CellX - 0.62f, CellX - 0.55f, CellZ[i] - 0.6f, CellZ[i] + 0.6f, Yellow);
                Tally(k, half - 0.009f, 1.42f, CellZ[i] - 0.9f, 270f, 9 + i * 6);
                k.Pipe(new Vector3(CellX + 0.15f, top - 0.16f, CellZ[i] - 1.7f), 3.4f, true, 0.05f, RoomKit.Steel);
            }
            k.Extinguisher(WingX + 0.075f, -11.5f, 90f);
            k.Watcher(CellX - 0.11f, top - 0.3f, back + 0.4f, 300f);
            k.WallSign(WingX + 0.075f, 2.2f, -13.4f, 90f, 1.3f, 0.24f, "Cellenblok", Navy, RoomKit.Steel);
        }

        /// <summary>Photos and notes joined by red thread.</summary>
        private static void CaseBoard(RoomKit k, float x, float y, float z, float turn)
        {
            k.Begin(x, y, z, turn);
            k.Box(-1.1f, 1.1f, 0f, 1.15f, 0f, 0.03f, new Look(198, 154, 104, RoomSkin.Carpet), false, Faces.Back);
            k.Box(-1.14f, 1.14f, -0.04f, 0f, 0f, 0.045f, RoomKit.Oak, false, Faces.Back);
            k.Box(-1.14f, 1.14f, 1.15f, 1.19f, 0f, 0.045f, RoomKit.Oak, false, Faces.Back);
            for (int i = 0; i < 9; i++)
            {
                float px = -0.85f + i % 5 * 0.42f + (i > 4 ? 0.2f : 0f);
                float py = i > 4 ? 0.2f : 0.7f + 0.06f * (i % 2);
                k.Box(px - 0.1f, px + 0.1f, py, py + 0.26f, 0.03f, 0.036f, RoomKit.White, false, Faces.Back);
                k.Box(px - 0.08f, px + 0.08f, py + 0.07f, py + 0.24f, 0.036f, 0.038f, new Look((byte)(90 + i * 12), (byte)(110 + i * 5), 128), false, Faces.Back);
                k.Box(px - 0.012f, px + 0.012f, py + 0.24f, py + 0.264f, 0.036f, 0.05f, new Look(206, 44, 40), false, Faces.Back);
                if (i < 4)
                {
                    k.Box(px, px + 0.42f, py + 0.249f, py + 0.255f, 0.044f, 0.047f, new Look(206, 44, 40), false, Faces.Back);
                }
            }
            k.End();
        }

        private static void RadioDesk(RoomKit k, float x, float back)
        {
            k.Begin(x, 0f, back, 0f);
            k.Shadow(-0.55f, 0.55f, 0.06f, 0.6f);
            k.Box(-0.6f, 0.6f, 0.7f, 0.74f, 0f, 0.65f, RoomKit.Oak);
            k.Box(-0.58f, -0.54f, 0f, 0.7f, 0.04f, 0.6f, RoomKit.Steel, false, Faces.Bottom);
            k.Box(0.54f, 0.58f, 0f, 0.7f, 0.04f, 0.6f, RoomKit.Steel, false, Faces.Bottom);
            k.Box(-0.5f, 0.5f, 0.74f, 1.12f, 0.05f, 0.3f, RoomKit.Black, false, Faces.Bottom);
            for (int i = 0; i < 4; i++)
            {
                k.Glow(-0.44f + i * 0.24f, -0.26f + i * 0.24f, 0.98f, 1.06f, 0.3f, 0.303f, i % 2 == 0 ? new Look(120, 220, 150) : new Look(240, 180, 80));
                k.Round(-0.35f + i * 0.24f, 0.8f, 0.31f, 0.025f, 0.025f, 0.03f, RoomKit.Chrome, 8);
            }
            k.Round(0.4f, 0.74f, 0.46f, 0.05f, 0.04f, 0.02f, RoomKit.Black, 8);
            k.Round(0.4f, 0.76f, 0.46f, 0.006f, 0.006f, 0.22f, RoomKit.Black, 5, false);
            k.Round(0.4f, 0.98f, 0.46f, 0.02f, 0.02f, 0.05f, RoomKit.Steel, 6);
            k.Block(-0.6f, 0.6f, 0f, 1.12f, 0f, 0.65f);
            k.End();
        }

        /// <summary>Days counted on the wall of a cell.</summary>
        private static void Tally(RoomKit k, float x, float y, float z, float turn, int days)
        {
            k.Begin(x, y, z, turn);
            Look scratch = new Look(92, 96, 96);
            for (int i = 0; i < days; i++)
            {
                int group = i / 5;
                float px = group % 4 * 0.2f;
                float py = -(group / 4) * 0.17f;
                if (i % 5 < 4)
                {
                    k.Box(px + i % 5 * 0.03f, px + i % 5 * 0.03f + 0.007f, py, py + 0.12f, 0f, 0.003f, scratch, false, Faces.Back);
                }
                else
                {
                    k.Box(px - 0.015f, px + 0.11f, py + 0.055f, py + 0.062f, 0.003f, 0.005f, scratch, false, Faces.Back);
                }
            }
            k.End();
        }

        private static void JailDecor(RoomKit k, float half, float back, float top, Look green, Look steel)
        {
            Look rust = new Look(150, 92, 66, RoomSkin.Metal);
            Look paint = new Look(108, 138, 122, RoomSkin.Plaster);
            // Reception: a barrier, notices, lockers for visitors and a metal detector.
            k.WallSign(3.9f, 1.5f, WallZ + 0.1f, 0f, 1.6f, 0.9f, "Geen telefoons", new Look(196, 62, 48), RoomKit.White);
            k.Poster(-7.93f, 1.35f, -5.6f, 90f, 0.6f, 0.85f, "Bezoekuren", new Look(238, 236, 224), new Look(70, 100, 116), 4);
            k.Poster(-1.6f, 1.35f, WallZ + 0.1f, 0f, 0.6f, 0.85f, "Huisregels", new Look(238, 236, 224), new Look(120, 70, 60), 6);
            Gate(k, -6f, -5.4f, steel);
            k.WaterCooler(-3.4f, -In, 180f);
            k.Extinguisher(2.2f, -In, 180f);
            k.Watcher(7.92f, top - 0.4f, -0.4f, 225f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 7.93f - 0.004f, s * 7.93f + 0.004f, 0.1f, 1.2f, WallZ + 0.1f, s < 0 ? -In : -4.3f, paint, false, Faces.Top | Faces.Bottom);
                k.Pipe(new Vector3(s * 5f, top - 0.2f, back), -back - 0.3f, true, 0.08f, rust);
                k.Pipe(new Vector3(s * 5.25f, top - 0.16f, back), -back - 0.3f, true, 0.045f, RoomKit.Steel);
            }
            k.Pipe(new Vector3(-half, top - 0.34f, -13.6f), half * 2f, false, 0.11f, new Look(176, 184, 184, RoomSkin.Metal));
            // The day room: painted lower walls, lines to stand behind, columns, bars in front of the cells' windows on the room.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (BlockX - 0.104f);
                for (int i = 0; i < 3; i++)
                {
                    float z0 = i == 0 ? BlockZ[0] + 0.62f : i == 1 ? BlockZ[1] + 0.62f : -17.5f;
                    float z1 = i == 0 ? WallZ - 0.12f : i == 1 ? BlockZ[0] - 0.62f : BlockZ[1] - 0.62f;
                    k.Box(x - 0.004f, x + 0.004f, 0.1f, 1.25f, z0, z1, paint, false, Faces.Top | Faces.Bottom);
                    k.Box(x - 0.005f, x + 0.005f, 1.25f, 1.3f, z0, z1, Yellow, false, Faces.Top | Faces.Bottom);
                }
                for (int i = 0; i < 2; i++)
                {
                    k.FloorLine(s < 0 ? -BlockX + 0.75f : BlockX - 0.83f, s < 0 ? -BlockX + 0.83f : BlockX - 0.75f, BlockZ[i] - 0.75f, BlockZ[i] + 0.75f, Yellow);
                }
                k.Column(s * 7.4f, -16.6f, top, 0.22f, new Look(196, 200, 192, RoomSkin.Concrete), paint);
                k.Column(s * 7.4f, -9.4f, top, 0.22f, new Look(196, 200, 192, RoomSkin.Concrete), paint);
            }
            for (int i = 0; i < 4; i++)
            {
                k.HangingSign(-9f + i * 6f, top, -8.6f, 0f, 1.2f, i == 0 ? "Blok A" : i == 1 ? "Dagzaal" : i == 2 ? "Bibliotheek" : "Blok B", green.Shade(0.6f), 0.55f);
            }
            for (int i = 0; i < 3; i++)
            {
                k.WallPhone(-9.7f + i * 0.8f, 1.35f, WallZ - 0.1f, 180f);
            }
            k.WallSign(-8.9f, 2.0f, WallZ - 0.1f, 180f, 1.4f, 0.24f, "5 minuten bellen", new Look(60, 84, 98), RoomKit.Steel);
            k.PinBoard(1.6f, 1.25f, WallZ - 0.1f, 180f, 1.8f, 1.0f, 14);
            k.WallSign(-2.2f, 1.6f, WallZ - 0.1f, 180f, 1.9f, 0.5f, "Dagindeling", new Look(60, 84, 98), RoomKit.Steel);
            // More steel tables with round seats, all bolted down.
            for (int i = 0; i < 2; i++)
            {
                SteelTable(k, 1.9f + i * 3.4f, -19.0f, i);
            }
            Weights(k, 9.6f, -18.9f);
            Laundry(k, -10.9f, -17.0f);
            k.Rug(5.6f, 0f, -13.2f, 3.0f, 2.2f, new Look(94, 112, 120), new Look(150, 158, 156));
            k.Armchair(8.0f, 0f, -12.6f, 235f, new Look(96, 74, 58, RoomSkin.Leather), new Look(84, 110, 124, RoomSkin.Fabric));
            k.Mug(-1.8f, 0.75f, -12.3f, RoomKit.White);
            k.Papers(-5.9f, 0.75f, -12.3f, 24f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Bench(s * 4.4f, 0f, back + 0.05f, 0f, 2.0f, RoomKit.Oak);
                k.Watcher(s * (BlockX - 0.12f), top - 0.4f, -17.2f, s < 0 ? 45f : 315f);
                Tally(k, s * (half - 0.005f), 1.5f, -9.2f, s < 0 ? 90f : 270f, 23);
                Tally(k, s * (half - 0.005f), 1.5f, -14.4f, s < 0 ? 90f : 270f, 14);
            }
            k.Extinguisher(-1.6f, back + 0.03f, 0f);
        }

        private static void Gate(RoomKit k, float x, float z, Look steel)
        {
            k.Box(x - 0.62f, x - 0.5f, 0f, 2.15f, z - 0.2f, z + 0.2f, steel, true, Faces.Bottom);
            k.Box(x + 0.5f, x + 0.62f, 0f, 2.15f, z - 0.2f, z + 0.2f, steel, true, Faces.Bottom);
            k.Box(x - 0.62f, x + 0.62f, 2.15f, 2.3f, z - 0.2f, z + 0.2f, steel, true);
            k.Glow(x - 0.12f, x + 0.12f, 2.19f, 2.25f, z + 0.2f, z + 0.204f, new Look(110, 230, 130));
        }

        private static void SteelTable(RoomKit k, float x, float z, int seed)
        {
            k.Begin(x, 0f, z, 0f);
            k.Shadow(-0.35f, 0.35f, -0.35f, 0.35f, 0.3f);
            k.Round(0f, 0f, 0f, 0.16f, 0.06f, 0.72f, RoomKit.Steel, 10, false);
            k.Box(-0.5f, 0.5f, 0.72f, 0.76f, -0.5f, 0.5f, RoomKit.Steel);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                float sx = Mathf.Cos(a) * 0.8f;
                float sz = Mathf.Sin(a) * 0.8f;
                k.Box(Mathf.Min(0f, sx) - 0.025f, Mathf.Max(0f, sx) + 0.025f, 0.3f, 0.35f, Mathf.Min(0f, sz) - 0.025f, Mathf.Max(0f, sz) + 0.025f, RoomKit.Steel);
                k.Round(sx, 0.35f, sz, 0.03f, 0.17f, 0.1f, RoomKit.Steel.Shade(0.9f), 12);
                k.Block(sx - 0.15f, sx + 0.15f, 0f, 0.45f, sz - 0.15f, sz + 0.15f);
            }
            if (seed == 0)
            {
                // A draughts board.
                for (int i = 0; i < 16; i++)
                {
                    float bx = -0.2f + i % 4 * 0.1f;
                    float bz = -0.2f + i / 4 * 0.1f;
                    k.Box(bx, bx + 0.1f, 0.76f, 0.766f, bz, bz + 0.1f, (i + i / 4) % 2 == 0 ? RoomKit.White : RoomKit.DarkWood, false, Faces.Bottom);
                }
            }
            k.Block(-0.5f, 0.5f, 0f, 0.76f, -0.5f, 0.5f);
            k.End();
        }

        private static void Weights(RoomKit k, float x, float z)
        {
            k.FloorOn(x - 1.3f, x + 1.3f, z - 1.2f, z + 1.2f, new Look(62, 66, 70, RoomSkin.Leather));
            k.Begin(x, 0f, z, 0f);
            k.Shadow(-0.16f, 0.16f, -0.65f, 0.55f);
            k.Soft(-0.15f, 0.15f, 0.36f, 0.45f, -0.7f, 0.55f, 0.03f, new Look(120, 44, 38, RoomSkin.Leather));
            k.Box(-0.13f, 0.13f, 0f, 0.36f, -0.6f, -0.54f, RoomKit.Black, false, Faces.Bottom);
            k.Box(-0.13f, 0.13f, 0f, 0.36f, 0.4f, 0.46f, RoomKit.Black, false, Faces.Bottom);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.42f - 0.03f, s * 0.42f + 0.03f, 0f, 1.0f, -0.62f, -0.56f, RoomKit.Black, false, Faces.Bottom);
                for (int i = 0; i < 2; i++)
                {
                    float px = s * (0.66f + i * 0.06f);
                    float r = 0.2f - i * 0.05f;
                    k.Box(px - 0.02f, px + 0.02f, 1.02f - r, 1.02f + r, -0.59f - r * 0.6f, -0.59f + r * 0.6f, RoomKit.Black);
                    k.Box(px - 0.02f, px + 0.02f, 1.02f - r * 0.6f, 1.02f + r * 0.6f, -0.59f - r, -0.59f + r, RoomKit.Black);
                }
            }
            k.Box(-0.85f, 0.85f, 1.005f, 1.035f, -0.605f, -0.575f, RoomKit.Chrome);
            k.Block(-0.45f, 0.45f, 0f, 1.0f, -0.7f, 0.55f);
            k.End();
            k.FloorAgain();
        }

        private static void Laundry(RoomKit k, float x, float z)
        {
            k.Begin(x, 0f, z, 12f);
            k.Shadow(-0.35f, 0.35f, -0.25f, 0.25f);
            k.Box(-0.4f, 0.4f, 0.15f, 0.85f, -0.28f, 0.28f, new Look(196, 200, 190, RoomSkin.Fabric), false, Faces.Bottom | Faces.Top);
            k.Box(-0.43f, 0.43f, 0.83f, 0.88f, -0.31f, 0.31f, RoomKit.Steel, false, Faces.Bottom | Faces.Top);
            for (int i = 0; i < 5; i++)
            {
                k.Soft(-0.36f + i * 0.13f, -0.16f + i * 0.13f, 0.68f, 0.9f + 0.05f * (i % 3), -0.24f, 0.24f, 0.07f, i % 2 == 0 ? new Look(210, 126, 60, RoomSkin.Fabric) : RoomKit.White);
            }
            k.Block(-0.4f, 0.4f, 0f, 0.9f, -0.28f, 0.28f);
            k.End();
        }
    }
}
