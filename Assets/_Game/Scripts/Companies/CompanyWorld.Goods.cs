using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Characters;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>What goods are worth, and what happens to them with time: food goes off, slower in a fridge.</summary>
    public sealed partial class CompanyWorld
    {
        private const float SpoilEvery = 20f;

        private float spoilIn = SpoilEvery;

        // ---------------------------------------------------------------- worth

        /// <summary>The most that town people pay for something, or 0 when they do not buy it in a shop.</summary>
        public long MarketPrice(string item)
        {
            ClothesKind clothes = ClothesCatalog.Of(item);
            if (clothes != null)
            {
                return DesignItem.Of(item) == 0 ? Fashion.Of(clothes).cents : Math.Max(1, CompanyRules.Part(Fashion.Of(clothes).cents, Fashion.design_town_percent));
            }
            PriceEntry entry = PriceIn(life.config.shops.supermarket, item);
            return entry != null ? entry.cents : life.config.goods.TownBuys(item) ? life.config.goods.ValueOf(item) : 0;
        }

        /// <summary>What one is worth between companies and at the auction, also when town people do not buy it.</summary>
        public long WorthOf(string item)
        {
            long market = MarketPrice(item);
            return market > 0 ? market : life.config.goods.ValueOf(item);
        }

        /// <summary>
        /// What the harbour asks for one: a part of the supermarket's price, and more than its worth for things that players can make. 0 when it does not bring
        /// it. Only plain goods come in, never with more stars.
        /// </summary>
        public long WholesalePrice(string item)
        {
            ItemDef def = Items.Find(item);
            if (def == null || def.star > 1)
            {
                return 0;
            }
            if (def.clothes != null)
            {
                return Math.Max(1, CompanyRules.Part(Fashion.Of(def.clothes).cents, DesignItem.Of(item) == 0 ? Fashion.import_percent : Fashion.design_cost_percent));
            }
            FurnitureDesign piece = FurnitureBook.Of(item);
            if (piece != null)
            {
                return FurnitureBook.Made(piece) ? Math.Max(1, CompanyRules.Part(life.config.goods.ValueOf(piece.id), Furnish.company_import_percent)) : 0;
            }
            GoodsEntry goods = life.config.goods.Of(item);
            if (goods != null && goods.import_percent > 0f)
            {
                return Math.Max(1, CompanyRules.Part(goods.cents, goods.import_percent));
            }
            PriceEntry entry = PriceIn(life.config.shops.supermarket, item);
            return entry != null ? Math.Max(1, CompanyRules.Part(entry.cents, Rules.wholesale_percent)) : 0;
        }

        // ---------------------------------------------------------------- freshness

        /// <summary>Goods for later are kept here, and shelves are filled from here.</summary>
        internal static bool Stores(FittingKind kind)
        {
            return kind == FittingKind.Crate || kind == FittingKind.Fridge;
        }

        /// <summary>From before food could go off: as fresh as can be from now on.</summary>
        private int MarkOf(string item, int stored)
        {
            return stored == 0 ? Marks.Fresh(Items.Find(item), life.Now()) : stored;
        }

        /// <summary>The mark that goods get when they are put in a fitting.</summary>
        internal int MarkIn(Fitting f, int mark)
        {
            int now = Marks.Minute(life.Now());
            return f.kind != FittingKind.Fridge || mark <= now ? mark : now + (int)Math.Min(100000000d, Math.Floor((mark - now) * (double)life.config.goods.fridge_factor));
        }

        /// <summary>The mark that goods have when they leave a fitting.</summary>
        internal int MarkOut(Fitting f, int mark)
        {
            int now = Marks.Minute(life.Now());
            return f.kind != FittingKind.Fridge || mark <= now ? mark : now + (int)Math.Floor((mark - now) / (double)life.config.goods.fridge_factor);
        }

        /// <summary>Every now and then: food that went off becomes "spoiled food" where it is. Nothing disappears by itself; somebody has to throw it away.</summary>
        private void SpoilSecond()
        {
            spoilIn -= 1f;
            if (spoilIn > 0f)
            {
                return;
            }
            spoilIn = SpoilEvery;
            int now = Marks.Minute(life.Now());
            life.Items.Spoil(now);
            foreach (Company c in companies.Values)
            {
                Spoil(c, now);
            }
        }

        private void Spoil(Company c, int now)
        {
            LifeChange change = new LifeChange();
            int gone = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s == null || !Marks.Off(s.item, s.mark, now))
                    {
                        continue;
                    }
                    if (s.reserved > 0)
                    {
                        LetGo(f, p);
                    }
                    if (s.amount == 0)
                    {
                        s.mark = 0;
                        continue;
                    }
                    gone += s.amount;
                    f.places[p] = new StockPlace { item = Items.Spoiled, amount = s.amount };
                    WritePlace(change, f, p);
                }
            }
            for (int box = 0; box < c.boxes.Length; box++)
            {
                List<string> old = null;
                foreach (KeyValuePair<string, Pile> pair in c.boxes[box])
                {
                    if (Marks.Off(pair.Key, pair.Value.mark, now))
                    {
                        (old = old ?? new List<string>()).Add(pair.Key);
                    }
                }
                for (int i = 0; old != null && i < old.Count; i++)
                {
                    int amount = c.boxes[box][old[i]].amount;
                    gone += amount;
                    TakeFromBox(change, c, box, old[i], amount);
                    AddToBox(change, c, box, Items.Spoiled, amount, 0);
                }
            }
            if (gone == 0)
            {
                return;
            }
            Book(change, c, "spoiled", 0, 0, 0, gone + " things went off");
            life.Store(change);
            Floored(c);
            life.TellOwner(c.owner, gone + " things of " + c.name + " went off. Throw them away: spoiled food cannot be sold.");
        }

        /// <summary>
        /// Something went off while it was set apart: customers turn around, plates go back and baskets are emptied. Food never stays good longer because
        /// somebody has it in a basket or ordered it by phone.
        /// </summary>
        private void LetGo(Fitting f, int place)
        {
            for (int i = visits.Count - 1; i >= 0; i--)
            {
                ShopVisit v = visits[i];
                if (v.basket.Has(f, place))
                {
                    visits.RemoveAt(i);
                    Release(v.basket);
                    VisitChanged?.Invoke(v, false);
                }
            }
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                GuestOrder g = guests[i];
                if (g.basket == null || !g.basket.Has(f, place))
                {
                    continue;
                }
                if (g.customer == 0)
                {
                    PutBack(g);
                    continue;
                }
                life.TellOwner(g.customer, "What you ordered at " + g.company.name + " went off. Order something else.");
                SendAway(g, null);
            }
            leaving.Clear();
            foreach (KeyValuePair<ulong, Basket> pair in baskets)
            {
                if (pair.Value.Has(f, place))
                {
                    leaving.Add(pair.Key);
                }
            }
            for (int i = 0; i < leaving.Count; i++)
            {
                EmptyBasket(leaving[i], "Something in your basket just went off, so your things were put back.");
            }
        }

        /// <summary>Only spoiled food goes in the bin like this, so a wrong click never costs good things.</summary>
        private string ThrowAway(Company c, Fitting f, int place)
        {
            StockPlace s = f.places[place];
            if (s == null || s.item != Items.Spoiled || s.reserved > 0)
            {
                return null;
            }
            int amount = s.amount;
            f.places[place] = null;
            LifeChange change = new LifeChange();
            WritePlace(change, f, place);
            life.Store(change);
            Floored(c);
            return amount + " spoiled things are in the bin.";
        }

        // ---------------------------------------------------------------- stores

        /// <summary>Finds places with goods near a point, within a number of metres. Every part of the game with a store of its own adds one.</summary>
        public readonly List<Func<Vector3, float, IGoodsStore>> StoreFinders = new List<Func<Vector3, float, IGoodsStore>>();

        /// <summary>The nearest store of goods, or null: the crates in the building of a company, or the edge of a field.</summary>
        public IGoodsStore StoreNear(Vector3 at, float metres)
        {
            IGoodsStore best = null;
            float nearest = float.MaxValue;
            foreach (Company c in companies.Values)
            {
                if (c.premises == null || !c.Has(FittingKind.Crate, true))
                {
                    continue;
                }
                World.Island.IslandBuilding b = ShopFloor.Of(c.premises.building);
                // Inside a building it is always that building, never the neighbour, also with the back against the wall between them.
                float far = ShopFloor.Inside(b, at, 0f) ? float.MinValue : ShopFloor.Inside(b, at, 0.5f) ? -1000f : ShopFloor.Away(b, at);
                if (far <= metres && far < nearest)
                {
                    nearest = far;
                    best = new PremisesStore(this, c);
                }
            }
            for (int i = 0; i < StoreFinders.Count; i++)
            {
                IGoodsStore other = StoreFinders[i](at, metres);
                float far = other != null ? new Vector2(at.x - other.Place.x, at.z - other.Place.z).magnitude : float.MaxValue;
                if (far < nearest)
                {
                    nearest = far;
                    best = other;
                }
            }
            return best;
        }
    }
}
