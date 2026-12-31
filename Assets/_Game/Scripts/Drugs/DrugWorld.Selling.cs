using System;
using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Player;
using CityGame.Town;
using CityGame.Rides;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>
    /// Selling: from hand to hand to another player, to the few people of the town who want it, and in bulk to the dealer at the docks for less. What the
    /// computer buys from one person in a day has a limit, so this never becomes a machine that makes money.
    /// </summary>
    public sealed partial class DrugWorld
    {
        private const float PersonMetres = 3.4f;
        private const double OfferSeconds = 60d;

        private sealed class Offer
        {
            public long from;
            public long to;
            public string item;
            public long cents;
            public double until;
        }

        private readonly List<Offer> offers = new List<Offer>();

        /// <summary>People of the town who were asked already: nobody is asked twice.</summary>
        private readonly HashSet<ushort> asked = new HashSet<ushort>();

        // Replaceable for the self-tests.
        public Func<ulong, float> FacingOf = DefaultFacing;
        public Func<Vector3, Vector3, bool> HasRoom = DefaultRoom;

        /// <summary>Who of the town somebody looks at, from close by.</summary>
        public Func<ulong, TownAgent> Faces;

        private static float DefaultFacing(ulong client)
        {
            NetworkObject body = PlayerRegistry.Get(client);
            return body != null ? body.transform.eulerAngles.y : 0f;
        }

        private static bool DefaultRoom(Vector3 here, Vector3 at)
        {
            Vector3 chest = here + Vector3.up * 1f;
            return StandSpots.Floor(at + Vector3.up * 0.5f, 0.3f, 1f, out _) && !Physics.Linecast(chest, at + Vector3.up * 1f, Vehicles.VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore)
                && !Physics.CheckBox(at + Vector3.up * 1f, new Vector3(0.45f, 0.8f, 0.45f), Quaternion.identity, Vehicles.VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        // ---------------------------------------------------------------- limits

        private void NewDay(DrugUser u)
        {
            string today = DutchTime.Day(life.Now());
            if (u.soldDay != today)
            {
                u.soldDay = today;
                u.soldDealer = 0;
                u.soldBuyers = 0;
            }
        }

        public long PriceOf(ItemDef def, bool dealer)
        {
            return Mathf.RoundToInt((dealer ? Rules.dealer_cents : Rules.buyer_cents) * (1f + Rules.star_percent * 0.01f * (def.star - 1)));
        }

        private ItemDef FirstPortion(long owner)
        {
            Pack pack = life.Items.PackOf(owner);
            for (int slot = 0; slot < pack.Size; slot++)
            {
                ItemDef def = Items.Find(pack.ItemAt(slot));
                if (DrugBook.Portion(def) != null)
                {
                    return def;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- the menu with people

        public void PersonRows(LifePlayer player, MenuPage page)
        {
            bool police = player.duty == Jobs.Police;
            if (police)
            {
                PoliceRows(player, page);
                return;
            }
            Offer mine = OfferFor(player);
            if (mine != null)
            {
                ItemDef offered = Items.Find(mine.item);
                page.Item("Buy " + offered.name + " for " + Money.Format(mine.cents) + " in cash", "drug buy", offered);
                page.Button("No, thank you", "drug no");
            }
            ItemDef portion = FirstPortion(player.owner);
            if (portion == null)
            {
                return;
            }
            LifePlayer near = life.Player(life.InFrontOf(player.client));
            if (near != null)
            {
                page.Item("Quietly offer " + portion.name + " to this person", "drug offer " + near.owner, portion);
            }
            if (TownBuyer(player) != null)
            {
                page.Item("Quietly offer " + portion.name + " to this person", "drug town", portion);
            }
        }

        private TownAgent TownBuyer(LifePlayer player)
        {
            TownAgent a = Faces != null ? Faces(player.client) : life.Town.AimedAt(player.client, PersonMetres);
            return a != null && a.look.kind == TownKind.Person && !a.busy ? a : null;
        }

        private Offer OfferFor(LifePlayer player)
        {
            double now = life.Clock();
            offers.RemoveAll(o => now > o.until);
            return offers.Find(o => o.to == player.owner);
        }

        public string PersonAct(LifePlayer player, string act)
        {
            if (act.StartsWith("offer ", StringComparison.Ordinal))
            {
                life.GoTo("drugoffer:" + act.Substring(6));
                return null;
            }
            switch (act)
            {
                case "buy": return Buy(player);
                case "no":
                    offers.RemoveAll(o => o.to == player.owner);
                    return "You said no.";
                case "town": return AskTown(player);
                default: return player.duty == Jobs.Police ? PoliceAct(player, act) : null;
            }
        }

        // ---------------------------------------------------------------- hand to hand

        private MenuPage OfferPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Offer something quietly", text = "They pay in cash. Type the price of one portion in euros.", input = "Price" };
            Pack pack = life.Items.PackOf(player.owner);
            HashSet<string> shown = new HashSet<string>();
            for (int slot = 0; slot < pack.Size; slot++)
            {
                ItemDef def = Items.Find(pack.ItemAt(slot));
                if (DrugBook.Portion(def) != null && shown.Add(def.id))
                {
                    page.Item("Offer " + def.name, "typed " + def.id, def);
                }
            }
            return page;
        }

        private string OfferAct(LifePlayer player, string arg, string act, string typed)
        {
            LifePlayer other = long.TryParse(arg, out long owner) ? life.Player(life.ClientOf(owner)) : null;
            ItemDef def = act.StartsWith("typed ", StringComparison.Ordinal) ? Items.Find(act.Substring(6)) : null;
            if (other == null || !Close(player, other))
            {
                return "They are too far away.";
            }
            if (DrugBook.Portion(def) == null || !life.Items.Has(player.owner, def.id))
            {
                return null;
            }
            if (!Money.TryParseEuros(typed, 1000, out long cents) || cents <= 0)
            {
                return "Type a price from 0.01 to 1000 euros.";
            }
            offers.RemoveAll(o => o.to == owner || o.from == player.owner);
            offers.Add(new Offer { from = player.owner, to = owner, item = def.id, cents = cents, until = life.Clock() + OfferSeconds });
            life.Tell(other.client, "Somebody next to you whispers: \"" + def.name + ", " + Money.Format(cents) + "?\" Answer with the menu for people (Q).");
            life.GoTo(string.Empty);
            return "You offered " + def.name + " for " + Money.Format(cents) + ".";
        }

        private bool Close(LifePlayer a, LifePlayer b)
        {
            Vector3? here = life.Where(a.client);
            Vector3? there = life.Where(b.client);
            return here.HasValue && there.HasValue && (here.Value - there.Value).sqrMagnitude < 4f * 4f;
        }

        private string Buy(LifePlayer player)
        {
            Offer o = OfferFor(player);
            LifePlayer seller = o != null ? life.Player(life.ClientOf(o.from)) : null;
            if (seller == null || !Close(player, seller) || life.Blocked(seller.client) != null)
            {
                return "They are gone.";
            }
            offers.Remove(o);
            ItemDef def = Items.Find(o.item);
            LifeChange change = new LifeChange();
            Pack to = life.Items.PackOf(player.owner);
            if (to.Room(def) < 1)
            {
                return "Your pockets are full.";
            }
            if (!life.Items.Has(seller.owner, def.id))
            {
                return "They do not have it any more.";
            }
            if (!Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, life.WalletOf(seller.client), MoneyKind.Cash, o.cents, "From hand to hand", change.money.Add))
            {
                return "You do not have " + Money.Format(o.cents) + " in cash.";
            }
            life.Items.PackOf(seller.owner).Take(def.id, 1, change);
            to.Put(def, 1, change);
            life.Items.Done(seller.owner, new LifeChange());
            life.Items.Done(player.owner, change);
            life.Tell(seller.client, "Sold: " + def.name + " for " + Money.Format(o.cents) + ".");
            return "You have it: " + def.name + ".";
        }

        // ---------------------------------------------------------------- the people of the town

        private string AskTown(LifePlayer player)
        {
            TownAgent a = TownBuyer(player);
            ItemDef def = FirstPortion(player.owner);
            if (a == null || def == null)
            {
                return "They walked on.";
            }
            if (asked.Count > 4000)
            {
                asked.Clear();
            }
            if (!asked.Add(a.look.id))
            {
                return "You asked this person already.";
            }
            DrugUser u = Of(player.owner);
            NewDay(u);
            life.Act(player);
            if (life.random.NextDouble() * 100d < Rules.buyer_percent)
            {
                if (u.soldBuyers >= Rules.buyers_per_day)
                {
                    return "\"Everybody has enough of your stuff today. Maybe tomorrow.\"";
                }
                return SoldToTown(player, u, a, def);
            }
            if (life.random.NextDouble() * 100d < Rules.report_percent)
            {
                Vector3 at = life.Where(player.client) ?? a.now.at;
                life.TownCrime("drug_dealing", at, player.owner, "offered " + def.name);
                life.Town.Tells(a, "drug_dealing", player);
                return "\"What? I am calling the police!\"";
            }
            a.Emote(Emotes.ShakeHead);
            return "They shake their head and walk on.";
        }

        private string SoldToTown(LifePlayer player, DrugUser u, TownAgent a, ItemDef def)
        {
            long cents = PriceOf(def, false);
            LifeChange change = new LifeChange();
            if (!life.Items.PackOf(player.owner).Take(def.id, 1, change)
                || !life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Cash, player, cents, "From hand to hand", change))
            {
                life.Items.Done(player.owner, change);
                return "They changed their mind.";
            }
            u.soldBuyers++;
            Write(u, change);
            life.Items.Done(player.owner, change);
            a.Emote(Emotes.Nod);
            return "They look around, and give you " + Money.Format(cents) + ". " + (Rules.buyers_per_day - u.soldBuyers) + " more today at most.";
        }

        // ---------------------------------------------------------------- the dealer at the docks

        private void AddDealerMenu()
        {
            life.AddMenu("docks", (p, a) => NearDealer(p) ? p.duty == Jobs.Police ? "\"I do not talk to the police. I only look at the ships.\"" : life.Blocked(p.client) : "They are too far away.", DealerPage, (p, a, act, t) => DealerAct(p, act));
            life.AddMenu("drugoffer", (p, a) => life.Blocked(p.client), OfferPage, OfferAct);
        }

        private bool NearDealer(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && (at.Value - DealerSpot.Place).sqrMagnitude < 3.5f * 3.5f;
        }

        private static readonly string[] DealerGoods = { DrugBook.Tent, DrugBook.Table };

        private MenuPage DealerPage(LifePlayer player, string arg)
        {
            DrugUser u = Of(player.owner);
            NewDay(u);
            MenuPage page = new MenuPage { title = "Somebody at the docks", text = "\"Seeds, a tent, a table: I ask nothing. And what you make, I buy. Cash only. " + Math.Max(0, Rules.dealer_per_day - u.soldDealer) + " more portions today.\"" };
            life.Crime.RequestRows(player, page);
            Pack pack = life.Items.PackOf(player.owner);
            HashSet<string> shown = new HashSet<string>();
            for (int slot = 0; slot < pack.Size; slot++)
            {
                ItemDef def = Items.Find(pack.ItemAt(slot));
                if (DrugBook.Portion(def) != null && shown.Add(def.id))
                {
                    int n = Math.Min(pack.Count(def.id), Rules.dealer_per_day - u.soldDealer);
                    if (n > 0)
                    {
                        page.Item("Sell " + n + " x " + def.name + " for " + Money.Format(n * PriceOf(def, true)), "sell " + def.id, def);
                    }
                }
            }
            for (int i = 0; i < DrugBook.All.Length; i++)
            {
                ItemDef seeds = Items.Find(DrugBook.All[i].Seeds);
                life.Crime.DockRow(page, seeds, 1, Rules.seeds_cents, "buy", ", for " + DrugBook.All[i].name);
            }
            for (int i = 0; i < DealerGoods.Length; i++)
            {
                ItemDef def = Items.Find(DealerGoods[i]);
                life.Crime.DockRow(page, def, 1, GoodsCents(def.id), "buy");
            }
            life.Crime.MarketRows(player, page);
            return page;
        }

        private int GoodsCents(string item)
        {
            return item == DrugBook.Tent ? Rules.tent_cents : item == DrugBook.Table ? Rules.table_cents : Rules.seeds_cents;
        }

        private string DealerAct(LifePlayer player, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length == 2 && parts[0] == "fetch" && long.TryParse(parts[1], out long request))
            {
                return life.Crime.Fetch(player, request);
            }
            ItemDef def = parts.Length == 2 ? Items.Find(parts[1]) : null;
            Pack pack = life.Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            if (def != null && parts[0] == "sell" && DrugBook.Portion(def) != null)
            {
                DrugUser u = Of(player.owner);
                NewDay(u);
                int n = Math.Min(pack.Count(def.id), Rules.dealer_per_day - u.soldDealer);
                long cents = n * PriceOf(def, true);
                if (n <= 0 || cents <= 0 || !life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Cash, player, cents, "At the docks", change))
                {
                    return n <= 0 ? "\"Enough for today.\"" : null;
                }
                pack.Take(def.id, n, change);
                u.soldDealer += n;
                Write(u, change);
                life.Items.Done(player.owner, change);
                return "\"Good. Here: " + Money.Format(cents) + ".\"";
            }
            bool seeds = def != null && Array.Exists(DrugBook.All, d => d.Seeds == def.id);
            bool mine = seeds || def != null && Array.IndexOf(DealerGoods, def.id) >= 0;
            if (mine && parts[0] == "ask")
            {
                return life.Crime.AskFor(player, def, 1, GoodsCents(def.id));
            }
            if (def != null && (parts[0].EndsWith("weapon", StringComparison.Ordinal) || parts[0] == "ask"))
            {
                return life.Crime.MarketAct(player, act);
            }
            if (!mine || parts[0] != "buy")
            {
                return null;
            }
            if (life.Crime.Docks.Amount(def.id) <= 0)
            {
                return "\"Somebody just took the last one.\"";
            }
            if (pack.Room(def) < 1)
            {
                return "Your pockets are full.";
            }
            if (!Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, GoodsCents(def.id), "At the docks", change.money.Add))
            {
                return "\"Cash only. Come back when you have it.\"";
            }
            pack.Put(def, 1, change);
            life.Crime.Docks.Sell(def.id, change);
            life.Items.Done(player.owner, change);
            return "\"You did not get this from me.\" " + def.name + " is in your pocket.";
        }
    }
}
