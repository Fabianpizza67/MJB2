using System;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>Weapons from the dealer at the docks, how many somebody can carry, and the gun of an officer who lies on the ground.</summary>
    public sealed partial class CrimeWorld
    {
        private const float OfficerReach = 2.6f;
        private const int OfficerRounds = 7;

        /// <summary>How many more of a weapon somebody can carry, besides the free places in the pockets. The gear of the police has its own rules.</summary>
        public int CarryRoom(Pack pack, ItemDef def)
        {
            if (def.police)
            {
                return int.MaxValue;
            }
            if (Weapons.IsRounds(def.id))
            {
                return Math.Max(0, Rules.carry_rounds - pack.Count(Items.Ammo) - pack.Count(Items.Shells) - pack.Count(Items.RifleRounds));
            }
            if (Weapons.IsLong(def.id))
            {
                return Math.Max(0, Rules.carry_long_guns - pack.Count(Items.Shotgun) - pack.Count(Items.Rifle) - pack.Count(Items.Carbine));
            }
            return def.id == Items.DockPistol ? Math.Max(0, Rules.carry_pistols - pack.Count(Items.DockPistol)) : int.MaxValue;
        }

        /// <summary>Why this does not fit, in words, or null when it is only the pockets that are full.</summary>
        public string WhyNotCarry(Pack pack, ItemDef def)
        {
            return CarryRoom(pack, def) > 0 ? null : Weapons.IsRounds(def.id) ? "You cannot carry more than " + Rules.carry_rounds + " rounds." : Weapons.IsLong(def.id)
                ? "You cannot carry more long guns." : "You cannot carry more pistols.";
        }

        private string Today => life.Now().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private void NewGunDay(CrimePerson p)
        {
            if (p.gunsDay != Today)
            {
                p.gunsDay = Today;
                p.guns = 0;
            }
        }

        /// <summary>The rows of the dealer: weapons, and rounds by the box.</summary>
        public void MarketRows(LifePlayer player, MenuPage page)
        {
            if (life.IsNewHere(player.owner))
            {
                page.Line("\"The other things I have are not for somebody who just got off the boat. Come back later.\"");
                return;
            }
            for (int i = 0; i < Rules.market.Length; i++)
            {
                ItemDef def = Items.Find(Rules.market[i].item);
                if (def == null)
                {
                    continue;
                }
                int box = BoxOf(def.id);
                page.Item((box > 1 ? box + " " : string.Empty) + def.name + ": " + Money.Format(Rules.market[i].cents * box), "weapon " + def.id, def);
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < Rules.market.Length; i++)
            {
                ItemDef def = Items.Find(Rules.market[i].item);
                if (def != null && Weapons.IsGun(def.id) && pack.Count(def.id) > 0)
                {
                    page.Item("Sell your " + def.name.ToLowerInvariant() + ": " + Money.Format(BackCents(Rules.market[i].cents)), "sellweapon " + def.id, def);
                }
            }
        }

        private static int BoxOf(string item)
        {
            return Weapons.IsRounds(item) ? item == Items.Shells ? 8 : 12 : 1;
        }

        private long BackCents(long cents)
        {
            return (long)(cents * Rules.market_buy_percent * 0.01f);
        }

        /// <summary>One choice at the dealer. Null when it is not about weapons.</summary>
        public string MarketAct(LifePlayer player, string act)
        {
            string[] parts = act.Split(' ');
            ItemDef def = parts.Length == 2 ? Items.Find(parts[1]) : null;
            long cents = def != null ? Rules.PriceOf(def.id) : 0;
            if (cents <= 0 || life.IsNewHere(player.owner))
            {
                return null;
            }
            return parts[0] == "weapon" ? Buy(player, def, cents) : parts[0] == "sellweapon" && Weapons.IsGun(def.id) ? SellGun(player, def, cents) : null;
        }

        private string Buy(LifePlayer player, ItemDef def, long cents)
        {
            CrimePerson p = Of(player.owner);
            NewGunDay(p);
            bool gun = Weapons.IsGun(def.id);
            Pack pack = life.Items.PackOf(player.owner);
            int box = BoxOf(def.id);
            if (gun && p.guns >= Rules.market_guns_per_day)
            {
                return "\"No more guns today. Two would be noticed.\"";
            }
            if (pack.Room(def) < box)
            {
                return CarryRoom(pack, def) < box ? "\"How would you carry that? " + (WhyNotCarry(pack, def) ?? "You have enough rounds.") + "\"" : "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            long price = cents * box;
            SpendDirty(player, price, change);
            if (!Wallets.Service.TryTransferBundled(life.WalletOf(player.client), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, price, "At the docks", change.money.Add))
            {
                Clamp(player);
                return "\"Cash only. Come back when you have it.\"";
            }
            pack.Put(def, box, change);
            p.guns += gun ? 1 : 0;
            Write(p, change);
            life.Items.Done(player.owner, change);
            LifeWorld.Log("Crime: account " + player.owner + " bought " + box + " x " + def.id + " at the docks for " + price + " cents.");
            return "\"You did not get this from me.\" " + def.name + (gun ? " is in your pocket. It is empty: press the reload key." : " is in your pocket.");
        }

        private string SellGun(LifePlayer player, ItemDef def, long cents)
        {
            LifeChange change = new LifeChange();
            long price = BackCents(cents);
            if (!life.Items.PackOf(player.owner).Take(def.id, 1, change))
            {
                return "You do not have that.";
            }
            if (price > 0)
            {
                Wallets.Service.TryTransferBundled(WalletAccounts.External, MoneyKind.Cash, life.WalletOf(player.client), MoneyKind.Cash, price, "At the docks", change.money.Add);
            }
            life.Items.Done(player.owner, change);
            return "\"I will find somebody for it. Here: " + Money.Format(price) + ".\"";
        }

        /// <summary>Money that is stolen goes first where nobody asks.</summary>
        private void SpendDirty(LifePlayer player, long cents, LifeChange change)
        {
            CrimePerson p = Of(player.owner);
            if (p.dirty > 0)
            {
                p.dirty = Math.Max(0, p.dirty - cents);
                Write(p, change);
            }
        }

        partial void Clamp(LifePlayer player);

        // ---------------------------------------------------------------- the gun of an officer

        partial void TownRows(LifePlayer player, MenuPage page)
        {
            if (player.duty.Length == 0 && life.Town.OfficerDown(life.Where(player.client) ?? Vector3.zero, OfficerReach) != null)
            {
                page.Button("Take the gun of the officer on the ground", "crime officergun", true);
            }
            MoreTownRows(player, page);
        }

        partial void MoreTownRows(LifePlayer player, MenuPage page);

        private string TakeOfficerGun(LifePlayer player)
        {
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            TownAgent officer = player.duty.Length == 0 ? life.Town.OfficerDown(at, OfficerReach) : null;
            if (officer == null)
            {
                return "There is nobody here.";
            }
            ItemDef gun = Items.Find(Items.DockPistol);
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(gun) < 1)
            {
                return WhyNotCarry(pack, gun) ?? "Your pockets are full.";
            }
            officer.robbed = true;
            LifeChange change = new LifeChange();
            pack.Put(gun, 1, change, OfficerRounds);
            life.Items.Done(player.owner, change);
            life.WriteCrime("robbery", at, player.owner, 0, "the gun of an officer");
            return "You have a gun with " + OfficerRounds + " rounds. Every officer in the city is looking for you now.";
        }
    }
}
