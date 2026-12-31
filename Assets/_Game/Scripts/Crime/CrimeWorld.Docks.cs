using System;
using System.Collections.Generic;
using CityGame.Drugs;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>The stock of the dealer at the docks, and what he gets for somebody who asks and pays more. That arrives in real time, also while the player is away.</summary>
    public sealed partial class CrimeWorld
    {
        public static readonly string[] Commands = { "docks" };
        public const string Help = "  docks [ready|hour]                   stock of the dealer at the docks; what was asked for is there now; an hour passes for his stock\n";

        private sealed class DockRequest
        {
            public long id;
            public long owner;
            public string item;
            public int amount;
            public long paid;
            public DateTime ready;
            public bool told;
        }

        private readonly List<DockRequest> requests = new List<DockRequest>();

        public DockStock Docks { get; private set; }

        private DockRules DockRules => life.config.docks;

        partial void LoadDocks(LifeData data)
        {
            Docks = new DockStock(life, data);
            foreach (LifeRow r in data.Rows(CrimeTables.DockRequests))
            {
                requests.Add(new DockRequest { id = Seen(r.Long(0)), owner = r.Long(1), item = r.Text(2), amount = Math.Max(1, r.Int(3)), paid = r.Long(4), ready = r.Time(5) ?? DateTime.UtcNow });
            }
        }

        /// <summary>What it costs to have him get one box of something.</summary>
        public long RequestCents(long price)
        {
            return price + (long)Math.Ceiling(price * (double)DockRules.request_fee_percent / 100d);
        }

        /// <summary>One thing on his page: to buy when he has it, to ask for when he does not.</summary>
        public void DockRow(MenuPage page, ItemDef def, int box, long price, string buy, string what = "")
        {
            string name = (box > 1 ? box + " " : string.Empty) + def.name + what;
            int left = Docks.Amount(def.id);
            if (left > 0)
            {
                page.Item(name + ": " + Money.Format(price) + " (" + left + " left)", buy + " " + def.id, def);
                return;
            }
            page.rows.Add(new MenuRow
            {
                text = "Ask for " + name + ", he has none: " + Money.Format(RequestCents(price)) + ", here in about " + About(DockRules.request_minutes), act = "ask " + def.id, icon = def.icon,
                colour = def.colour, sure = true
            });
        }

        /// <summary>What this person asked for: ready to take, or still on the way.</summary>
        public void RequestRows(LifePlayer player, MenuPage page)
        {
            for (int i = 0; i < requests.Count; i++)
            {
                DockRequest r = requests[i];
                ItemDef def = r.owner == player.owner ? Items.Find(r.item) : null;
                if (def == null)
                {
                    continue;
                }
                string name = (r.amount > 1 ? r.amount + " " : string.Empty) + def.name;
                if (r.ready <= life.Now())
                {
                    page.Item("Take what you asked for: " + name, "fetch " + r.id, def);
                }
                else
                {
                    page.Line(name + " is on its way, here in about " + About((float)(r.ready - life.Now()).TotalMinutes) + ".");
                }
            }
        }

        private static string About(float minutes)
        {
            int whole = Mathf.Max(1, Mathf.CeilToInt(minutes));
            return whole >= 55 && whole <= 65 ? "an hour" : whole < 120 ? whole + (whole == 1 ? " minute" : " minutes") : Mathf.RoundToInt(whole / 60f) + " hours";
        }

        /// <summary>He gets one: the whole price is paid now, in cash.</summary>
        public string AskFor(LifePlayer player, ItemDef def, int box, long price)
        {
            if (Docks.Amount(def.id) > 0)
            {
                return "\"I have that here.\"";
            }
            int open = 0;
            for (int i = 0; i < requests.Count; i++)
            {
                open += requests[i].owner == player.owner ? 1 : 0;
            }
            if (open >= DockRules.requests_per_person)
            {
                return "\"First take what I am getting for you.\"";
            }
            CrimePerson p = Of(player.owner);
            NewGunDay(p);
            bool gun = Weapons.IsGun(def.id);
            if (gun && p.guns >= Rules.market_guns_per_day)
            {
                return "\"No more guns today. Two would be noticed.\"";
            }
            long cents = RequestCents(price);
            if (CashOf(player) < cents)
            {
                return "\"Cash only, and all of it now. Come back when you have it.\"";
            }
            LifeChange change = new LifeChange();
            SpendDirty(player, cents, change);
            if (!Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, cents, "At the docks", change.money.Add))
            {
                return "\"Not now.\"";
            }
            float spread = DockRules.request_spread_percent * 0.01f;
            float minutes = DockRules.request_minutes * (1f + spread * (2f * (float)life.random.NextDouble() - 1f));
            DockRequest r = new DockRequest { id = nextId++, owner = player.owner, item = def.id, amount = box, paid = cents, ready = life.Now().AddMinutes(minutes) };
            requests.Add(r);
            change.Write(CrimeTables.DockRequests, r.id, r.owner, r.item, r.amount, r.paid, r.ready);
            Docks.Ask(def.id, change);
            if (gun)
            {
                p.guns++;
                Write(p, change);
            }
            life.Items.Done(player.owner, change);
            LifeWorld.Log("Crime: account " + player.owner + " asked for " + box + " x " + def.id + " at the docks for " + cents + " cents.");
            return "\"I know somebody. Come back in about " + About(DockRules.request_minutes) + ". I keep it for you.\"";
        }

        public string Fetch(LifePlayer player, long id)
        {
            DockRequest r = requests.Find(one => one.id == id && one.owner == player.owner);
            ItemDef def = r != null ? Items.Find(r.item) : null;
            if (def == null)
            {
                return null;
            }
            if (r.ready > life.Now())
            {
                return "\"It is not here yet.\"";
            }
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(def) < r.amount)
            {
                return "\"How would you carry that? I keep it for you.\" " + (WhyNotCarry(pack, def) ?? "Your pockets are full.");
            }
            LifeChange change = new LifeChange();
            pack.Put(def, r.amount, change);
            requests.Remove(r);
            change.Delete(CrimeTables.DockRequests, r.id);
            life.Items.Done(player.owner, change);
            return "\"Here it is. You did not get this from me.\" " + def.name + (Weapons.IsGun(def.id) ? " is in your pocket. It is empty: press the reload key." : " is in your pocket.");
        }

        partial void DocksSecond()
        {
            for (int i = 0; i < requests.Count; i++)
            {
                if (!requests[i].told && requests[i].ready <= life.Now() && life.Online(requests[i].owner))
                {
                    requests[i].told = true;
                    life.TellOwner(requests[i].owner, "A message without a name: \"I have what you asked for. You know where.\"");
                }
            }
        }

        partial void LeaveDocks(LifePlayer player)
        {
            // Told again when they come back.
            for (int i = 0; i < requests.Count; i++)
            {
                requests[i].told &= requests[i].owner != player.owner;
            }
        }

        public string Admin(string by, string name, List<string> args)
        {
            if (name != "docks")
            {
                return null;
            }
            string what = args.Count > 0 ? args[0] : string.Empty;
            if (what == "ready")
            {
                LifeChange change = new LifeChange();
                for (int i = 0; i < requests.Count; i++)
                {
                    DockRequest r = requests[i];
                    r.ready = life.Now() < r.ready ? life.Now() : r.ready;
                    change.Write(CrimeTables.DockRequests, r.id, r.owner, r.item, r.amount, r.paid, r.ready);
                }
                life.Store(change);
                life.LogAdmin(by, "docks ready");
                return requests.Count + " requests are ready.";
            }
            if (what == "hour")
            {
                life.LogAdmin(by, "docks hour");
                LifeChange change = new LifeChange();
                Docks.Pass(Goods(), DockRules.restock_minutes, change);
                life.Store(change);
            }
            List<string> rows = new List<string>();
            foreach (string item in Goods())
            {
                rows.Add(item + "\t" + Docks.Amount(item) + " here\twants " + Docks.Wanted(item));
            }
            foreach (DockRequest r in requests)
            {
                rows.Add("asked: " + r.amount + " x " + r.item + "\t" + life.Person(r.owner).username + "\t" + (r.ready <= life.Now() ? "ready" : "in " + About((float)(r.ready - life.Now()).TotalMinutes)));
            }
            return string.Join("\n", rows);
        }

        private List<string> Goods()
        {
            List<string> goods = new List<string>();
            for (int i = 0; i < DrugBook.All.Length; i++)
            {
                goods.Add(DrugBook.All[i].Seeds);
            }
            goods.Add(DrugBook.Tent);
            goods.Add(DrugBook.Table);
            for (int i = 0; i < Rules.market.Length; i++)
            {
                goods.Add(Rules.market[i].item);
            }
            return goods;
        }
    }
}
