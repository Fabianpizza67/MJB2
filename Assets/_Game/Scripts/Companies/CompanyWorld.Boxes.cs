using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>The storage boxes: what was left in a shop waits at the town hall, what was bought at the harbour waits there.</summary>
    public sealed partial class CompanyWorld
    {
        private MenuPage BoxesPage(LifePlayer player)
        {
            MenuPage page = new MenuPage
            {
                title = "Storage", text = "What was left in a shop waits here. Emptying a box costs " + Money.Format(Rules.storage_fee_cents) + ", once."
            };
            foreach (Company c in OwnedBy(player.owner))
            {
                if (c.boxes[0].Count == 0)
                {
                    continue;
                }
                page.Line(c.name + ": " + BoxText(c, 0));
                page.Button(c.boxPaid ? "Take out what fits in your pockets" : "Pay " + Money.Format(Rules.storage_fee_cents) + " and take out what fits in your pockets", "take " + c.id);
                if (c.premises != null)
                {
                    page.Button("Send all of it to the storage crates in the shop", "send " + c.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing here for you.");
            }
            return page.Button("Back to the desk", "back");
        }

        private static string BoxText(Company c, int box)
        {
            string text = string.Empty;
            foreach (KeyValuePair<string, Pile> pair in c.boxes[box])
            {
                text += (text.Length > 0 ? ", " : string.Empty) + ItemService.Amount(pair.Key, pair.Value);
            }
            return text.Length > 0 ? text : "nothing";
        }

        private string BoxesAct(LifePlayer player, string act)
        {
            Company c = Chosen(act, "take ") ?? Chosen(act, "send ");
            if (c == null)
            {
                life.GoTo("companydesk");
                return null;
            }
            return c.owner != player.owner ? "That is not yours." : EmptyBox(player, c, 0, act.StartsWith("send ", StringComparison.Ordinal));
        }

        /// <summary>Goods that have to leave a place go to the storage at the town hall. Emptying it costs the fee again, also when it was paid for older goods.</summary>
        internal static void ToStorage(LifeChange change, Company c, string item, int amount, int mark)
        {
            AddToBox(change, c, 0, item, amount, mark);
            if (c.boxPaid && amount > 0)
            {
                c.boxPaid = false;
                WriteCompany(change, c);
            }
        }

        /// <summary>Goods from the town hall or the harbour into the pockets of somebody, or into the crates of the shop.</summary>
        public string EmptyBox(LifePlayer player, Company c, int box, bool toShop)
        {
            if (c.closed)
            {
                // What it has is for the people that it still owes.
                return ClosedText(c);
            }
            if (c.boxes[box].Count == 0)
            {
                return "There is nothing left.";
            }
            if (toShop && (c.premises == null || !c.Has(FittingKind.Crate, true)))
            {
                return "Rent a building first: it comes with storage.";
            }
            Pack pack = life.Items.PackOf(player.owner);
            List<string> items = new List<string>(c.boxes[box].Keys);
            int could = 0;
            for (int i = 0; i < items.Count; i++)
            {
                could += toShop ? CrateRoom(c, items[i]) : pack.Room(Items.Find(items[i]));
            }
            if (could == 0)
            {
                return toShop ? "The storage crates are full." : items.Exists(i => Items.Find(i).big) ? "What is left is too big for your pockets: it goes in a crate, or to the storage of your building." : "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            if (box == 0 && !c.boxPaid)
            {
                string no = PlayerPays(player, Rules.storage_fee_cents, false, WalletAccounts.Government, "Town hall: storage", change, out _);
                if (no != null)
                {
                    return no;
                }
                c.boxPaid = true;
                BookTown(change, "storage", Rules.storage_fee_cents, c.id, c.name);
            }
            int moved = 0;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDef def = Items.Find(items[i]);
                int part = Math.Min(c.boxes[box][items[i]], toShop ? CrateRoom(c, items[i]) : pack.Room(def));
                if (part <= 0)
                {
                    continue;
                }
                int mark = TakeFromBox(change, c, box, items[i], part);
                if (toShop)
                {
                    PutInCrates(change, c, items[i], part, mark);
                }
                else
                {
                    pack.Put(def, part, change, DesignItem.Mark(items[i], mark));
                }
                moved += part;
            }
            if (box == 0)
            {
                c.boxPaid = c.boxes[0].Count > 0;
                WriteCompany(change, c);
            }
            if (toShop)
            {
                life.Store(change);
                Floored(c);
            }
            else
            {
                life.Items.Done(player.owner, change);
            }
            return moved + " things " + (toShop ? "are in the crates of the shop." : "are in your pockets.") + (c.boxes[box].Count > 0 ? " The rest stays here." : string.Empty);
        }
    }
}
