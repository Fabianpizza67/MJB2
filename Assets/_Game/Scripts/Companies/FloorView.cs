using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Life;
using Unity.Netcode;

namespace CityGame.Companies
{
    /// <summary>What stands in a shop and what lies on it, as it goes to the players nearby.</summary>
    public struct FloorView : INetworkSerializable
    {
        public long company;
        public long[] ids;
        public byte[] kinds;

        /// <summary>In steps of the floor grid.</summary>
        public short[] x;
        public short[] z;
        public byte[] turns;

        /// <summary>For every place on every fitting, one after the other: the item plus one (0 is empty), how many can be bought, and the price.</summary>
        public short[] items;
        public short[] amounts;
        public int[] prices;

        /// <summary>The own designs on clothes: the number of the place in this list, then the number of the design.</summary>
        public int[] designs;

        /// <summary>For every table, one after the other: who sits there (15 bits), whether the plate is before them (1 bit) and the dish plus one (the rest).</summary>
        public int[] tables;

        /// <summary>Town workers stand behind the register.</summary>
        public bool workers;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref company);
            serializer.SerializeValue(ref ids);
            serializer.SerializeValue(ref kinds);
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref turns);
            serializer.SerializeValue(ref items);
            serializer.SerializeValue(ref amounts);
            serializer.SerializeValue(ref prices);
            serializer.SerializeValue(ref designs);
            serializer.SerializeValue(ref tables);
            serializer.SerializeValue(ref workers);
        }

        public static FloorView Of(Company c, bool open)
        {
            List<Fitting> placed = c.fittings.FindAll(f => f.placed && f.kind != FittingKind.Sign);
            int places = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                places += placed[i].places.Length;
            }
            int n = placed.Count;
            FloorView view = new FloorView
            {
                company = c.id, ids = new long[n], kinds = new byte[n], x = new short[n], z = new short[n], turns = new byte[n],
                items = new short[places], amounts = new short[places], prices = new int[places], workers = open && c.workers.hired,
                tables = new int[placed.FindAll(f => f.kind == FittingKind.Table).Count]
            };
            List<int> designs = new List<int>();
            int at = 0;
            int table = 0;
            for (int i = 0; i < n; i++)
            {
                Fitting f = placed[i];
                view.ids[i] = f.id;
                view.kinds[i] = (byte)f.kind;
                view.x[i] = Steps(f.x);
                view.z[i] = Steps(f.z);
                view.turns[i] = (byte)(f.turn / 90);
                if (f.kind == FittingKind.Table)
                {
                    ItemDef dish = Items.Find(f.dish);
                    view.tables[table++] = f.guest | (f.served ? 1 << 15 : 0) | (dish != null ? dish.index + 1 << 16 : 0);
                }
                for (int p = 0; p < f.places.Length; p++, at++)
                {
                    StockPlace s = f.places[p];
                    // What is in the crates is only for the people of the company: the others see that there is something.
                    bool shelf = ShopFloor.Shows(f.kind);
                    view.items[at] = s != null ? (short)(shelf ? Items.Find(s.item).index + 1 : 1) : (short)0;
                    view.amounts[at] = s != null ? (short)(shelf ? s.Free : 1) : (short)0;
                    view.prices[at] = s != null && shelf ? (int)s.price : 0;
                    int design = s != null && shelf ? DesignItem.Of(s.item) : 0;
                    if (design != 0)
                    {
                        designs.Add(at);
                        designs.Add(design);
                    }
                }
            }
            view.designs = designs.ToArray();
            return view;
        }

        public static short Steps(float metres)
        {
            return (short)System.Math.Round(metres / ShopFloor.Grid);
        }

        /// <summary>The same fittings again, on the computer of a player.</summary>
        public List<Fitting> Fittings()
        {
            List<Fitting> list = new List<Fitting>();
            int at = 0;
            int table = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                Fitting f = new Fitting
                {
                    id = ids[i], kind = (FittingKind)kinds[i], x = x[i] * ShopFloor.Grid, z = z[i] * ShopFloor.Grid, turn = turns[i] * 90, placed = true
                };
                if (f.kind == FittingKind.Table)
                {
                    int sits = tables[table++];
                    ItemDef dish = Items.At((sits >> 16) - 1);
                    f.guest = sits & 0x7fff;
                    f.served = (sits & 0x8000) != 0;
                    f.dish = dish != null ? dish.id : null;
                }
                f.places = new StockPlace[ShopFloor.PlacesOf(f.kind)];
                for (int p = 0; p < f.places.Length; p++, at++)
                {
                    ItemDef def = Items.At(items[at] - 1);
                    int design = 0;
                    for (int d = 0; designs != null && d + 1 < designs.Length; d += 2)
                    {
                        design = designs[d] == at ? designs[d + 1] : design;
                    }
                    f.places[p] = def != null ? new StockPlace { item = DesignItem.With(def.id, design), amount = amounts[at], price = prices[at] } : null;
                }
                list.Add(f);
            }
            return list;
        }
    }
}
