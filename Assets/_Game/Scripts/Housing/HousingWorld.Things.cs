using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>Closets, fridges, safes, tables and boxes: what lies in them, and who can take it.</summary>
    public sealed partial class HousingWorld
    {
        private const float PieceMetres = 3.2f;

        /// <summary>Where a piece stands in the world.</summary>
        public static Vector3 PlaceOf(HomePiece p)
        {
            HomeSpot spot = HomeBook.Of(p.number);
            return spot != null ? spot.building.World(new Vector3(p.x, p.y + 0.05f, p.z)) : Vector3.zero;
        }

        private bool Near(LifePlayer player, HomePiece p)
        {
            if (HomeBook.IsStarter(p.number))
            {
                return p.owner == player.owner && life.CanReach(player.client, DeskKind.FlatInside) && IsInside(player, p.number);
            }
            Vector3? at = life.Where(player.client);
            return at.HasValue && p.number != Storage && p.state == PieceState.Placed && IsInside(player, p.number) && Flat(at.Value - PlaceOf(p)) < PieceMetres * PieceMetres;
        }

        private static float Flat(Vector3 way)
        {
            return way.x * way.x + way.z * way.z;
        }

        /// <summary>Null when this player may use what is in a piece now, else why not. Guests can take something from a table.</summary>
        private string WhyClosed(LifePlayer player, HomePiece p)
        {
            FurnitureDesign d = FurnitureBook.Of(p?.item);
            if (d == null)
            {
                return "There is nothing to open.";
            }
            string no = life.Blocked(player.client);
            if (no != null)
            {
                return no;
            }
            if (!Near(player, p))
            {
                return "Stand next to it first.";
            }
            if (HomeBook.IsStarter(p.number) || d.kind == "table" || !d.Stores)
            {
                return null;
            }
            if (MaySteal(player, p, d) || MayCrack(player, p, d))
            {
                return null;
            }
            return !HomeAt(p.number).Lives(player.owner) ? "That is not yours to open." : p.only != 0 && p.only != player.owner ? "This is the private " + d.name.ToLowerInvariant() + " of " + life.NameOf(p.only) + "." : null;
        }

        private HomePiece PieceIn(LifePlayer player, string arg)
        {
            return arg == "box" ? StarterBox(player.owner) : long.TryParse(arg, out long id) ? Piece(id) : null;
        }

        private int Minute => Marks.Minute(life.Now());

        /// <summary>In a fridge the time that food has left goes slower: the mark moves away, and back when it is taken out.</summary>
        private int MarkIn(HomePiece p, string item, int mark)
        {
            return Cools(p, item, mark) && mark > Minute ? Minute + (int)((mark - Minute) * Rules.fridge_times) : mark;
        }

        private int MarkOut(HomePiece p, string item, int mark)
        {
            return Cools(p, item, mark) && mark > Minute ? Math.Max(Minute + 1, Minute + (int)((mark - Minute) / Rules.fridge_times)) : mark;
        }

        private static bool Cools(HomePiece p, string item, int mark)
        {
            return mark != 0 && FurnitureBook.Of(p.item).kind == "fridge" && Items.Find(item)?.keeps > 0f;
        }

        /// <summary>Food that went off in a closet is spoiled when somebody looks.</summary>
        private void Spoil(HomePiece p)
        {
            LifeChange change = null;
            for (int i = 0; i < p.things.Length; i++)
            {
                if (p.things[i] != null && Marks.Off(p.things[i].item, p.things[i].mark, Minute))
                {
                    p.things[i] = new StockPlace { item = Items.Spoiled, amount = p.things[i].amount };
                    WriteThing(change = change ?? new LifeChange(), p, i);
                }
            }
            if (change != null)
            {
                life.Store(change);
            }
        }

        // ---------------------------------------------------------------- the page

        private MenuPage ThingsPage(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            FurnitureDesign d = FurnitureBook.Of(p.item);
            if (!d.Stores)
            {
                return PlainPage(player, p, d);
            }
            Spoil(p);
            if (MaySteal(player, p, d))
            {
                return StealPage(player, p);
            }
            if (MayCrack(player, p, d))
            {
                return new MenuPage { title = FurnitureBook.NameOf(p.item), text = "It is locked. Six numbers, a very fine ear and a lot of luck." }.Button("Try to open it", "go safe:" + p.id, true);
            }
            int used = 0;
            for (int i = 0; i < p.things.Length; i++)
            {
                used += p.things[i] != null ? 1 : 0;
            }
            MenuPage page = new MenuPage { title = HomeBook.IsStarter(p.number) ? "Your storage box" : FurnitureBook.NameOf(p.item) };
            page.text = used + " of " + p.things.Length + " places are used." + (p.only == player.owner ? " Only you can open it." : string.Empty) + (d.kind == "fridge" ? " Food stays good longer in here." : string.Empty)
                + (d.kind == "table" ? " Everybody who is here can take something." : string.Empty);
            for (int i = 0; i < p.things.Length; i++)
            {
                if (p.things[i] != null)
                {
                    page.Item("Take " + ItemService.Amount(p.things[i].item, p.things[i].amount), "take " + i + " " + p.things[i].item, Items.Find(p.things[i].item));
                }
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < pack.Size; i++)
            {
                if (pack.ItemAt(i) != null)
                {
                    page.Item("Put in " + ItemService.Amount(pack.ItemAt(i), pack.CountAt(i)), "put " + i + " " + pack.ItemAt(i), Items.Find(pack.ItemAt(i)));
                }
            }
            if (p.number >= HomeBook.First && d.kind != "table" && HomeAt(p.number).Lives(player.owner))
            {
                if (p.only == player.owner)
                {
                    page.Button("Everybody who lives here may open it again", "share");
                }
                else if (p.owner == player.owner || !p.HasThings)
                {
                    page.Button("Only I can open it", "only");
                }
            }
            if (IsWardrobe(player, p))
            {
                page.Button("Change your clothes", "go clothes:" + (HomeBook.IsStarter(p.number) ? "box" : p.id.ToString()));
            }
            return OwnRow(player, p, page);
        }

        private string ThingsAct(LifePlayer player, string arg, string act)
        {
            HomePiece p = PieceIn(player, arg);
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                return Go(act);
            }
            if (act == "switch")
            {
                return Switch(player.client, p.id);
            }
            if (NumberAfter(act, "tune") >= 0)
            {
                return Play(p, NumberAfter(act, "tune"));
            }
            if (MaySteal(player, p, FurnitureBook.Of(p.item)))
            {
                return Steal(player, p, act);
            }
            Spoil(p);
            if (act == "share" || act == "only")
            {
                if (p.number < HomeBook.First || act == "share" && p.only != player.owner || act == "only" && (p.only != 0 || p.owner != player.owner && p.HasThings))
                {
                    return "That is not possible.";
                }
                LifeChange change = new LifeChange();
                p.only = act == "only" ? player.owner : 0;
                Write(change, p);
                life.Store(change);
                return p.only != 0 ? "Only you can open it now." : "Everybody who lives here can open it now.";
            }
            string[] parts = act.Split(' ');
            return parts.Length != 3 || !int.TryParse(parts[1], out int place) ? null : parts[0] == "take" ? TakeThing(player, p, place, parts[2]) : parts[0] == "put" ? PutThing(player, p, place, parts[2]) : null;
        }

        /// <summary>From a piece into the pockets, as many as fit.</summary>
        private string TakeThing(LifePlayer player, HomePiece p, int place, string item)
        {
            StockPlace s = place >= 0 && place < p.things.Length ? p.things[place] : null;
            if (s == null || s.item != item)
            {
                return "That is not there any more.";
            }
            ItemDef def = Items.Find(item);
            Pack pack = life.Items.PackOf(player.owner);
            int amount = Math.Min(s.amount, pack.Room(def));
            if (amount <= 0)
            {
                return "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            pack.Put(def, amount, change, MarkOut(p, item, s.mark));
            s.amount -= amount;
            WriteThing(change, p, place);
            life.Items.Done(player.owner, change);
            ThingsMoved(p);
            return "You took " + ItemService.Amount(item, amount) + ".";
        }

        private string PutThing(LifePlayer player, HomePiece p, int slot, string item)
        {
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.ItemAt(slot) != item || slot >= pack.Size)
            {
                return "That is not in your pocket any more.";
            }
            ItemDef def = Items.Find(item);
            string keep = life.Items.Keep(player.client, def);
            if (keep != null)
            {
                return keep;
            }
            int mark = MarkIn(p, item, pack.MarkAt(slot));
            int amount = pack.CountAt(slot);
            int moved = 0;
            LifeChange change = new LifeChange();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < p.things.Length && moved < amount; i++)
                {
                    StockPlace s = p.things[i];
                    if (pass == 0 ? s != null && s.item == item && s.amount < def.stack : s == null)
                    {
                        int part = Math.Min(amount - moved, def.stack - (s?.amount ?? 0));
                        s = s ?? (p.things[i] = new StockPlace { item = item });
                        s.mark = Marks.Join(s.amount, s.mark, part, mark);
                        s.amount += part;
                        moved += part;
                        WriteThing(change, p, i);
                    }
                }
            }
            if (moved == 0)
            {
                return "It is full.";
            }
            pack.TakeFrom(slot, moved, change);
            life.Items.Done(player.owner, change);
            ThingsMoved(p);
            return "You put " + ItemService.Amount(item, moved) + " in.";
        }

        /// <summary>What stands on a table can be seen.</summary>
        private void ThingsMoved(HomePiece p)
        {
            if (p.number >= HomeBook.First && FurnitureBook.Of(p.item).kind == "table")
            {
                PiecesChanged?.Invoke(p.number);
            }
        }
    }
}
