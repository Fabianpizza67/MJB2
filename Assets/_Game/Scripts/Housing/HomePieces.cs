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

        /// <summary>The pieces that have a picture or show another piece: which one in the list, and the number. A number below 0 is a link.</summary>
        public short[] extraOf;
        public long[] extras;

        /// <summary>What lies on the tables, one place after the other: the item plus one.</summary>
        public short[] things;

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
                view.y[i] = (short)UnityEngine.Mathf.RoundToInt(p.y * 100f);
                view.turns[i] = (byte)(p.turn / HomeFloor.TurnStep);
                view.tunes[i] = (byte)p.tune;
                view.looks[i] = (ushort)(p.colour & 127 | (p.cloth & 31) << 7 | (p.on ? 1 << 15 : 0));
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
                int index = kinds[i] >> 2;
                if (index >= FurnitureBook.All.Length)
                {
                    continue;
                }
                FurnitureDesign d = FurnitureBook.All[index];
                int star = kinds[i] & 3;
                HomePiece p = new HomePiece
                {
                    id = ids[i], number = number, item = Items.WithStars(d.id, star).id, x = x[i] * HomeFloor.Step, z = z[i] * HomeFloor.Step, y = y[i] * 0.01f, turn = turns[i] * HomeFloor.TurnStep,
                    tune = tunes[i], state = PieceState.Placed, colour = looks[i] & 127, cloth = looks[i] >> 7 & 31, on = looks[i] >> 15 != 0
                };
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
                else if (p != null)
                {
                    p.link = -extras[i];
                }
            }
            return list;
        }
    }
}
