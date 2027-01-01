using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Characters;
using CityGame.Life;

namespace CityGame.Clothing
{
    /// <summary>
    /// The page of a wardrobe at home: "clothes:" and the piece of furniture, with ".s3" behind it for one place on the body and ".o" for the outfits.
    /// </summary>
    public sealed partial class ClothingWorld
    {
        private const int LongestName = 24;

        private static string PlaceIn(string arg)
        {
            int at = arg.IndexOf('.');
            return at < 0 ? arg : arg.Substring(0, at);
        }

        private static string PartIn(string arg)
        {
            int at = arg.IndexOf('.');
            return at < 0 ? string.Empty : arg.Substring(at + 1);
        }

        private static bool Number(string text, string front, out long number)
        {
            number = 0;
            return text.StartsWith(front, StringComparison.Ordinal) && long.TryParse(text.Substring(front.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }

        private static string Shown(ClothesPiece piece)
        {
            return piece.Name + " (" + ClothesMark.StateName(piece.mark) + ")";
        }

        private MenuPage WardrobePage(LifePlayer player, string arg)
        {
            Wardrobe w = Of(player.owner);
            string part = PartIn(arg);
            if (Number(part, "s", out long slot) && slot < ClothesCatalog.SlotNames.Length)
            {
                return SlotPage(player, w, PlaceIn(arg), (ClothesSlot)slot);
            }
            if (part == "o")
            {
                return OutfitsPage(w, PlaceIn(arg));
            }
            MenuPage page = new MenuPage { title = "Your wardrobe", text = w.pieces.Count + " of " + Rules.most_pieces + " pieces. Clothes wear out while you wear them; cheap ones go first." };
            if (player.uniform != 0)
            {
                page.Line("You wear work clothes now. Your own clothes show again when you take those off.");
            }
            for (int i = 0; i < ClothesCatalog.SlotNames.Length; i++)
            {
                ClothesPiece on = w.On((ClothesSlot)i);
                string line = ClothesCatalog.SlotNames[i] + ": " + (on != null ? Shown(on) : i == (int)ClothesSlot.Top || i == (int)ClothesSlot.Bottom ? "only underwear" : i == (int)ClothesSlot.Shoes ? "only socks" : "nothing");
                if (on != null)
                {
                    page.Item(line, "go .s" + i, Items.Find(on.item));
                }
                else
                {
                    page.Button(line, "go .s" + i);
                }
            }
            return page.Button("Outfits", "go .o").Button("Back", "go piece:" + PlaceIn(arg));
        }

        private MenuPage SlotPage(LifePlayer player, Wardrobe w, string place, ClothesSlot slot)
        {
            ClothesPiece on = w.On(slot);
            MenuPage page = new MenuPage { title = ClothesCatalog.SlotNames[(int)slot], text = on != null ? "You wear: " + Shown(on) + "." : "You wear nothing here now." };
            if (on != null)
            {
                page.Button("Take it off", "off " + on.id);
            }
            foreach (ClothesPiece piece in w.pieces)
            {
                if (!piece.worn && piece.Kind.slot == slot)
                {
                    page.Item("Put on: " + Shown(piece), "on " + piece.id, Items.Find(piece.item));
                }
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < pack.Size; i++)
            {
                ItemDef def = Items.Find(pack.ItemAt(i));
                if (def?.clothes != null && def.clothes.slot == slot)
                {
                    page.Item("From your pocket: " + Items.NameOf(def.id, pack.MarkAt(i)) + " (" + ClothesMark.StateName(pack.MarkAt(i)) + ")", "in " + i + " " + def.id, def);
                }
            }
            foreach (ClothesPiece piece in w.pieces)
            {
                if (!piece.worn && piece.Kind.slot == slot)
                {
                    page.Item("Put in your pocket: " + piece.Name, "out " + piece.id, Items.Find(piece.item));
                }
            }
            return page.Button("Back", "go clothes:" + place);
        }

        private MenuPage OutfitsPage(Wardrobe w, string place)
        {
            MenuPage page = new MenuPage { title = "Outfits", text = "An outfit is everything that you wear now, under a name. Put it on again with one choice." };
            foreach (KeyValuePair<int, string> outfit in w.outfits)
            {
                int bit = 1 << outfit.Key;
                int pieces = w.pieces.FindAll(p => (p.outfits & bit) != 0).Count;
                page.Button("Wear \"" + outfit.Value + "\" (" + pieces + (pieces == 1 ? " piece)" : " pieces)"), "outfit " + outfit.Key);
            }
            foreach (KeyValuePair<int, string> outfit in w.outfits)
            {
                page.Button("Forget \"" + outfit.Value + "\"", "forget " + outfit.Key, true);
            }
            if (w.outfits.Count < Rules.most_outfits)
            {
                page.input = "Name of the outfit";
                page.Button("Save what you wear now", "typed save");
            }
            return page.Button("Back", "go clothes:" + place);
        }

        private string WardrobeAct(LifePlayer player, string arg, string act, string typed)
        {
            Wardrobe w = Of(player.owner);
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                string to = act.Substring(3);
                life.GoTo(to[0] == '.' ? "clothes:" + PlaceIn(arg) + to : to);
                return null;
            }
            if (act == "typed save")
            {
                return SaveOutfit(w, typed);
            }
            string[] parts = act.Split(' ');
            if (parts.Length < 2 || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long id))
            {
                return null;
            }
            if (parts[0] == "in")
            {
                return parts.Length == 3 && id < Pack.Most ? FromPocket(player, w, (int)id, parts[2]) : null;
            }
            if (parts[0] == "outfit" || parts[0] == "forget")
            {
                return w.outfits.ContainsKey((int)Math.Min(id, 31)) ? parts[0] == "outfit" ? WearOutfit(w, (int)id) : Forget(w, (int)id) : "You do not have that outfit any more.";
            }
            ClothesPiece piece = w.Find(id);
            if (piece == null)
            {
                return "That is not there any more.";
            }
            LifeChange change = new LifeChange();
            switch (parts[0])
            {
                case "on":
                    PutOn(change, w, piece);
                    break;
                case "off":
                    Round(piece);
                    piece.worn = false;
                    Write(change, w, piece);
                    break;
                case "out":
                    return piece.worn ? "Take it off first." : ToPocket(player, w, piece) ?? "It is in your pocket now.";
                default:
                    return null;
            }
            life.Store(change);
            Dress(w);
            return piece.worn ? "You put it on." : "It hangs in your wardrobe.";
        }

