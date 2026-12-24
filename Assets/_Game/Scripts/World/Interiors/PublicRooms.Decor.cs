using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What makes the town hall stately, the bank rich and the cafe cosy. The ways from the doors to the counters stay free.</summary>
    public static partial class PublicRooms
    {
        private static readonly Look Gilt = new Look(206, 170, 96, RoomSkin.Metal);
        private static readonly Look Stone = new Look(232, 226, 212, RoomSkin.Marble);

        private static void HallDecor(RoomKit k, float half, float back, float top, float east)
        {
            Look beam = new Look(236, 226, 204, RoomSkin.Plaster);
            Look damask = new Look(158, 62, 54, RoomSkin.Damask);
            Look green = new Look(112, 134, 110, RoomSkin.Damask);
            k.Coffers(-half, east, back, -In, top, 4, 2, beam, 0.22f);
            k.Column(-4.2f, -6.0f, top - 0.2f, 0.2f, Stone, Gilt);
            k.Column(2.75f, -6.1f, top - 0.2f, 0.2f, Stone, Gilt);
            for (int i = 0; i < 5; i++)
            {
                float x = -half + 3.15f + i * 3.3f;
                if (Mathf.Abs(x) > 1.6f && x < east)
                {
                    k.Pilaster(x, -In, 180f, top - 0.2f, 0.34f, Stone, Gilt);
                }
            }
            // Fields of damask with old mayors and views of the town.
            for (int i = 0; i < 4; i++)
            {
                float x = -12.8f + i * 2.45f;
                k.Framed(x, 1.2f, back, 0f, 1.95f, 1.15f, i % 2 == 0 ? damask : green, Gilt);
            }
            k.PictureAt(-12.8f, 1.78f, back + 0.01f, 0f, 0.62f, 0.8f, new Look(66, 54, 50), new Look(188, 160, 122));
            k.PictureAt(-10.35f, 1.78f, back + 0.01f, 0f, 1.2f, 0.75f, new Look(84, 120, 78), new Look(168, 202, 222));
            k.PictureAt(-7.9f, 1.78f, back + 0.01f, 0f, 0.62f, 0.8f, new Look(48, 60, 78), new Look(196, 172, 140));
            k.PictureAt(-5.45f, 1.78f, back + 0.01f, 0f, 1.2f, 0.75f, new Look(70, 110, 140), new Look(214, 206, 180));
            k.Framed(-3.0f, 1.2f, back, 0f, 1.3f, 1.6f, damask, Gilt);
            Crest(k, -3.0f, 1.45f, back + 0.012f);
            Flag(k, -2.15f, back + 0.45f);
            // The model of the town under glass, in the middle of the west half.
            TownModel(k, -9.4f, -2.75f);
            k.LeafletRack(2.45f, -In, 180f, 1);
            k.HangingSign(-8.9f, top - 0.2f, -5.2f, 0f, 2.2f, "Burgerzaken", new Look(50, 92, 138), 0.25f);
            k.HangingSign(0f, top - 0.2f, -5.4f, 0f, 1.9f, "Informatie", new Look(50, 92, 138), 0.25f);
            k.WaterCooler(-half + 0.02f, -6.1f, 90f);
            k.Papers(-1.7f, 1.08f, -6.1f, 30f);
            k.Books(1.5f, 1.08f, -6.3f, 180f, 4, 8);
            k.TableLamp(-1.65f, 1.08f, -6.4f, Gilt, new Look(70, 120, 92));
            k.Rug(-9.4f, 0f, -2.75f, 2.9f, 1.9f, new Look(58, 92, 118), new Look(206, 170, 100));
        }

        /// <summary>The arms of the town: a shield with a wave and a tree under a crown.</summary>
        private static void Crest(RoomKit k, float x, float y, float z)
        {
            k.Begin(x, y, z, 0f);
            Look blue = new Look(48, 88, 150);
            k.Box(-0.36f, 0.36f, 0.3f, 0.95f, 0f, 0.05f, Gilt, false, Faces.Back);
            k.Box(-0.26f, 0.26f, 0.12f, 0.3f, 0f, 0.05f, Gilt, false, Faces.Back);
            k.Box(-0.12f, 0.12f, 0.02f, 0.12f, 0f, 0.05f, Gilt, false, Faces.Back);
            k.Box(-0.32f, 0.32f, 0.34f, 0.91f, 0.05f, 0.06f, blue, false, Faces.Back);
            k.Box(-0.22f, 0.22f, 0.16f, 0.34f, 0.05f, 0.06f, blue, false, Faces.Back);
            for (int i = 0; i < 6; i++)
            {
                k.Box(-0.3f + i * 0.1f, -0.2f + i * 0.1f, 0.38f + 0.03f * (i % 2), 0.44f + 0.03f * (i % 2), 0.06f, 0.07f, RoomKit.White, false, Faces.Back);
            }
            k.Box(-0.03f, 0.03f, 0.5f, 0.7f, 0.06f, 0.075f, Gilt, false, Faces.Back);
            k.Box(-0.16f, 0.16f, 0.64f, 0.8f, 0.06f, 0.08f, new Look(84, 150, 84), false, Faces.Back);
            k.Box(-0.1f, 0.1f, 0.8f, 0.87f, 0.06f, 0.08f, new Look(84, 150, 84), false, Faces.Back);
            for (int i = 0; i < 5; i++)
            {
                k.Box(-0.3f + i * 0.14f, -0.26f + i * 0.14f, 1.0f, 1.14f, 0f, 0.05f, Gilt, false, Faces.Back);
            }
            k.Box(-0.32f, 0.32f, 0.98f, 1.04f, 0f, 0.05f, Gilt, false, Faces.Back);
            k.End();
        }

        private static void TownModel(RoomKit k, float x, float z)
        {
            k.Begin(x, 0f, z, 0f);
            k.Shadow(-0.8f, 0.8f, -0.42f, 0.42f);
            k.Box(-0.85f, 0.85f, 0.1f, 0.8f, -0.45f, 0.45f, new Look(124, 82, 54, RoomSkin.WoodGrain), false, Faces.Bottom);
            k.Box(-0.8f, 0.8f, 0f, 0.1f, -0.4f, 0.4f, RoomKit.Black, false, Faces.Bottom | Faces.Top);
            k.Box(-0.82f, 0.82f, 0.8f, 0.82f, -0.42f, 0.42f, new Look(112, 146, 84), false, Faces.Bottom);
            k.Box(-0.82f, 0.82f, 0.821f, 0.824f, -0.06f, 0.05f, new Look(70, 120, 150), false, Faces.Bottom | Faces.Sides);
            Look[] bricks = { new Look(158, 82, 60), new Look(182, 120, 84), new Look(120, 66, 54), new Look(204, 180, 140) };
            for (int i = 0; i < 26; i++)
            {
                float hx = -0.75f + i % 13 * 0.12f;
                float hz = i < 13 ? -0.16f : 0.16f;
                float high = 0.07f + 0.02f * (i * 7 % 4);
                k.Box(hx, hx + 0.1f, 0.82f, 0.82f + high, hz - 0.05f, hz + 0.05f, bricks[i * 3 % 4], false, Faces.Bottom);
                k.Box(hx + 0.01f, hx + 0.09f, 0.82f + high, 0.85f + high, hz - 0.03f, hz + 0.03f, new Look(92, 58, 50), false, Faces.Bottom);
            }
            for (int i = 0; i < 12; i++)
            {
                k.Round(-0.74f + i * 0.135f, 0.82f, i % 2 == 0 ? 0.32f : -0.32f, 0.035f, 0.01f, 0.08f, new Look(70, 116, 62), 6);
            }
            // The case: four posts and a thin rim, the glass is only suggested.
            for (int i = 0; i < 4; i++)
            {
                float px = i % 2 == 0 ? -0.84f : 0.82f;
                float pz = i < 2 ? -0.44f : 0.42f;
                k.Box(px, px + 0.02f, 0.82f, 1.15f, pz, pz + 0.02f, Gilt, false, Faces.Bottom);
            }
            k.Box(-0.84f, 0.84f, 1.15f, 1.17f, -0.44f, -0.42f, Gilt);
            k.Box(-0.84f, 0.84f, 1.15f, 1.17f, 0.42f, 0.44f, Gilt);
            k.Box(-0.84f, -0.82f, 1.15f, 1.17f, -0.42f, 0.42f, Gilt);
            k.Box(0.82f, 0.84f, 1.15f, 1.17f, -0.42f, 0.42f, Gilt);
            k.mesh.Text("Onze stad", new Vector3(0f, 0.55f, 0.456f), 0f, new Vector2(0.9f, 0.14f), Gold);
            k.Block(-0.85f, 0.85f, 0f, 1.17f, -0.45f, 0.45f);
            k.End();
        }

        private static void BankDecor(RoomKit k, float half, float back, float top, Look panel)
        {
            Look walnut = new Look(108, 70, 48, RoomSkin.WoodGrain);
            Look blue = new Look(58, 86, 124, RoomSkin.Damask);
            // Upright slats behind the counter, brass above.
            for (int i = 0; i < 38; i++)
            {
                float x = -half + 0.06f + i * (half * 2f - 0.12f) / 37f;
                k.Box(x - 0.05f, x + 0.05f, 0f, top - 0.2f, back, back + 0.035f, i % 2 == 0 ? walnut : walnut.Shade(0.86f), false, Faces.Back | Faces.Bottom | Faces.Top);
            }
            k.Box(-half, half, 2.3f, 2.36f, back + 0.035f, back + 0.06f, Gilt, false, Faces.Back);
            k.Box(-half, half, top - 0.24f, top - 0.18f, back + 0.035f, back + 0.06f, Gilt, false, Faces.Back);
            k.Coffers(-half, half, back, -In, top, 2, 2, new Look(232, 226, 210, RoomSkin.Plaster), 0.16f);
            for (int s = -1; s <= 1; s += 2)
            {
                float turn = s < 0 ? 90f : 270f;
                k.Pilaster(s * half, -1.35f, turn, top - 0.15f, 0.32f, Stone, Gilt);
                k.Pilaster(s * half, -3.75f, turn, top - 0.15f, 0.32f, Stone, Gilt);
                k.Framed(s * half, 1.15f, -2.55f, turn, 1.8f, 1.45f, blue, Gilt);
                k.Framed(s * half, 1.15f, -4.8f, turn, 1.5f, 1.45f, blue, Gilt);
                // Brass posts and ropes beside the carpet.
                for (int i = 0; i < 3; i++)
                {
                    float z = -2.6f - i * 1.1f;
                    k.Round(s * 1.35f, 0.01f, z, 0.14f, 0.11f, 0.03f, Gilt, 12);
                    k.Round(s * 1.35f, 0.03f, z, 0.018f, 0.018f, 0.9f, Gilt, 8, false);
                    k.Round(s * 1.35f, 0.92f, z, 0.035f, 0.02f, 0.05f, Gilt, 8);
                    if (i < 2)
                    {
                        for (int p = 0; p < 6; p++)
                        {
                            float t = (p + 0.5f) / 6f;
                            float y = 0.86f - 0.6f * t * (1f - t);
                            k.Box(s * 1.35f - 0.016f, s * 1.35f + 0.016f, y - 0.018f, y + 0.018f, z - 1.1f * (p + 1) / 6f, z - 1.1f * p / 6f, new Look(134, 32, 40, RoomSkin.Fabric));
                        }
                    }
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float x = -3.9f + i * 2.6f;
                k.TableLamp(x - 0.75f, 1.06f, -6.4f, Gilt, new Look(44, 104, 76));
            }
            // The board with rates, and an old ledger on the writing table.
            k.Begin(half, 1.35f, -0.85f, 270f);
            k.Box(-0.3f, 0.3f, 0f, 0.95f, 0f, 0.05f, RoomKit.Black, false, Faces.Back);
            string[] rows = { "Sparen", "Lenen", "Hypotheek" };
            for (int i = 0; i < 3; i++)
            {
                k.mesh.Text(rows[i], new Vector3(0f, 0.72f - i * 0.25f, 0.056f), 0f, new Vector2(0.5f, 0.1f), i == 0 ? Gold : new Color32(160, 226, 190, 255));
            }
            k.End();
            k.Books(3.75f, 1.0f, -3.2f, 12f, 3, 5);
            k.LeafletRack(2.35f, -In, 180f, 4);
            k.Watcher(-half + 0.01f, top - 0.35f, -5.5f, 60f);
            k.Watcher(half - 0.01f, top - 0.35f, -5.5f, 300f);
        }

        private static void CafeDecor(RoomKit k, float half, float top, Look panel)
        {
            Look brick = new Look(170, 96, 72, RoomSkin.Brick);
            // One wall of old brick with pictures, the lamps on strings above the tables.
            k.Box(-half + 0.012f, -half + 0.02f, 1.1f, top, -6.0f, -In, brick, false, Faces.Left | Faces.Bottom | Faces.Top | Faces.Front);
            for (int i = 0; i < 3; i++)
            {
                float z = -1.5f - i * 1.9f;
                k.StringLights(new Vector3(-half + 0.1f, top - 0.2f, z), new Vector3(-0.2f, top - 0.2f, z - 0.4f), 0.22f, 12);
                k.StringLights(new Vector3(0.2f, top - 0.2f, z - 0.4f), new Vector3(half - 0.1f, top - 0.2f, z), 0.22f, 12);
            }
            for (int i = 0; i < 4; i++)
            {
                float x = -6.1f + i * 4.05f;
                k.HangingPlant(x, top, -0.75f, 0.6f + 0.1f * (i % 2), i * 3);
            }
            // Bottles over the bar, a rail with glasses and things to eat on the counter.
            k.Box(1.2f, 6.6f, 2.3f, 2.34f, -5.75f, -5.35f, panel);
            for (int i = 0; i < 2; i++)
            {
                k.Box(1.3f + i * 5.15f, 1.34f + i * 5.15f, 2.34f, top, -5.57f, -5.53f, RoomKit.Black, false, Faces.Top | Faces.Bottom);
            }
            for (int i = 0; i < 6; i++)
            {
                k.Bottles(1.6f + i * 0.8f, 2.34f, -5.55f, 4, 20 + i);
            }
            k.Basket(1.45f, 1.12f, -5.35f, 0.44f, 0.36f, new Look(206, 150, 84), 3);
            k.Basket(4.85f, 1.12f, -5.3f, 0.36f, 0.3f, new Look(196, 62, 44), 5);
            k.Box(1.05f, 6.55f, 0.24f, 0.98f, -5.0f, -4.985f, new Look(70, 104, 96, RoomSkin.HexTiles), false, Faces.Back);
            k.ChalkStand(1.75f, -0.95f, 180f, "Vandaag", "Soep van de dag");
            k.WallSign(half - 0.014f, 1.45f, -6.2f, 270f, 1.5f, 0.5f, "Koffie met gebak", new Look(62, 78, 68), panel);
            k.Poster(-half + 0.02f, 1.35f, -5.0f, 90f, 0.6f, 0.85f, "Jazzavond", new Look(238, 222, 186), new Look(150, 62, 50), 7);
            k.Poster(-half + 0.02f, 1.35f, -1.6f, 90f, 0.6f, 0.85f, "Quiz op vrijdag", new Look(238, 222, 186), new Look(60, 92, 110), 3);
            // A sideboard with cups and newspapers between the doors of the toilets.
            Sideboard(k, -5.2f, -8.53f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.WallLamp(s * (half - 0.03f), 1.75f, -4.1f, s < 0 ? 90f : 270f);
            }
        }

        private static void Sideboard(RoomKit k, float x, float z)
        {
            k.Begin(x, 0f, z, 0f);
            Look wood = new Look(92, 58, 42, RoomSkin.WoodGrain);
            k.Soft(-0.36f, 0.36f, 0f, 0.86f, 0f, 0.32f, 0.03f, wood);
            k.Box(-0.32f, 0.32f, 0.1f, 0.78f, 0.32f, 0.33f, wood.Shade(0.85f), false, Faces.Back);
            k.Papers(-0.1f, 0.86f, 0.16f, 20f);
            k.Mug(0.24f, 0.86f, 0.16f, RoomKit.White);
            k.Block(-0.36f, 0.36f, 0f, 0.9f, 0f, 0.33f);
            k.End();
        }
    }
}
