using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Life;

namespace CityGame.Clothing
{
    /// <summary>In the fitting room of a shop: trying on what is not paid yet, and changing into clothes from the pockets.</summary>
    public sealed partial class ClothingWorld
    {
        /// <summary>What somebody tries on over their own clothes: at most one thing for every part of the body. Never stored.</summary>
        private readonly Dictionary<ulong, List<string>> trying = new Dictionary<ulong, List<string>>();

        /// <summary>The own clothes, with what is tried on over them.</summary>
        private WornClothes Seen(ulong client, Wardrobe w)
        {
            WornClothes look = w.Look();
            if (trying.TryGetValue(client, out List<string> items))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    look.Set(ClothesCatalog.Of(items[i]).slot, items[i], 0);
                }
            }
            return look;
        }

        public bool Tries(ulong client, string item)
        {
            return trying.TryGetValue(client, out List<string> items) && items.Contains(item);
        }

        public string Try(ulong client, string item)
        {
            ClothesKind kind = ClothesCatalog.Of(item);
            if (kind == null)
            {
                return null;
            }
            if (!trying.TryGetValue(client, out List<string> items))
            {
                trying.Add(client, items = new List<string>());
            }
            items.RemoveAll(i => ClothesCatalog.Of(i).slot == kind.slot);
            items.Add(item);
            Dress(Of(life.OwnerOf(client)));
            return "You try it on: " + Items.NameOf(item, 0, true) + ". Look in the mirror.";
        }

        /// <summary>One thing goes off again, or everything: when it was paid or put back.</summary>
        public void StopTrying(ulong client, string item = null)
        {
            if (!trying.TryGetValue(client, out List<string> items) || item != null && !items.Remove(item))
            {
                return;
            }
            if (item == null || items.Count == 0)
            {
                trying.Remove(client);
            }
            Dress(Of(life.OwnerOf(client)));
        }

        /// <summary>What somebody can put on out of their pockets, and take off.</summary>
        public void ChangeRows(MenuPage page, LifePlayer player)
        {
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < pack.Size; i++)
            {
                ItemDef def = Items.Find(pack.ItemAt(i));
                if (def?.clothes != null)
                {
                    page.Item("Put on: " + Items.NameOf(def.id, pack.MarkAt(i)) + " (" + ClothesMark.StateName(pack.MarkAt(i)) + ")", "wear " + i + " " + def.id, def);
                }
            }
            Wardrobe w = Of(player.owner);
            for (int i = 0; i < w.pieces.Count; i++)
            {
                if (w.pieces[i].worn)
                {
                    page.Item("Take off: " + Shown(w.pieces[i]), "off " + (int)w.pieces[i].Kind.slot, Items.Find(w.pieces[i].item));
                }
            }
        }

        public string ChangeAct(LifePlayer player, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length < 2 || !int.TryParse(parts[1], out int number) || number < 0)
            {
                return null;
            }
            if (parts[0] == "wear" && parts.Length == 3)
            {
                return PutOnFrom(player, number, parts[2]) ?? "You put it on. What you wore there is in your pocket.";
            }
            return parts[0] == "off" && number < ClothesCatalog.SlotNames.Length ? TakeOffTo(player, (ClothesSlot)number) ?? "It is in your pocket now." : null;
        }
    }
}