        private string FromPocket(LifePlayer player, Wardrobe w, int slot, string item)
        {
            Pack pack = life.Items.PackOf(player.owner);
            if (slot >= pack.Size || pack.ItemAt(slot) != item || Items.Find(item)?.clothes == null)
            {
                return "That is not in your pocket any more.";
            }
            if (w.pieces.Count >= Rules.most_pieces)
            {
                return "Your wardrobe is full. Take something out first.";
            }
            LifeChange change = new LifeChange();
            int mark = pack.MarkAt(slot);
            pack.TakeFrom(slot, 1, change);
            ClothesPiece piece = Add(change, w, item, mark, false);
            PutOn(change, w, piece);
            life.Items.Done(player.owner, change);
            Dress(w);
            return "You put it on.";
        }

        private string SaveOutfit(Wardrobe w, string typed)
        {
            string name = CleanName(typed);
            if (name.Length == 0)
            {
                return "Type a name first.";
            }
            int number = 0;
            while (w.outfits.ContainsKey(number))
            {
                number++;
            }
            if (number >= Rules.most_outfits)
            {
                return "You cannot save more outfits.";
            }
            LifeChange change = new LifeChange();
            w.outfits[number] = name;
            change.Write(ClothesTables.Outfits, w.owner, number, name);
            foreach (ClothesPiece piece in w.pieces)
            {
                int bits = piece.worn ? piece.outfits | 1 << number : piece.outfits & ~(1 << number);
                if (bits != piece.outfits)
                {
                    piece.outfits = bits;
                    Write(change, w, piece);
                }
            }
            life.Store(change);
            return "Saved as \"" + name + "\".";
        }

        /// <summary>Only letters, numbers and a few signs: the name goes to a page that draws text as it is.</summary>
        private static string CleanName(string typed)
        {
            System.Text.StringBuilder name = new System.Text.StringBuilder();
            for (int i = 0; typed != null && i < typed.Length && name.Length < LongestName; i++)
            {
                char c = typed[i];
                if (char.IsLetterOrDigit(c) || c == ' ' && name.Length > 0 || c == '-' || c == '\'')
                {
                    name.Append(c);
                }
            }
            return name.ToString().Trim();
        }

        private string WearOutfit(Wardrobe w, int number)
        {
            LifeChange change = new LifeChange();
            int bit = 1 << number;
            foreach (ClothesPiece piece in w.pieces)
            {
                bool wear = (piece.outfits & bit) != 0;
                if (wear != piece.worn)
                {
                    piece.worn = wear;
                    Write(change, w, piece);
                }
            }
            life.Store(change);
            Dress(w);
            return "You wear \"" + w.outfits[number] + "\".";
        }

        private string Forget(Wardrobe w, int number)
        {
            LifeChange change = new LifeChange();
            foreach (ClothesPiece piece in w.pieces)
            {
                if ((piece.outfits & 1 << number) != 0)
                {
                    piece.outfits &= ~(1 << number);
                    Write(change, w, piece);
                }
            }
            string name = w.outfits[number];
            w.outfits.Remove(number);
            change.Delete(ClothesTables.Outfits, w.owner, number);
            life.Store(change);
            return "\"" + name + "\" is forgotten. The clothes stay.";
        }
    }
}
