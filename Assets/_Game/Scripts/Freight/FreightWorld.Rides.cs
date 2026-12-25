using System;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Freight
{
    /// <summary>Who drives an order: taking it from the board, fetching the goods at the supplier, and what a delivery company asks. Also the harbour that buys.</summary>
    public sealed partial class FreightWorld
    {
        /// <summary>This person may handle the goods of an order on their way.</summary>
        public bool Drives(long owner, FreightOrder f)
        {
            if (f.way == FreightWay.Fetch)
            {
                Company buyer = Companies.Find(f.buyer);
                return f.state == FreightState.Accepted && buyer != null && buyer.May(owner, Handles);
            }
            Company carrier = f.way == FreightWay.Carrier ? Companies.Find(f.carrier) : null;
            return f.state == FreightState.Riding && f.way != FreightWay.Courier && (f.driver == owner || carrier != null && carrier.May(owner, Rights.Drive));
        }

        public string TakeRide(LifePlayer player, FreightOrder f)
        {
            string no = life.Blocked(player.client);
            if (no != null || f == null || f.state != FreightState.Accepted || f.way != FreightWay.Board && f.way != FreightWay.Carrier)
            {
                return no ?? "Somebody was faster.";
            }
            if (!Licence(player.owner))
            {
                return "You need a driving licence for that.";
            }
            Company carrier = f.way == FreightWay.Carrier ? Companies.Find(f.carrier) : null;
            if (f.way == FreightWay.Carrier && (carrier == null || carrier.closed || carrier.frozen || !carrier.May(player.owner, Rights.Drive)))
            {
                return "That is for drivers of " + NameOf(f.carrier) + ".";
            }
            long guarantee = Each(f) * f.Open;
            LifeChange change = new LifeChange();
            string from = carrier != null ? AccountOf(carrier.id) : life.WalletOf(player.client);
            if (!CompanyWorld.Move(from, MoneyKind.Bank, CompanyWorld.Escrow, MoneyKind.Bank, guarantee, "Guarantee for a delivery", change))
            {
                return "The guarantee is " + Money.Format(guarantee) + ", and that is not in the " + (carrier != null ? "account of " + carrier.name : "bank account") + ".";
            }
            f.guarantee = guarantee;
            f.driver = player.owner;
            f.state = FreightState.Riding;
            f.due = life.Now().AddMinutes(Rules.ride_minutes);
            Write(change, f);
            Companies.BookFreight(change, f.carrier, "guarantee", -guarantee, player.owner, "Guarantee for " + ItemService.Amount(f.item, f.amount));
            life.Store(change);
            Changed(f);
            return "The delivery is yours: fetch it at " + NameOf(f.seller) + " and bring it to " + NameOf(f.buyer) + " within " + Math.Round(Rules.ride_minutes) + " minutes.";
        }

        /// <summary>As long as nothing is packed a driver can give it back.</summary>
        public string DropRide(LifePlayer player, FreightOrder f)
        {
            if (f == null || f.state != FreightState.Riding || f.way == FreightWay.Courier || !Drives(player.owner, f) || f.packed > 0)
            {
                return "That is not possible any more.";
            }
            LifeChange change = new LifeChange();
            CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, DriverAccount(f), MoneyKind.Bank, f.guarantee, "Guarantee back", change);
            Companies.BookFreight(change, f.carrier, "guarantee", f.guarantee, player.owner, "Guarantee back");
            f.guarantee = 0;
            f.driver = 0;
            f.state = FreightState.Accepted;
            f.due = life.Now().AddHours(Rules.answer_hours);
            Write(change, f);
            life.Store(change);
            Changed(f);
            return "Somebody else can take it now. Your guarantee is back.";
        }

        /// <summary>At the storage of the supplier: a crate for this order. The supplier is paid for exactly what is in it.</summary>
        public string Collect(LifePlayer player, FreightOrder f, IGoodsStore store)
        {
            string no = Free(player);
            if (no != null || f == null || store == null || !store.Main || store.Company.id != f.seller || !Drives(player.owner, f))
            {
                return no ?? "Stand at the storage of the supplier.";
            }
            if (store.Company.frozen || crates.Count >= Rules.most_crates)
            {
                return store.Company.frozen ? "The town froze this company." : TooMany;
            }
            string item = GoodEnough(i => AmountIn(store, i), f.item, 1) ?? f.item;
            int number = Math.Min(Math.Min(f.Open, CrateMost(item)), AmountIn(store, item));
            if (number <= 0)
            {
                return f.Open == 0 ? "Everything is packed." : "The supplier has none of it here now.";
            }
            LifeChange change = new LifeChange();
            bool own = f.way == FreightWay.Fetch;
            Crate c = Fill(player, store, item, number, f.buyer, own ? 0 : f.id, change);
            if (c == null)
            {
                return "The supplier has none of it here now.";
            }
            f.packed += number;
            f.arrived += own ? number : 0;
            PaySeller(change, f, number);
            Write(change, f);
            life.Store(change);
            store.Changed();
            Changed(f);
            Show(player, true);
            string left = f.Open > 0 ? " " + f.Open + " more to fetch." : " That is all of it.";
            if (own && f.Open == 0)
            {
                Close(f, "fetched");
            }
            return "You carry a crate with " + ItemService.Amount(c.item, number) + " for " + NameOf(c.company) + "." + left;
        }

        // ---------------------------------------------------------------- the price of a delivery company

        public string SetDelivery(LifePlayer player, Company c, bool start, string typed)
        {
            if (!c.Can(Ability.Delivers) || !c.May(player.owner, Rights.Prices))
            {
                return "Only a delivery company has prices for bringing things.";
            }
            int most = start ? Rules.most_start_cents : Rules.most_km_cents;
            if (!Money.TryParseEuros(typed, out long cents) || cents < 0 || cents > most)
            {
                return "Type an amount from 0 to " + Money.Format(most) + ".";
            }
            (long start, long km) now = prices.TryGetValue(c.id, out (long, long) had) ? had : (0L, 0L);
            now = start ? (cents, now.km) : (now.start, cents);
            prices[c.id] = now;
            LifeChange change = new LifeChange();
            change.Write(FreightTables.Carriers, c.id, now.start, now.km);
            life.Store(change);
            return c.name + " asks " + Money.Format(now.start) + " and " + Money.Format(now.km) + " for each kilometre.";
        }

        // ---------------------------------------------------------------- the harbour buys

        /// <summary>What the harbour pays for one: always less than what the same thing costs anywhere, or somebody could live from carrying crates to and fro.</summary>
        public long HarbourPrice(string item)
        {
            GoodsEntry e = life.config.goods.Of(item);
            ItemDef def = Items.Find(item);
            if (e == null || def == null || e.export_percent <= 0f || e.export_per_day <= 0)
            {
                return 0;
            }
            float star = life.config.goods.StarPercent(def.star);
            long price = CompanyRules.Part(e.cents, e.export_percent * star / 100f);
            long buys = Companies.WholesalePrice(def.plain);
            return buys > 0 ? Math.Min(price, CompanyRules.Part(buys, Rules.export_most_percent * star / 100f)) : price;
        }

        /// <summary>Of one kind of goods, all stars together, for the whole town.</summary>
        public int HarbourLeft(string item)
        {
            GoodsEntry e = life.config.goods.Of(item);
            string plain = Items.Find(item)?.plain ?? item;
            int had = harbour.TryGetValue(plain, out (string day, int amount) b) && b.day == DutchTime.Day(life.Now()) ? b.amount : 0;
            return e == null ? 0 : Math.Max(0, (int)(e.export_per_day * (double)life.TownRules.Number(HarbourRule) / 100d) - had);
        }

        public string SellToHarbour(LifePlayer player, Company c)
        {
            string no = life.Blocked(player.client);
            Crate crate = CarriedBy(player.owner);
            if (no != null || !life.CanReach(player.client, DeskKind.Wholesale))
            {
                return no ?? "Walk up to the wholesale desk in the harbour first.";
            }
            if (crate == null || c == null || crate.company != c.id || crate.freight != 0 || !c.May(player.owner, Rights.Order | Rights.Prices | Rights.Drive))
            {
                return "Carry a crate of " + (c != null ? c.name : "your company") + " to this desk.";
            }
            long price = HarbourPrice(crate.item);
            int number = Math.Min(crate.amount, HarbourLeft(crate.item));
            if (c.frozen || price <= 0 || number <= 0)
            {
                return c.frozen ? "The town froze this company." : price <= 0 ? "The harbour does not buy that." : "The harbour has enough of that today. Tomorrow it buys again.";
            }
            string plain = Items.Find(crate.item).plain;
            string today = DutchTime.Day(life.Now());
            LifeChange change = new LifeChange();
            long cents = price * number;
            string what = ItemService.Amount(crate.item, number);
            if (!CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, AccountOf(c.id), MoneyKind.Bank, cents, "Harbour: " + what, change))
            {
                return "The harbour cannot pay now.";
            }
            int had = harbour.TryGetValue(plain, out (string day, int amount) b) && b.day == today ? b.amount : 0;
            harbour[plain] = (today, had + number);
            change.Write(FreightTables.Harbour, plain, today, had + number);
            Companies.BookFreight(change, c.id, "harbour", cents, player.owner, what + " to the harbour");
            Companies.SettleOwed(change, c.id);
            Lessen(change, crate, number);
            life.Store(change);
            Companies.ShowGoods(c.id);
            if (Find(crate.id) == null)
            {
                Show(player, false);
            }
            return "Sold: " + what + " for " + Money.Format(cents) + ".";
        }
    }
}
