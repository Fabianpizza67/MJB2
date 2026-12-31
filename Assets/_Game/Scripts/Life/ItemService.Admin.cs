using System.Collections.Generic;

namespace CityGame.Life
{
    /// <summary>What an admin can do with items. Who may ask is checked by the caller.</summary>
    public sealed partial class ItemService
    {
        public string AdminGive(string by, LifePerson who, string item, int number)
        {
            ItemDef def = Items.Search(item);
            if (def == null)
            {
                return "There is no item \"" + item + "\". Type: items";
            }
            if (number < 1 || number > 500)
            {
                return "Give a number from 1 to 500.";
            }
            LifeChange change = new LifeChange();
            if (!Give(who.id, def.id, number, change))
            {
                return who.username + " has no room for " + Amount(def.id, number) + ".";
            }
            Done(who.id, change);
            life.LogAdmin(by, "giveitem " + who.username + " " + def.id + " " + number);
            return who.username + " got " + Amount(def.id, number) + ".";
        }

        public string AdminTake(string by, LifePerson who, string item, int number)
        {
            ItemDef def = Items.Search(item);
            LifeChange change = new LifeChange();
            if (def == null || !PackOf(who.id).Take(def.id, number, change))
            {
                return who.username + " does not have " + number + " of " + item + ".";
            }
            Done(who.id, change);
            life.LogAdmin(by, "takeitem " + who.username + " " + def.id + " " + number);
            return "Took " + Amount(def.id, number) + " from " + who.username + ".";
        }

        /// <summary>What somebody carries, one line per place.</summary>
        public List<string> AdminList(LifePerson who)
        {
            Pack pack = PackOf(who.id);
            List<string> rows = new List<string> { who.username + (pack.Backpack ? " wears a backpack." : " has only pockets.") };
            for (int i = 0; i < Pack.Most; i++)
            {
                if (pack.ItemAt(i) != null)
                {
                    rows.Add((i < Pack.Pockets ? "pocket " + (i + 1) : "backpack " + (i - Pack.Pockets + 1)) + "\t" + pack.ItemAt(i) + "\t" + pack.CountAt(i));
                }
            }
            return rows;
        }

        public static string AllItems()
        {
            List<string> names = new List<string>();
            for (int i = 0; i < Items.All.Length; i++)
            {
                if (Items.All[i].clothes == null)
                {
                    names.Add(Items.All[i].id);
                }
            }
            return "Items: " + string.Join(", ", names);
        }
    }
}
