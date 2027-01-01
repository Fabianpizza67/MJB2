using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Life;

namespace CityGame.Clothing
{
    /// <summary>One piece of clothing of somebody, in the wardrobe or on the body.</summary>
    public sealed class ClothesPiece
    {
        public readonly long id;
        public readonly string item;
        public readonly ClothesKind Kind;

        /// <summary>See <see cref="ClothesMark"/>.</summary>
        public int mark;
        public bool worn;

        /// <summary>One bit for every saved outfit it belongs to.</summary>
        public int outfits;

        /// <summary>How worn out it is, more exactly than the mark says; only kept while the server runs.</summary>
        public double wear;

        public ClothesPiece(long id, string item, int mark)
        {
            this.id = id;
            this.item = item;
            this.mark = mark;
            wear = ClothesMark.Wear(mark);
            Kind = ClothesCatalog.Of(item);
        }

        public string Name => Items.NameOf(item, mark);
    }

    /// <summary>The clothes of one person.</summary>
    public sealed class Wardrobe
    {
        public long owner;
        public bool started;
        public readonly List<ClothesPiece> pieces = new List<ClothesPiece>();
        public readonly SortedDictionary<int, string> outfits = new SortedDictionary<int, string>();

        public ClothesPiece On(ClothesSlot slot)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].worn && pieces[i].Kind.slot == slot)
                {
                    return pieces[i];
                }
            }
            return null;
        }

        public ClothesPiece Find(long id)
        {
            return pieces.Find(p => p.id == id);
        }

        /// <summary>What everybody sees.</summary>
        public WornClothes Look()
        {
            WornClothes look = new WornClothes { Dressed = true };
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].worn)
                {
                    look.Set(pieces[i].Kind.slot, pieces[i].item, pieces[i].mark);
                }
            }
            return look;
        }
    }

    /// <summary>
    /// Server: the clothes of players. What somebody wears, what hangs in the wardrobe, saved outfits, and wearing out. Clothes are things: in the pockets they
    /// are normal items, and they get on somebody only at a wardrobe at home or in a fitting room. Part of <see cref="LifeWorld"/> and stored with it.
    /// </summary>
    public sealed partial class ClothingWorld
    {
        private readonly LifeWorld life;
        private readonly Dictionary<long, Wardrobe> wardrobes = new Dictionary<long, Wardrobe>();
        private long nextPiece = 1;

        // Replaceable for the self-tests.
        public Func<ulong, CharacterLooks?> LooksOf = client => CharacterService.Exists ? CharacterService.Current.LooksOf(client) : null;
        public Action<ulong, WornClothes> Show = (client, clothes) =>
        {
            if (CharacterService.Exists)
            {
                CharacterService.Current.ShowClothes(client, clothes);
            }
        };

        public ClothingWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow row in data.Rows(ClothesTables.People))
            {
                Of(row.Long(0)).started = true;
            }
            foreach (LifeRow row in data.Rows(ClothesTables.Pieces))
            {
                ClothesPiece piece = new ClothesPiece(row.Long(0), row.Text(2), row.Int(3)) { worn = row.Bool(4), outfits = row.Int(5) };
                nextPiece = Math.Max(nextPiece, piece.id + 1);
                Wardrobe w = Of(row.Long(1));
                if (Items.Find(piece.item)?.clothes == null)
                {
                    continue;
                }
                piece.worn &= w.On(piece.Kind.slot) == null;
                w.pieces.Add(piece);
            }
            foreach (LifeRow row in data.Rows(ClothesTables.Outfits))
            {
                Of(row.Long(0)).outfits[row.Int(1)] = row.Text(2);
            }
            life.AddMenu("clothes", (p, a) => life.Housing.WhyNoWardrobe(p, PlaceIn(a)), WardrobePage, WardrobeAct);
        }

        public ClothesRules Rules => life.config.clothes;

        public Wardrobe Of(long owner)
        {
            if (!wardrobes.TryGetValue(owner, out Wardrobe w))
            {
                wardrobes.Add(owner, w = new Wardrobe { owner = owner });
            }
            return w;
        }

        private static void Write(LifeChange change, Wardrobe w, ClothesPiece piece)
        {
            change.Write(ClothesTables.Pieces, piece.id, w.owner, piece.item, piece.mark, piece.worn, piece.outfits);
        }

        private ClothesPiece Add(LifeChange change, Wardrobe w, string item, int mark, bool worn)
        {
            ClothesPiece piece = new ClothesPiece(nextPiece++, item, mark) { worn = worn };
            w.pieces.Add(piece);
            Write(change, w, piece);
            return piece;
        }

        // ---------------------------------------------------------------- coming and going

        public void Join(LifePlayer player)
        {
            Wardrobe w = Of(player.owner);
            CharacterLooks? looks = LooksOf(player.client);
            if (!w.started && looks.HasValue)
            {
                Start(w, looks.Value);
            }
            if (w.started)
            {
                Show(player.client, Seen(player.client, w));
            }
        }

        /// <summary>What somebody has worn until now becomes things: they look just the same.</summary>
        private void Start(Wardrobe w, CharacterLooks looks)
        {
            WornClothes old = ClothesCatalog.Old(looks);
            LifeChange change = new LifeChange();
            w.started = true;
            change.Write(ClothesTables.People, w.owner, life.Now());
            for (int slot = 0; slot < ClothesCatalog.SlotNames.Length; slot++)
            {
                ClothesKind kind = ClothesCatalog.At((ClothesSlot)slot, old.Kind((ClothesSlot)slot));
                if (kind != null)
                {
                    Add(change, w, ClothesCatalog.ItemOf(kind, old.Colour((ClothesSlot)slot)), 0, true);
                }
            }
            life.Store(change);
        }

        public void Leave(LifePlayer player)
        {
            trying.Remove(player.client);
            LifeChange change = new LifeChange();
            SaveWear(change, Of(player.owner));
            life.Store(change);
        }

        /// <summary>After any change of what is worn.</summary>
        private void Dress(Wardrobe w)
        {
            ulong client = life.ClientOf(w.owner);
            if (client != ulong.MaxValue)
            {
                Show(client, Seen(client, w));
            }
        }

        // ---------------------------------------------------------------- putting on and off

        /// <summary>Puts a piece on that is in the wardrobe already; what was there goes back into it.</summary>
        private void PutOn(LifeChange change, Wardrobe w, ClothesPiece piece)
        {
            ClothesPiece before = w.On(piece.Kind.slot);
            if (before != null)
            {
                before.worn = false;
                Write(change, w, before);
            }
            piece.worn = true;
            Write(change, w, piece);
        }

        /// <summary>
        /// From the pockets straight on the body; what was worn there goes into the pocket instead. Used in a fitting room, where there is no wardrobe.
        /// Null when it was done.
        /// </summary>
        public string PutOnFrom(LifePlayer player, int slot, string item)
        {
            Pack pack = life.Items.PackOf(player.owner);
            ItemDef def = Items.Find(item);
            if (def?.clothes == null || slot < 0 || slot >= pack.Size || pack.ItemAt(slot) != item)
            {
                return "That is not in your pocket any more.";
            }
            Wardrobe w = Of(player.owner);
            int mark = pack.MarkAt(slot);
            ClothesPiece before = w.On(def.clothes.slot);
            LifeChange change = new LifeChange();
            pack.TakeFrom(slot, 1, change);
            if (before != null)
            {
                Round(before);
                Remove(change, w, before);
                pack.Put(Items.Find(before.item), 1, change, before.mark);
            }
            Add(change, w, item, mark, true);
            life.Items.Done(player.owner, change);
            Dress(w);
            return null;
        }

        /// <summary>Takes something off and puts it in a pocket. Null when it was done.</summary>
        public string TakeOffTo(LifePlayer player, ClothesSlot slot)
        {
            Wardrobe w = Of(player.owner);
            ClothesPiece piece = w.On(slot);
            return piece == null ? "You do not wear that." : ToPocket(player, w, piece);
        }

        private string ToPocket(LifePlayer player, Wardrobe w, ClothesPiece piece)
        {
            Pack pack = life.Items.PackOf(player.owner);
            ItemDef def = Items.Find(piece.item);
            if (pack.Room(def) < 1)
            {
                return "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            bool worn = piece.worn;
            Round(piece);
            Remove(change, w, piece);
            pack.Put(def, 1, change, piece.mark);
            life.Items.Done(player.owner, change);
            if (worn)
            {
                Dress(w);
            }
            return null;
        }

        private static void Remove(LifeChange change, Wardrobe w, ClothesPiece piece)
        {
            w.pieces.Remove(piece);
            change.Delete(ClothesTables.Pieces, piece.id);
        }

        /// <summary>For admins and tests: a piece straight into the wardrobe. False when there is no room.</summary>
        public bool Give(long owner, string item, int mark)
        {
            Wardrobe w = Of(owner);
            if (Items.Find(item)?.clothes == null || w.pieces.Count >= Rules.most_pieces)
            {
                return false;
            }
            LifeChange change = new LifeChange();
            Add(change, w, item, mark, false);
            life.Store(change);
            return true;
        }
    }
}
