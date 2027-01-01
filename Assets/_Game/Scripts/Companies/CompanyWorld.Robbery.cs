using System;
using System.Collections.Generic;
using CityGame.Crime;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// Robbing the shop of a player. What lies in the register is a part of what was sold today, never the savings of the company, and a few things from the
    /// shelves. Only while somebody of the company is in the city, and not again for some hours.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const float RegisterMetres = 5f;

        /// <summary>What a robber finds in the register now.</summary>
        public long RegisterCents(Company c)
        {
            CompanyDay day = DayOf(c.id, Today);
            long part = CompanyRules.Part(day.npc + day.player, life.config.crime.company_percent);
            return Math.Max(0, Math.Min(Math.Min(part, life.config.crime.company_most_cents), Funds(c)));
        }

        private bool AnyoneHere(Company c)
        {
            bool online = life.Online(c.owner);
            for (int i = 0; i < c.staff.Count; i++)
            {
                online |= c.Works(c.staff[i].account) && life.Online(c.staff[i].account);
            }
            return online;
        }

        private void RobRow(LifePlayer player, Company c, MenuPage page)
        {
            if (player.duty.Length == 0 && c.owner != player.owner && !c.Works(player.owner) && Weapons.Threatens(life.Held(player)?.id))
            {
                page.Button("This is a robbery! Empty the register", "rob", true);
            }
        }

        private string WhyNoRobbery(LifePlayer player, Company c)
        {
            if (player.duty.Length > 0 || c.owner == player.owner || c.Works(player.owner) || !Weapons.Threatens(life.Held(player)?.id))
            {
                return "\"Very funny.\"";
            }
            string no = life.Crime.WhyNot(player, c.owner);
            if (no != null)
            {
                return no;
            }
            if (!AnyoneHere(c))
            {
                return "Nobody of this shop is in the city. The register is empty.";
            }
            return life.Crime.WaitMinutes("register:" + c.id) > 0 ? "The register is empty! Somebody was here before you." : life.Crime.WaitMinutes("robber:" + player.owner) > 0 ? "They know your face now. Not again so soon." : null;
        }

        private string StartRobbery(LifePlayer player, Company c)
        {
            string no = WhyNoRobbery(player, c);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            life.Crime.SetWait("register:" + c.id, life.config.law.robbery_shop_wait_minutes, change);
            life.Crime.SetWait("robber:" + player.owner, life.config.law.robbery_player_wait_minutes, change);
            life.Store(change);
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            life.AlertPolice("Silent alarm: robbery at " + c.name + ", " + LifeWorld.PlaceName(at) + ".");
            life.WriteCrime("robbery", at, player.owner, c.owner, c.name + ", started");
            life.Town.Alarm("robbery", at, player);
            life.TellOwner(c.owner, "Alarm! Somebody robs " + c.name + ".");
            return life.Crime.StartAt(player, life.config.law.robbery_seconds, at, RegisterMetres, "The register opens. Stay here with the weapon in your hand.", "You left too early. There is no money.", () => Robbed(player, c));
        }

        /// <summary>Sales that never happened: the money is in the account, and looks like any other day.</summary>
        internal void CashSales(Company c, long cents, LifeChange change)
        {
            Ready(c.Account);
            Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, cents, "Shop: " + c.name, change);
            Book(change, c, "sale", cents, 0, 0, "Cash sales");
            life.Notify(c.owner, LifeView.Phone);
        }

        /// <summary>The police takes stolen money out of a company, as much as there is.</summary>
        internal long TakeStolen(Company c, long cents, LifeChange change)
        {
            cents = Math.Min(cents, Funds(c));
            if (cents <= 0 || !Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, "Taken by the police", change))
            {
                return 0;
            }
            Book(change, c, "taken", -cents, 0, 0, "Stolen money, taken by the police");
            life.Notify(c.owner, LifeView.Phone);
            return cents;
        }

        private string Robbed(LifePlayer player, Company c)
        {
            LifeChange change = new LifeChange();
            long cents = RegisterCents(c);
            if (cents > 0 && !life.Crime.StolenCash(c.Account, MoneyKind.Bank, player, cents, "Robbery", change))
            {
                cents = 0;
            }
            string goods = null;
            Pack pack = life.Items.PackOf(player.owner);
            List<Fitting> shelves = c.fittings.FindAll(f => f.placed && (f.kind == FittingKind.Shelf || f.kind == FittingKind.ClothesRack) && !f.Empty);
            for (int i = 0; i < life.config.crime.company_stock && shelves.Count > 0; i++)
            {
                Fitting f = shelves[life.random.Next(shelves.Count)];
                int place = Array.FindIndex(f.places, s => s != null && s.Free > 0);
                ItemDef def = place >= 0 ? Items.Find(f.places[place].item) : null;
                if (def == null || !pack.Put(def, 1, change, DesignItem.Mark(f.places[place].item, MarkOut(f, f.places[place].mark))))
                {
                    continue;
                }
                f.places[place].amount--;
                WritePlace(change, f, place);
                goods = (goods == null ? string.Empty : goods + ", ") + Items.NameOf(f.places[place].item, 0, true);
            }
            string loot = cents > 0 && goods != null ? Money.Format(cents) + " and " + goods : cents > 0 ? Money.Format(cents) : goods ?? "nothing";
            Book(change, c, "robbery", -cents, 0, 0, "Robbery: " + loot);
            life.Items.Done(player.owner, change);
            Floored(c);
            life.WriteCrime("robbery", life.Where(player.client), player.owner, c.owner, c.name + ", " + loot);
            life.TellOwner(c.owner, c.name + " was robbed: " + loot + " is gone. The rest of the money is safe in the bank.");
            life.Notify(c.owner, LifeView.Phone);
            return "You have " + loot + ". Run!";
        }
    }
}
