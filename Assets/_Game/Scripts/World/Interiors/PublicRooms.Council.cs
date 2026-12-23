using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The council chamber of the town hall, two storeys high: twenty seats in a half circle that look at the lectern, behind it the high desk
    /// of the speaker, beside it the bench of the government and the table of the clerks, and above the front a public balcony with its own
    /// stairs right behind the door. It is only a room: nothing political happens here yet.
    /// </summary>
    public static partial class PublicRooms
    {
        public const float CouncilTop = 6.6f;
        public const float BalconyY = 2.9f;
        /// <summary>The balcony starts here (x) and ends here (z); the stairs come up along the front before it.</summary>
        public const float BalconyX = 9.0f;
        public const float BalconyZ = -2.6f;
        public const float StairsX = 5.0f;
        public const int CouncilSeats = InnerSeats + OuterSeats;

        private const int InnerSeats = 6;
        private const int OuterSeats = 14;
        private const float DoorZ = -4.5f;
        private const float StairsZ = -0.9f;
        private const float StairsWidth = 1.05f;
        private static readonly Vector3 Middle = new Vector3(8.3f, 0f, -5.05f);

        private static readonly Look SeatBlue = new Look(46, 84, 138, RoomSkin.Fabric);
        private static readonly Look Wood = new Look(164, 116, 74, RoomSkin.WoodGrain);
        private static readonly Look WoodTop = new Look(196, 150, 104, RoomSkin.WoodGrain);
        private static IslandBuilding hall;

        /// <summary>True for a point in the council chamber, downstairs or on the balcony: everybody in it hears everybody, also over the railing.</summary>
        public static bool InCouncilRoom(Vector3 world)
        {
            hall = hall ?? IslandData.Current.Find("hall");
            if (hall == null)
            {
                return false;
            }
            Vector3 p = hall.Local(world);
            return p.x > CouncilWallX && p.x < hall.width * 0.5f && p.z < 0f && p.z > -hall.depth && p.y > -0.5f && p.y < CouncilTop;
        }

        private static void CouncilRoom(CityMesh m, IslandBuilding b)
        {
            RoomKit k = new RoomKit(m, b, 0.56f);
            float left = CouncilWallX + 0.08f;
            float right = b.width * 0.5f - In;
            float back = -b.depth + In;
            Look carpet = new Look(62, 84, 104, RoomSkin.Carpet);
            for (int i = 0; i < 3; i++)
            {
                k.LightFrom(new Vector3(6.2f + i * 3.4f, 4.7f, -5.2f), 1.8f);
            }
            k.LightFrom(new Vector3(12f, 5.4f, -1.4f), 0.9f, false);
            k.Room(left, right, back, -In, 0f, CouncilTop, carpet, Cream, Ceiling, false, left: false);
            m.Solid(new Vector3(left - 0.16f, CouncilTop, back), new Vector3(right, CouncilTop + 0.2f, -In));
            // Above the hall next door the wall goes on.
            k.Box(left - 0.16f, left, 3.5f, CouncilTop, back, -In, Cream, true, Faces.Left | Faces.Top | Faces.Bottom);
            // The wall with the door gets the light of this room; the hall made it for the other side.
            float face = left + 0.05f;
            k.Box(left, face, 0f, 3.52f, back, DoorZ - 0.58f, Cream, false, Faces.Left | Faces.Bottom);
            k.Box(left, face, 0f, 3.52f, DoorZ + 0.58f, -In, Cream, false, Faces.Left | Faces.Bottom);
            k.Box(left, face, 2.18f, 3.52f, DoorZ - 0.58f, DoorZ + 0.58f, Cream, false, Faces.Left);
            k.LowerZ(back, DoorZ - 0.58f, 0f, 1.0f, face, 1f, Wood);
            k.LowerZ(DoorZ + 0.58f, -In, 0f, 1.0f, face, 1f, Wood);
            k.LowerX(left, right, 0f, 1.0f, back, 1f, Wood);
            k.LowerZ(back, -In, 0f, 1.0f, right, -1f, Wood);
            for (int i = 0; i < 3; i++)
            {
                k.Pendant(6.2f + i * 3.4f, CouncilTop, -5.2f, 1.5f, RoomKit.Brass);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = -(b.width * 0.5f - In) + 1.5f + (6 + i) * 3.3f;
                if (i > 0)
                {
                    k.Window(x, 0.95f, -In, 1.3f, 1.5f, false, -1f, false);
                }
                k.Window(x, 4.1f, -In, 1.3f, 1.7f, false, -1f, true, SeatBlue);
            }

            HalfCircle(k);
            FrontOfTheRoom(k, m, right);
            Balcony(k, m, right);
            m.Text("Public balcony", new Vector3(left + 0.62f, 2.3f, -In - 0.02f), 180f, new Vector2(1.2f, 0.2f), Ink);
            k.Picture(6.6f, 2.5f, back, 1.9f, 1.1f, 1f, new Look(98, 140, 90), new Look(166, 206, 226));
            k.Picture(11.6f, 2.5f, back, 0.9f, 1.2f, 1f, new Look(54, 72, 62), new Look(176, 154, 118));
        }

        /// <summary>Two rows of desks around the open middle, with an aisle straight from the door. The chairs are not solid, so somebody can stand at a desk.</summary>
        private static void HalfCircle(RoomKit k)
        {
            Row(k, InnerSeats, 1.4f, 1.98f, 20f);
            Row(k, OuterSeats, 2.78f, 3.3f, 10.5f);
        }

        private static void Row(RoomKit k, int seats, float desks, float chairs, float aisle)
        {
            const float deep = 0.38f;
            float step = (90f - aisle) / (seats / 2);
            float wide = 2f * (desks - deep * 0.5f) * Mathf.Tan(step * 0.5f * Mathf.Deg2Rad) + 0.01f;
            for (int i = 0; i < seats; i++)
            {
                bool north = i < seats / 2;
                float angle = north ? 90f + (i + 0.5f) * step : 180f + aisle + (i - seats / 2 + 0.5f) * step;
                Vector3 way = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
                float turn = Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg;
                Vector3 at = Middle + way * desks;
                k.Begin(at.x, 0f, at.z, turn);
                float half = wide * 0.5f;
                k.Box(-half, half, 0f, 0.72f, deep * 0.5f - 0.05f, deep * 0.5f, Wood, false, Faces.Bottom);
                k.Box(-half, -half + 0.03f, 0f, 0.72f, -deep * 0.5f, deep * 0.5f - 0.05f, Wood, false, Faces.Bottom);
                k.Box(half - 0.03f, half, 0f, 0.72f, -deep * 0.5f, deep * 0.5f - 0.05f, Wood, false, Faces.Bottom);
                k.Box(-half, half, 0.72f, 0.76f, -deep * 0.5f - 0.03f, deep * 0.5f + 0.02f, WoodTop);
                k.Block(-half, half, 0f, 0.76f, -deep * 0.5f, deep * 0.5f);
                Microphone(k, -0.12f, 0.76f, 0.1f, 0.24f);
                if (i % 3 != 1)
                {
                    k.Papers(0.08f, 0.76f, -0.04f, i * 5f - 20f);
                }
                k.End();
                Vector3 seat = Middle + way * chairs;
                k.ChairAt(seat.x, 0f, seat.z, turn, SeatBlue, false);
            }
        }

        private static void Microphone(RoomKit k, float x, float y, float z, float height)
        {
            k.Round(x, y, z, 0.03f, 0.025f, 0.015f, RoomKit.Black, 8);
            k.Round(x, y + 0.01f, z, 0.005f, 0.005f, height, RoomKit.Black, 5, false);
            k.Round(x, y + height, z, 0.012f, 0.014f, 0.04f, RoomKit.Black, 6);
        }

        /// <summary>The lectern, the government on the left of the speaker, the clerks on the right, and the speaker above them all.</summary>
        private static void FrontOfTheRoom(RoomKit k, CityMesh m, float right)
        {
            // Two microphones to ask a question from the floor.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = Middle.z + side * 0.9f;
                k.Round(Middle.x + 0.7f, 0.012f, z, 0.15f, 0.13f, 0.02f, RoomKit.Black, 12);
                Microphone(k, Middle.x + 0.7f, 0.02f, z, 1.15f);
            }
            // The lectern looks at the seats.
            k.Begin(Middle.x + 2.1f, 0f, Middle.z, 270f);
            k.Shadow(-0.35f, 0.35f, -0.25f, 0.25f);
            k.Box(-0.36f, 0.36f, 0f, 0.05f, -0.28f, 0.28f, RoomKit.DarkWood);
            k.Soft(-0.3f, 0.3f, 0.05f, 1.05f, -0.16f, 0.22f, 0.03f, Wood);
            k.Box(-0.38f, 0.38f, 1.05f, 1.1f, -0.26f, 0.26f, WoodTop);
            k.Box(-0.38f, 0.38f, 1.1f, 1.16f, 0.22f, 0.26f, WoodTop);
            k.Papers(0f, 1.1f, 0f, 4f);
            Microphone(k, -0.2f, 1.1f, 0.18f, 0.3f);
            Microphone(k, 0.2f, 1.1f, 0.18f, 0.3f);
            k.Block(-0.36f, 0.36f, 0f, 1.12f, -0.28f, 0.28f);
            k.End();

            LongDesk(k, 11.5f, -7.35f, 2.3f, 4, RoomKit.Black);
            LongDesk(k, 11.5f, -2.95f, 1.6f, 2, SeatBlue);
            m.Text("Government", new Vector3(11.24f, 0.52f, -7.35f), 270f, new Vector2(1.5f, 0.2f), Gold);

            // The speaker: a platform, a high desk and a chair with a high back before a wooden wall.
            const float high = 0.28f;
            float z0 = Middle.z - 1.35f;
            float z1 = Middle.z + 1.35f;
            k.Box(12.3f, right, 0f, high, z0, z1, new Look(120, 44, 42, RoomSkin.Carpet), true, Faces.Bottom | Faces.Right);
            for (int i = 0; i < 12; i++)
            {
                float z = z0 + (i + 0.5f) * (z1 - z0) / 12f;
                k.Box(right - 0.09f, right, high, 3.5f, z - 0.085f, z + 0.085f, i % 2 == 0 ? Wood : Wood.Shade(0.9f), false, Faces.Right | Faces.Bottom);
            }
            k.Begin(12.75f, high, Middle.z, 270f);
            k.Box(-0.85f, 0.85f, 0f, 1.02f, 0.16f, 0.22f, Wood, false, Faces.Bottom);
            k.Box(-0.7f, 0.7f, 0.14f, 0.88f, 0.22f, 0.235f, Wood.Shade(0.86f), false, Faces.Back);
            k.Box(-0.85f, -0.8f, 0f, 1.02f, -0.24f, 0.16f, Wood, false, Faces.Bottom);
            k.Box(0.8f, 0.85f, 0f, 1.02f, -0.24f, 0.16f, Wood, false, Faces.Bottom);
            k.Box(-0.9f, 0.9f, 1.02f, 1.06f, 0.02f, 0.27f, WoodTop);
            k.Box(-0.8f, 0.8f, 0.72f, 0.76f, -0.28f, 0.16f, WoodTop);
            Microphone(k, 0f, 0.76f, 0.08f, 0.36f);
            k.Papers(-0.3f, 0.76f, -0.08f, 6f);
            // The gavel on its block.
            k.Round(0.36f, 0.76f, -0.06f, 0.06f, 0.06f, 0.025f, RoomKit.DarkWood, 12);
            k.Box(0.31f, 0.41f, 0.785f, 0.835f, -0.085f, -0.035f, RoomKit.DarkWood);
            k.Box(0.35f, 0.37f, 0.8f, 0.82f, -0.26f, -0.08f, WoodTop);
            k.Block(-0.85f, 0.85f, 0f, 1.06f, -0.26f, 0.25f);
            k.End();
            m.Text("Speaker", new Vector3(12.75f - 0.245f, high + 0.52f, Middle.z), 270f, new Vector2(1.1f, 0.22f), Gold);
            k.Begin(13.6f, high, Middle.z, 270f);
            k.ChairAt(0f, 0f, 0f, 0f, new Look(142, 46, 44, RoomSkin.Fabric), true);
            k.Soft(-0.24f, 0.24f, 0.9f, 1.42f, -0.24f, -0.17f, 0.03f, new Look(142, 46, 44, RoomSkin.Fabric));
            k.End();
            Flag(k, right - 0.35f, z0 - 0.35f);
            Flag(k, right - 0.35f, z1 + 0.35f);
            k.Clock(right - 0.02f, 4.3f, Middle.z, 270f);
        }

        /// <summary>A straight desk that looks at the seats, with chairs behind it.</summary>
        private static void LongDesk(RoomKit k, float x, float z, float width, int chairs, Look cloth)
        {
            k.Begin(x, 0f, z, 270f);
            float half = width * 0.5f;
            k.Shadow(-half, half, -0.25f, 0.2f);
            k.Box(-half, half, 0f, 0.86f, 0.2f, 0.25f, Wood, false, Faces.Bottom);
            k.Box(-half, -half + 0.04f, 0f, 0.72f, -0.25f, 0.2f, Wood, false, Faces.Bottom);
            k.Box(half - 0.04f, half, 0f, 0.72f, -0.25f, 0.2f, Wood, false, Faces.Bottom);
            k.Box(-half - 0.02f, half + 0.02f, 0.72f, 0.76f, -0.28f, 0.2f, WoodTop);
            k.Box(-half - 0.02f, half + 0.02f, 0.86f, 0.89f, 0.14f, 0.28f, WoodTop);
            k.Block(-half, half, 0f, 0.88f, -0.25f, 0.25f);
            for (int i = 0; i < chairs; i++)
            {
                float at = -half + (i + 0.5f) * width / chairs;
                k.ChairAt(at, 0f, -0.55f, 0f, cloth, false);
                k.Papers(at, 0.76f, -0.05f, i * 9f - 12f);
                Microphone(k, at - 0.14f, 0.76f, 0.1f, 0.26f);
            }
            k.End();
        }

        private static void Balcony(RoomKit k, CityMesh m, float right)
        {
            // Stairs along the front, closed underneath so nobody gets stuck there.
            float length = BalconyX - StairsX;
            k.Begin(StairsX, 0f, StairsZ, 90f);
            k.Stairs(-StairsWidth * 0.5f, StairsWidth * 0.5f, 0f, 0f, length, BalconyY, RoomKit.Oak, true);
            const int parts = 14;
            for (int i = 1; i < parts; i++)
            {
                k.Box(-StairsWidth * 0.5f + 0.02f, StairsWidth * 0.5f - 0.02f, 0f, BalconyY * i / parts - 0.02f, length * i / parts, length * (i + 1) / parts, Wood, true, Faces.Bottom | Faces.Top | Faces.Back | Faces.Left);
            }
            k.End();

            Look red = new Look(120, 44, 42, RoomSkin.Carpet);
            // The railings stand before its edges.
            k.Box(BalconyX, right, BalconyY - 0.2f, BalconyY, BalconyZ + 0.04f, -In, red, true, Faces.Right | Faces.Front | Faces.Back);
            k.Box(BalconyX + 0.04f, right, BalconyY - 0.235f, BalconyY - 0.2f, BalconyZ + 0.04f, -In, Cream, false, Faces.Right | Faces.Front | Faces.Top | Faces.Back | Faces.Left);
            Parapet(k, BalconyX - 0.015f, right, BalconyZ, BalconyZ + 0.08f);
            Parapet(k, BalconyX - 0.015f, BalconyX + 0.065f, BalconyZ + 0.08f, StairsZ - StairsWidth * 0.5f - 0.02f);
            for (int i = 0; i < 2; i++)
            {
                float x = BalconyX + 0.15f + i * 2.9f;
                k.Post(new Vector3(x, 0f, BalconyZ + 0.16f), 0.07f, BalconyY - 0.24f, RoomKit.White, 10, false);
                k.Block(x - 0.07f, x + 0.07f, 0f, BalconyY - 0.24f, BalconyZ + 0.09f, BalconyZ + 0.23f);
            }
            k.ShadowsOn(red);
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < 7; i++)
                {
                    k.ChairAt(10.5f + i * 0.62f, BalconyY, -1.75f + row * 0.95f, 180f, new Look(142, 46, 44, RoomSkin.Fabric), false);
                }
            }
            k.FloorAgain();
        }

        private static void Parapet(RoomKit k, float x0, float x1, float z0, float z1)
        {
            const float high = 0.95f;
            k.Box(x0, x1, BalconyY - 0.24f, BalconyY + high, z0, z1, Wood, true, Faces.Bottom);
            k.Box(x0 - 0.03f, x1 + 0.03f, BalconyY + high, BalconyY + high + 0.05f, z0 - 0.03f, z1 + 0.03f, RoomKit.Brass, false);
        }
    }
}
