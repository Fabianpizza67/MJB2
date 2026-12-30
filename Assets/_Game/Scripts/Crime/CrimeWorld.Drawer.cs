using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Shop;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Stolen notes that a player as cashier took. They lie in the drawer of the shop and are not in its account, so nobody can spend them. The owner can only
    /// clean them, at the same cost and with the same limits as at any register, and an officer who looks at the books finds them with the name of who paid.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        public const string BooksPage = "shopbooks";
        private const float BooksMetres = 4f;

        private sealed class DrawerLine
        {
            public long shop;
            public long account;
            public long cents;
        }

        private readonly List<DrawerLine> drawers = new List<DrawerLine>();

        /// <summary>The supermarket that players can own, and where its books are. Null when there is none.</summary>
        public Func<Till> ShopWithCashier;

        /// <summary>Whether somebody stands at the books of that supermarket.</summary>
        public Func<ulong, bool> AtBooks;

        partial void LoadDrawers(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CrimeTables.Drawers))
            {
                drawers.Add(new DrawerLine { shop = r.Long(0), account = r.Long(1), cents = Math.Max(0, r.Long(2)) });
            }
        }

        partial void AddBooks()
        {
            ShopWithCashier = SceneShop;
            AtBooks = AtSceneBooks;
            life.AddMenu(BooksPage, (p, a) => ShopWithCashier() != null && AtBooks(p.client) ? life.Blocked(p.client) : "Walk up to the sign of the shop first.", BooksOf, BooksAct);
        }

        private Till SceneShop()
        {
            ShopController shop = ShopController.Instance;
            if (shop == null || !shop.IsOwned)
            {
                return null;
            }
            return new Till { name = "the supermarket of " + shop.OwnerName, account = shop.Account, owner = shop.OwnerAccountId != 0 ? shop.OwnerAccountId : life.OwnerOf(shop.OwnerId) };
        }

        private bool AtSceneBooks(ulong client)
        {
            ShopInteractable sign = ShopController.Instance != null ? ShopController.Instance.FindTarget(ShopTargetKind.ClaimSign) : null;
            return sign != null && life.Where(client) is Vector3 at && (sign.transform.position - at).sqrMagnitude < BooksMetres * BooksMetres;
        }

        /// <summary>Stolen notes in the drawer of a shop.</summary>
        public long DrawerOf(long shop)
        {
            long sum = 0;
            for (int i = 0; i < drawers.Count; i++)
            {
                sum += drawers[i].shop == shop ? drawers[i].cents : 0;
            }
            return sum;
        }

        /// <summary>See <see cref="DirtyCash.Cashier"/>. The clean notes go to the account, the stolen ones to the drawer: all of it is one stored change.</summary>
        public long PayCashier(string from, string shop, long cents, string reason)
        {
            LifePlayer player = PlayerWith(from);
            if (player == null || !Marked(from, cents) || CashOf(player) < cents)
            {
                return Wallets.Service.TryTransfer(from, MoneyKind.Cash, shop, MoneyKind.Bank, cents, reason) ? 0 : -1;
            }
            long clean = Math.Max(0, CashOf(player) - DirtyOf(player.owner));
            long stolen = cents - clean;
            LifeChange change = new LifeChange();
            bool paid;
            counts = true;
            try
            {
                paid = (clean == 0 || Wallets.Service.TryTransferBundled(from, MoneyKind.Cash, shop, MoneyKind.Bank, clean, reason, change.money.Add))
                    && Wallets.Service.TryTransferBundled(from, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Cash, stolen, reason, change.money.Add);
            }
            finally
            {
                counts = false;
            }
            if (paid)
            {
                CrimePerson p = Of(player.owner);
                p.dirty = Math.Max(0, p.dirty - stolen);
                Write(p, change);
                PutInDrawer(Till.CashierShop, player.owner, stolen, change);
                LifeWorld.Log("Crime: account " + player.owner + " paid " + stolen + " stolen cents at " + shop + ". They stay in the drawer.");
            }
            life.Store(change);
            return paid ? stolen : -1;
        }

        private void PutInDrawer(long shop, long account, long cents, LifeChange change)
        {
            DrawerLine line = drawers.Find(d => d.shop == shop && d.account == account);
            if (line == null)
            {
                drawers.Add(line = new DrawerLine { shop = shop, account = account });
            }
            line.cents += cents;
            change.Write(CrimeTables.Drawers, line.shop, line.account, line.cents);
        }

        /// <summary>Takes notes out of the drawer, the oldest customer first. False (and nothing done) when there are not that many.</summary>
        private bool TakeFromDrawer(long shop, long cents, LifeChange change)
        {
            if (cents <= 0 || DrawerOf(shop) < cents)
            {
                return false;
            }
            for (int i = 0; i < drawers.Count && cents > 0; i++)
            {
                DrawerLine line = drawers[i];
                if (line.shop != shop)
                {
                    continue;
                }
                long part = Math.Min(cents, line.cents);
                line.cents -= part;
                cents -= part;
                if (line.cents > 0)
                {
                    change.Write(CrimeTables.Drawers, line.shop, line.account, line.cents);
                }
                else
                {
                    change.Delete(CrimeTables.Drawers, line.shop, line.account);
                    drawers.RemoveAt(i--);
                }
            }
            return true;
        }

        /// <summary>The police empty the drawer. Who paid with these notes, for the officer; null when there were none.</summary>
        private string EmptyDrawer(long shop, LifeChange change)
        {
            string who = null;
            for (int i = 0; i < drawers.Count; i++)
            {
                who = drawers[i].shop != shop ? who : (who == null ? string.Empty : who + ", ") + life.NameOf(drawers[i].account) + " " + Money.Format(drawers[i].cents);
            }
            TakeFromDrawer(shop, DrawerOf(shop), change);
            return who;
        }

        // ---------------------------------------------------------------- the books of the supermarket

        private MenuPage BooksOf(LifePlayer player, string rest)
        {
            Till till = ShopWithCashier();
            MenuPage page = new MenuPage { title = "The books" };
            long drawer = DrawerOf(till.id);
            if (player.duty != Jobs.Police && !till.May(player.owner))
            {
                page.text = "This is " + till.name + ". Only the owner and the police can look in the books.";
                return page;
            }
            page.text = "This is " + till.name + ".";
            if (till.May(player.owner))
            {
                page.Line("In the account: " + Money.Format(Wallets.Service.GetBank(till.account)));
                if (drawer > 0)
                {
                    page.Line("Stolen notes in the drawer: " + Money.Format(drawer) + ". The bank does not take them.");
                }
            }
            TillRows(player, till, page);
            return page;
        }

        private string BooksAct(LifePlayer player, string rest, string act, string typed)
        {
            Till till = ShopWithCashier();
            return act == "wash" ? Wash(player, till) : act == "audit" ? Audit(player, till) : null;
        }
    }
}
