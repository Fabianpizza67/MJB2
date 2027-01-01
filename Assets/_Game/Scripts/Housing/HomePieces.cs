using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Life;
using Unity.Netcode;

namespace CityGame.Housing
{
    /// <summary>What stands in a home, as it goes to the players nearby. What is in closets is not in it: only that there is a closet.</summary>
    public struct HomePieces : INetworkSerializable
    {
        /// <summary>In a link: the number of a television channel and not of a camera.</summary>
        public const long ChannelBit = 1L << 48;

        public long[] ids;

        /// <summary>The place in FurnitureBook times four plus the stars.</summary>
        public ushort[] kinds;
        public short[] x;
        public short[] z;

        /// <summary>Centimetres above the floor.</summary>
        public short[] y;
        public byte[] turns;

        /// <summary>For a music player: what plays, 0 is nothing.</summary>
        public byte[] tunes;

        /// <summary>The colour (bits 0 to 6), the material (bits 7 to 11) and whether it is on (bit 15).</summary>
        public ushort[] looks;

        /// <summary>The pieces that have a picture or show another piece: which one in the list, and the number. A number below 0 is a link, or a channel.</summary>
        public short[] extraOf;
        public long[] extras;

        /// <summary>What lies on the tables, one place after the other: the item plus one.</summary>
        public short[] things;

        /// <summary>The player who gets this can move it.</summary>
        public bool mine;

        /// <summary>The colour, the material and the switch in one number.</summary>
        public static ushort LookOf(HomePiece p)
        {
            return (ushort)(p.colour & 127 | (p.cloth & 31) << 7 | (p.on ? 1 << 15 : 0));
        }

        /// <summary>A piece out of what is sent of it. Null when this computer does not know it.</summary>
        public static HomePiece One(long id, int number, int kind, int look)
        {
            int index = kind >> 2;
            return index >= FurnitureBook.All.Length ? null : new HomePiece
            {
                id = id, number = number, item = Items.WithStars(FurnitureBook.All[index].id, kind & 3).id, state = PieceState.Placed, colour = look & 127, cloth = look >> 7 & 31, on = look >> 15 != 0
            };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ids);
            serializer.SerializeValue(ref kinds);
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref y);
            serializer.SerializeValue(ref turns);
            serializer.SerializeValue(ref tunes);
            serializer.SerializeValue(ref looks);
            serializer.SerializeValue(ref extraOf);
            serializer.SerializeValue(ref extras);
            serializer.SerializeValue(ref things);
            serializer.SerializeValue(ref mine);
        }

        public static HomePieces Of(List<HomePiece> all)
        {
            List<HomePiece> placed = all.FindAll(p => p.state == PieceState.Placed);
            int n = placed.Count;
            HomePieces view = new HomePieces
            {
                ids = new long[n], kinds = new ushort[n], x = new short[n], z = new short[n], y = new short[n], turns = new byte[n], tunes = new byte[n], looks = new ushort[n]
            };
            List<short> things = new List<short>();
            List<short> extraOf = new List<short>();
            List<long> extras = new List<long>();
            for (int i = 0; i < n; i++)
            {
                HomePiece p = placed[i];
                FurnitureDesign d = FurnitureBook.Of(p.item);
                view.ids[i] = p.id;
                view.kinds[i] = (ushort)(d.index << 2 | FurnitureBook.StarOf(p.item));
                view.x[i] = HomeFloor.Steps(p.x);
                view.z[i] = HomeFloor.Steps(p.z);
                view.y[i] = HomeFloor.Steps(p.y);
                view.turns[i] = (byte)(p.turn / HomeFloor.TurnStep);
                view.tunes[i] = (byte)p.tune;
                view.looks[i] = LookOf(p);
                if (p.picture > 0)
                {
                    extraOf.Add((short)i);
                    extras.Add(p.picture);
                }
                if (p.link > 0)
                {
                    extraOf.Add((short)i);
                    extras.Add(-p.link);
                }
                if (p.channel > 0)
                {
                    extraOf.Add((short)i);
                    extras.Add(-(p.channel | ChannelBit));
                }
                for (int t = 0; d.kind == "table" && t < p.things.Length; t++)
                {
                    things.Add((short)(p.things[t] != null ? Items.Find(p.things[t].item).index + 1 : 0));
                }
            }
            view.things = things.ToArray();
            view.extraOf = extraOf.ToArray();
            view.extras = extras.ToArray();
            return view;
        }

        /// <summary>The same furniture again, on the computer of a player.</summary>
        public List<HomePiece> Pieces(int number)
        {
            List<HomePiece> list = new List<HomePiece>(ids.Length);
            HomePiece[] byPlace = new HomePiece[ids.Length];
            int at = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                HomePiece p = One(ids[i], number, kinds[i], looks[i]);
                if (p == null)
                {
                    continue;
                }
                FurnitureDesign d = FurnitureBook.All[kinds[i] >> 2];
                int star = kinds[i] & 3;
                p.x = x[i] * HomeFloor.Step;
                p.z = z[i] * HomeFloor.Step;
                p.y = y[i] * HomeFloor.Step;
                p.turn = turns[i] * HomeFloor.TurnStep;
                p.tune = tunes[i];
                if (d.kind == "table")
                {
                    p.things = new StockPlace[d.SlotsFor(star)];
                    for (int t = 0; t < p.things.Length && at < things.Length; t++, at++)
                    {
                        ItemDef def = Items.At(things[at] - 1);
                        p.things[t] = def != null ? new StockPlace { item = def.id, amount = 1 } : null;
                    }
                }
                byPlace[i] = p;
                list.Add(p);
            }
            for (int i = 0; i < extraOf.Length && i < extras.Length; i++)
            {
                HomePiece p = extraOf[i] >= 0 && extraOf[i] < byPlace.Length ? byPlace[extraOf[i]] : null;
                if (p != null && extras[i] > 0)
                {
                    p.picture = extras[i];
                }
                else if (p != null && (-extras[i] & ChannelBit) != 0)
                {
                    p.channel = -extras[i] & ~ChannelBit;
                }
                else if (p != null)
                {
                    p.link = -extras[i];
                }
            }
            return list;
        }
    }
}
