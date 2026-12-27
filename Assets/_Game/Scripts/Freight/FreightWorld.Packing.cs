using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Packing crates for orders. The supplier can pack them before anybody comes: such a crate has the number of the order but still belongs to the supplier,
    /// and nothing is paid for it. The moment a driver or the buyer gets it, it is handed over: the supplier is paid and it counts as packed. So goods and
    /// money always change hands together, whoever does the packing.
    /// </summary>
    public sealed partial class FreightWorld
    {
        /// <summary>Good enough for an order: exactly what was ordered, or the same with more stars (a farm hardly ever harvests plain things).</summary>
        public static bool Suits(string ordered, string item)
        {
            ItemDef a = Items.Find(ordered);
            ItemDef b = Items.Find(item);
            return a != null && b != null && (a.id == b.id || a.stars && b.stars && a.plain == b.plain && b.star >= a.star);
        }

        /// <summary>How many crates a number of pieces fills.</summary>
        public int CratesFor(string item, int pieces)
        {
            int most = Math.Max(1, CrateMost(item));
            return (pieces + most - 1) / most;
        }

        private string CratesText(string item, int pieces)
        {
            int n = CratesFor(item, pieces);
            return n == 1 ? "1 crate" : n + " crates";
        }

        /// <summary>"120 x wheat (3 crates)": the same words everywhere.</summary>
        public string Goods(string item, int pieces)
        {
            return ItemService.Amount(item, pieces) + " (" + CratesText(item, pieces) + ")";
        }

        /// <summary>Packed by the supplier for this order, and not handed over yet.</summary>
        public static bool IsReady(Crate c, FreightOrder f)
        {
            return f != null && c.freight == f.id && c.company == f.seller;
        }

        /// <summary>Pieces in crates that stand ready for an order.</summary>
        public int ReadyFor(FreightOrder f)
        {
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                n += IsReady(c, f) ? c.amount : 0;
            }
            return n;
        }

        /// <summary>Pieces that nobody has packed yet.</summary>
        public int ToPack(FreightOrder f)
        {
            return Math.Max(0, f.Open - ReadyFor(f));
        }

        // ---------------------------------------------------------------- where the goods are

        /// <summary>Every place where a company keeps goods: its building, then its fields.</summary>
        private List<IGoodsStore> Stores(Company c)
        {
            List<IGoodsStore> list = life.Farms.StoresOf(c);
            if (c.premises != null)
            {
                list.Insert(0, new PremisesStore(Companies, c));
            }
            return list;
        }

        /// <summary>A crate can be filled from here: the building by itself, and the fields of a farm together because they lie next to each other.</summary>
        private List<IGoodsStore> Together(IGoodsStore store)
        {
            List<IGoodsStore> list = new List<IGoodsStore> { store };
            if (!(store is PremisesStore) && store.Main)
            {
                foreach (IGoodsStore other in life.Farms.StoresOf(store.Company))
                {
                    if (other.Place != store.Place)
                    {
                        list.Add(other);
                    }
                }
            }
            return list;
        }

        private static int Suiting(List<IGoodsStore> from, string ordered)
        {
            int n = 0;
            for (int i = 0; i < from.Count; i++)
            {
                foreach (KeyValuePair<string, int> pair in from[i].Goods)
                {
                    n += Suits(ordered, pair.Key) ? pair.Value : 0;
                }
            }
            return n;
        }

        /// <summary>What a company has now that is good enough.</summary>
        public int StockOf(Company c, string ordered)
        {
            return Suiting(Stores(c), ordered);
        }

        private static int AmountIn(IGoodsStore store, string item)
        {
            int n = 0;
            foreach (KeyValuePair<string, int> pair in store.Goods)
            {
                n += pair.Key == item ? pair.Value : 0;
            }
            return n;
        }

        /// <summary>
        /// Takes goods for an order out of these places. One kind that is enough by itself goes first, the least good that will do; else different stars go in one
        /// crate, which then counts as the lowest of them. So a crate is full whenever there is enough, and the number of crates is what the order said.
        /// </summary>
        private static int TakeFor(LifeChange change, List<IGoodsStore> from, string ordered, int want, out string item, out int mark)
        {
            item = null;
            mark = 0;
            ItemDef def = Items.Find(ordered);
            if (def == null || want <= 0)
            {
                return 0;
            }
            int last = def.stars ? Items.MostStars : def.star;
            int only = 0;
            for (int star = def.star; star <= last && only == 0; star++)
            {
                string kind = def.stars ? Items.WithStars(def.plain, star).id : def.id;
                int there = 0;
                for (int i = 0; i < from.Count; i++)
                {
                    there += AmountIn(from[i], kind);
                }
                only = there >= want ? star : 0;
            }
            int got = 0;
            for (int star = only > 0 ? only : def.star; star <= (only > 0 ? only : last) && got < want; star++)
            {
                string kind = def.stars ? Items.WithStars(def.plain, star).id : def.id;
                for (int i = 0; i < from.Count && got < want; i++)
                {
                    int part = Math.Min(want - got, AmountIn(from[i], kind));
                    if (part <= 0 || !from[i].Take(change, kind, part, out int fresh))
                    {
                        continue;
                    }
                    got += part;
                    item = item ?? kind;
                    // The oldest of them says how long all of it keeps.
                    mark = mark == 0 ? fresh : fresh == 0 ? mark : Math.Min(mark, fresh);
                }
            }
            return got;
        }

        // ---------------------------------------------------------------- packing and handing over

        /// <summary>
        /// At a storage of the supplier: a crate for this order. Whoever drives it gets a crate that stands ready, or packs one, and the supplier is paid for exactly
        /// what is in it. People of the supplier only make a crate ready.
        /// </summary>
        public string Collect(LifePlayer player, FreightOrder f, IGoodsStore store)
        {
            string no = Free(player);
            bool drives = f != null && Drives(player.owner, f);
            if (no != null || f == null || store == null || !store.Main || store.Company.id != f.seller || f.way == FreightWay.Courier || !drives && !store.Company.May(player.owner, Handles))
            {
                return no ?? "Stand at the storage of the supplier.";
            }
            if (store.Company.frozen)
            {
                return "The town froze this company.";
            }
            Crate ready = drives ? ReadyNear(f, life.Where(player.client) ?? store.Place) : null;
            if (ready != null)
            {
                Carry(player, ready, life.Where(player.client) ?? ready.at);
                return Carrying(CarriedBy(player.owner), f);
            }
            if (crates.Count >= Rules.most_crates || !drives && CratesOf(store.Company.id) >= Rules.most_crates_company)
            {
                return TooMany;
            }
            int want = Math.Min(ToPack(f), CrateMost(f.item));
            if (want <= 0)
            {
                return f.Open == 0 ? "Everything is packed." : "All crates for " + NameOf(f.buyer) + " are packed. They wait for whoever fetches them.";
            }
            LifeChange change = new LifeChange();
            List<IGoodsStore> from = Together(store);
            int number = TakeFor(change, from, f.item, want, out string item, out int mark);
            if (number <= 0)
            {
                return store.Company.name + " has none of it here now.";
            }
            Crate c = new Crate
            {
                id = nextCrate++, company = f.seller, item = item, amount = number, mark = mark, place = CratePlace.Carried, holder = player.owner, at = life.Where(player.client) ?? store.Place,
                freight = f.id, made = life.Now()
            };
            crates.Add(c.id, c);
            if (drives)
            {
                HandOver(change, f, c);
            }
            Write(change, c);
            life.Store(change);
            for (int i = 0; i < from.Count; i++)
            {
                from[i].Changed();
            }
            Changed(f);
            Show(player, true);
            string text = Carrying(c, f);
            EndIfDone(f);
            return text;
        }

        private string Carrying(Crate c, FreightOrder f)
        {
            if (c == null)
            {
                return null;
            }
            int left = f.Open > 0 && c.company == f.buyer ? f.Open : ToPack(f);
            return "You carry a crate with " + ItemService.Amount(c.item, c.amount) + " for " + NameOf(f.buyer) + ". " + (left > 0 ? CratesText(f.item, left) + " to go." : "That is the last one.");
        }

        private Crate ReadyNear(FreightOrder f, Vector3 here)
        {
            Crate best = null;
            float nearest = 12f * 12f;
            foreach (Crate c in crates.Values)
            {
                float far = c.place == CratePlace.Ground && IsReady(c, f) ? (c.at - here).sqrMagnitude : float.MaxValue;
                if (far < nearest)
                {
                    nearest = far;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>A crate goes from the supplier to whoever brings it, as part of a change: the supplier is paid for it now.</summary>
        private void HandOver(LifeChange change, FreightOrder f, Crate c)
        {
            f.packed += c.amount;
            c.company = f.buyer;
            if (f.way == FreightWay.Fetch)
            {
                // Who fetches it has it: from here on it is an ordinary crate of the buyer.
                f.arrived += c.amount;
                c.freight = 0;
                fetched.Add(c.id);
            }
            PaySeller(change, f, c.amount);
            Write(change, f);
        }

        /// <summary>Crates that were fetched from a supplier since the server started, to know that they have to go home.</summary>
        private readonly HashSet<long> fetched = new HashSet<long>();

        /// <summary>Nothing left to pack and nothing on the way.</summary>
        private string EndIfDone(FreightOrder f)
        {
            return f != null && f.Open == 0 && f.Travelling == 0 && orders.ContainsKey(f.id) ? Close(f, f.way == FreightWay.Fetch ? "fetched" : f.arrived > 0 ? "delivered" : "ended") : null;
        }

        /// <summary>
        /// The open order that an ordinary crate of a supplier is good for: farmers pack crates without thinking of the order. With more in it than was ordered it
        /// only counts when <paramref name="more"/> is true; see <see cref="Split"/>.
        /// </summary>
        private FreightOrder Belongs(Crate c, Func<FreightOrder, bool> also, bool more = false)
        {
            if (c.freight != 0 || c.company == 0)
            {
                return null;
            }
            FreightOrder part = null;
            foreach (FreightOrder f in orders.Values)
            {
                if (f.seller != c.company || f.way == FreightWay.Courier || f.state == FreightState.Asked || !Suits(f.item, c.item) || !also(f))
                {
                    continue;
                }
                int open = ToPack(f);
                if (open >= c.amount)
                {
                    return f;
                }
                part = part == null && more && open > 0 ? f : part;
            }
            return part;
        }

        /// <summary>What is too much for an order stays with the supplier, in a crate of its own at the same place.</summary>
        private void Split(LifeChange change, Crate c, int keep, Vector3 here)
        {
            if (keep <= 0 || keep >= c.amount)
            {
                return;
            }
            bool carried = c.place == CratePlace.Carried;
            Crate rest = new Crate
            {
                id = nextCrate++, company = c.company, item = c.item, amount = c.amount - keep, mark = c.mark, place = carried ? CratePlace.Ground : c.place, holder = carried ? 0 : c.holder,
                at = carried ? here : c.at, yaw = c.yaw, made = life.Now()
            };
            c.amount = keep;
            crates.Add(rest.id, rest);
            Write(change, rest);
            CrateChanged?.Invoke(rest.id, rest);
        }

        // ---------------------------------------------------------------- after a start

        private bool repaired;

        /// <summary>
        /// Once after a start: puts right what older versions left behind. Orders that waited for an answer are accepted, crates of orders that are gone are free
        /// again, and ordinary crates of a supplier that were already loaded count for the order they were meant for. No goods and no money change here.
        /// </summary>
        public void Repair()
        {
            if (repaired)
            {
                return;
            }
            repaired = true;
            LifeChange change = new LifeChange();
            foreach (FreightOrder f in orders.Values)
            {
                if (f.state == FreightState.Asked)
                {
                    f.state = FreightState.Accepted;
                    f.due = life.Now().AddHours(TimeFor(f.way));
                    Write(change, f);
                }
            }
            int free = 0;
            int joined = 0;
            foreach (Crate c in crates.Values)
            {
                if (c.freight > 0 && !orders.ContainsKey(c.freight))
                {
                    c.freight = 0;
                    Write(change, c);
                    free++;
                }
                FreightOrder f = c.place == CratePlace.Vehicle ? Belongs(c, o => true) : null;
                if (f != null)
                {
                    c.freight = f.id;
                    Write(change, c);
                    joined++;
                }
            }
            if (!change.Empty)
            {
                life.Store(change);
                LifeWorld.Log("Freight: " + orders.Count + " open orders, " + joined + " loaded crates found their order, " + free + " crates of old orders are free.");
            }
        }
    }
}
