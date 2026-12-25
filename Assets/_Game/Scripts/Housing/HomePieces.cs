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

        /// <summary>The place in FurnitureBook (6 bits) and the stars (2 bits).</summary>
        public byte[] kinds;
        public short[] x;
        public short[] z;
        public byte[] turns;

        /// <summary>For a music player: what plays, 0 is nothing.</summary>
        public byte[] tunes;

        /// <summary>What lies on the tables, one place after the other: the item plus one.</summary>
        public short[] things;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ids);
            serializer.SerializeValue(ref kinds);
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref turns);
            serializer.SerializeValue(ref tunes);
            serializer.SerializeValue(ref things);
        }

        public static HomePieces Of(Home h)
        {
            List<HomePiece> placed = h.pieces.FindAll(p => p.state == PieceState.Placed);
            int n = placed.Count;
            HomePieces view = new HomePieces { ids = new long[n], kinds = new byte[n], x = new short[n], z = new short[n], turns = new byte[n], tunes = new byte[n] };
            List<short> things = new List<short>();
            for (int i = 0; i < n; i++)
            {
                HomePiece p = placed[i];
                FurnitureDesign d = FurnitureBook.Of(p.item);
                view.ids[i] = p.id;
                view.kinds[i] = (byte)(d.index | FurnitureBook.StarOf(p.item) << 6);
                view.x[i] = HomeFloor.Steps(p.x);
                view.z[i] = HomeFloor.Steps(p.z);
                view.turns[i] = (byte)(p.turn / HomeFloor.TurnStep);
                view.tunes[i] = (byte)p.tune;
                for (int t = 0; d.kind == "table" && t < p.things.Length; t++)
                {
                    things.Add((short)(p.things[t] != null ? Items.Find(p.things[t].item).index + 1 : 0));
                }
            }
            view.things = things.ToArray();
            return view;
        }

        /// <summary>The same furniture again, on the computer of a player.</summary>
        public List<HomePiece> Pieces(int number)
        {
            List<HomePiece> list = new List<HomePiece>(ids.Length);
            int at = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                int index = kinds[i] & 63;
                if (index >= FurnitureBook.All.Length)
                {
                    continue;
                }
                FurnitureDesign d = FurnitureBook.All[index];
                int star = kinds[i] >> 6;
                HomePiece p = new HomePiece
                {
                    id = ids[i], number = number, item = Items.WithStars(d.id, star).id, x = x[i] * HomeFloor.Step, z = z[i] * HomeFloor.Step, turn = turns[i] * HomeFloor.TurnStep,
                    tune = tunes[i], state = PieceState.Placed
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
                list.Add(p);
            }
            return list;
        }
    }
}
