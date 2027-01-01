using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Pictures;

namespace CityGame.Clothing
{
    /// <summary>A piece of clothing that a player drew. Its number is the number of the picture with the cloth.</summary>
    public sealed class Design
    {
        public long id;
        public long owner;

        /// <summary>The kind and the colour that it was drawn on. It can be made in the other colours of the kind too.</summary>
        public string item = string.Empty;
        public string name = string.Empty;

        /// <summary>What another shop owner pays once to use it; 0 = it is not for sale.</summary>
        public long rightCents;

        /// <summary>Pieces that were ever made. From one on it can never be thrown away.</summary>
        public int made;

        /// <summary>The owner does not want to see it in the list any more.</summary>
        public bool hidden;
        public DateTime at;

        /// <summary>Who bought the right to use it.</summary>
        public readonly HashSet<long> rights = new HashSet<long>();

        public ClothesKind Kind => ClothesCatalog.Of(item);
        public string Piece(string colour) => DesignItem.With(colour, (int)id);
    }

    /// <summary>
    /// Server: who drew which clothes and who may use them. Drawing is free; making pieces is in CompanyWorld.Designs.cs. Only the owner of a design, and a shop
    /// owner who bought the right, can have pieces made. Part of <see cref="LifeWorld"/> and stored with it.
    /// </summary>
    public sealed partial class DesignWorld
    {
        private readonly LifeWorld life;
        private readonly SortedDictionary<long, Design> designs = new SortedDictionary<long, Design>();

        public DesignWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(DesignTables.Designs))
            {
                Design d = new Design
                {
                    id = r.Long(0), owner = r.Long(1), item = r.Text(2), name = r.Text(3), rightCents = r.Long(4), made = r.Int(5), hidden = r.Bool(6), at = r.Time(7) ?? life.Now()
                };
                if (d.Kind != null)
                {
                    designs[d.id] = d;
                }
            }
            foreach (LifeRow r in data.Rows(DesignTables.Rights))
            {
                Find(r.Long(0))?.rights.Add(r.Long(1));
            }
            Items.DesignName = id => Find(id)?.name;
            AddMenus();
        }

        private ClothesRules Rules => life.config.clothes;

        public Design Find(long id)
        {
            return designs.TryGetValue(id, out Design d) ? d : null;
        }

        /// <summary>The newest first.</summary>
        public List<Design> Of(long owner, bool hidden = false)
        {
            List<Design> list = new List<Design>();
            foreach (Design d in designs.Values)
            {
                if (d.owner == owner && d.hidden == hidden)
                {
                    list.Insert(0, d);
                }
            }
            return list;
        }

        /// <summary>Nobody reported it, and no admin took it away.</summary>
        public bool Shown(Design d)
        {
            Picture p = life.Pictures.Find(d.id);
            return p != null && p.Visible;
        }

        /// <summary>Somebody may have pieces of it made for their own shops.</summary>
        public bool MayUse(long owner, Design d)
        {
            return d.owner == owner || d.rights.Contains(owner);
        }

        private static void Write(LifeChange change, Design d)
        {
            change.Write(DesignTables.Designs, d.id, d.owner, d.item, d.name, d.rightCents, d.made, d.hidden, d.at);
        }

        private void Save(Design d)
        {
            LifeChange change = new LifeChange();
            Write(change, d);
            life.Store(change);
            life.Notify(d.owner, LifeView.Phone);
        }

        /// <summary>Pieces are made: from now on the design stays.</summary>
        internal void Count(LifeChange change, Design d, int pieces)
        {
            d.made += pieces;
            Write(change, d);
        }

        // ---------------------------------------------------------------- a new one

        /// <summary>What the editor sends as the name of the picture: the item, a | and the name.</summary>
        public static string Title(string item, string name)
        {
            return item + "|" + name;
        }

        private static bool Read(string title, out string item, out string name)
        {
            int at = title != null ? title.IndexOf('|') : -1;
            item = at > 0 ? title.Substring(0, at) : null;
            name = at > 0 ? title.Substring(at + 1) : string.Empty;
            // Exactly an item that there is, without the number of another design behind it.
            return item != null && Items.Find(item) != null && Items.Find(item).id == item && ClothesCatalog.Of(item) != null;
        }

        /// <summary>Before the cloth is sent. Null when it may come.</summary>
        public string WhyNotAdd(long owner, string title)
        {
            return !Read(title, out _, out _) ? "That is not a piece of clothing." : Rules.most_designs == 0 ? "Designs are switched off on this server."
                : Of(owner).Count >= Rules.most_designs ? "You have " + Rules.most_designs + " designs. Throw one away first, or hide one." : null;
        }

        /// <summary>The cloth has come: keeps it as a picture and as a design. Null with the reason.</summary>
        public Design Add(long owner, string title, PictureWorld.Made made, out string no)
        {
            no = WhyNotAdd(owner, title);
            if (no != null)
            {
                return null;
            }
            Read(title, out string item, out string name);
            name = PictureWorld.CleanName(name.Replace('"', ' '), "My " + Items.Find(item).name.ToLowerInvariant());
            Picture p = life.Pictures.Add(owner, PictureKind.Design, name, made, out no);
            if (p == null)
            {
                return null;
            }
            Design d = new Design { id = p.id, owner = owner, item = item, name = p.name, at = life.Now() };
            designs[d.id] = d;
            Save(d);
            return d;
        }

        // ---------------------------------------------------------------- what the owner does with it

        public string Rename(long owner, Design d, string name)
        {
            if (d.owner != owner)
            {
                return "That is not your design.";
            }
            d.name = PictureWorld.CleanName((name ?? string.Empty).Replace('"', ' '), d.name);
            life.Pictures.Rename(owner, d.id, d.name);
            Save(d);
            return null;
        }

        /// <summary>Sets what the right to use it costs; 0 stops selling it. Who bought it before keeps it.</summary>
        public string Offer(long owner, Design d, string typed)
        {
            long cents = 0;
            if (d.owner != owner)
            {
                return "That is not your design.";
            }
            if (typed != null && (!Money.TryParseEuros(typed, out cents) || cents < 1 || cents > Rules.design_right_most_cents))
            {
                return "Type a price from " + Money.Format(1) + " to " + Money.Format(Rules.design_right_most_cents) + ".";
            }
            d.rightCents = cents;
            Save(d);
            return cents == 0 ? "Nobody can buy the right any more. Who has it keeps it." : "Owners of clothing shops can buy the right to use it now, for " + Money.Format(cents) + ".";
        }

        public string Hide(long owner, Design d, bool hide)
        {
            if (d.owner != owner)
            {
                return "That is not your design.";
            }
            if (!hide && Of(owner).Count >= Rules.most_designs)
            {
                return "You have " + Rules.most_designs + " designs. Throw one away first, or hide one.";
            }
            d.hidden = hide;
            Save(d);
            return null;
        }

        /// <summary>Throws it away. Not when there are pieces of it, or when somebody paid for the right.</summary>
        public string Delete(long owner, Design d)
        {
            if (d.owner != owner)
            {
                return "That is not your design.";
            }
            if (d.made > 0 || d.rights.Count > 0)
            {
                return "There are clothes with this design, or somebody bought the right to use it. You can only hide it.";
            }
            // A picture that an admin took away is gone already; only the design is left.
            Picture p = life.Pictures.Find(d.id);
            string no = p != null && p.state != PictureState.Removed ? life.Pictures.Delete(owner, d.id) : null;
            if (no != null)
            {
                return no;
            }
            designs.Remove(d.id);
            LifeChange change = new LifeChange();
            change.Delete(DesignTables.Designs, d.id);
            life.Store(change);
            life.Notify(owner, LifeView.Phone);
            return null;
        }

        // ---------------------------------------------------------------- the right to use it

        /// <summary>Designs that can be bought by this person now, the newest first.</summary>
        public List<Design> ForSale(long buyer)
        {
            List<Design> list = new List<Design>();
            foreach (Design d in designs.Values)
            {
                if (d.rightCents > 0 && !MayUse(buyer, d) && Shown(d))
                {
                    list.Insert(0, d);
                }
            }
            return list;
        }

        /// <summary>Designs of others that this person paid for.</summary>
        public List<Design> Bought(long owner)
        {
            List<Design> list = new List<Design>();
            foreach (Design d in designs.Values)
            {
                if (d.rights.Contains(owner))
                {
                    list.Insert(0, d);
                }
            }
            return list;
        }

        /// <summary>The right goes to the owner of the shop, for all clothing shops of that owner. <paramref name="cents"/> is the price that was on the screen.</summary>
        public string BuyRight(LifePlayer player, Design d, long company, long cents)
        {
            Companies.Company c = life.Companies.Find(company);
            if (c == null || c.owner != player.owner || !c.Can(Companies.Ability.Dresses))
            {
                return "Only the owner of a clothing shop can buy that.";
            }
            if (MayUse(player.owner, d))
            {
                return "You may use this design already.";
            }
            if (d.rightCents <= 0 || !Shown(d))
            {
                return "This design is not for sale any more.";
            }
            if (d.rightCents != cents)
            {
                return "The price changed just now. Look at it again.";
            }
            LifeChange change = new LifeChange();
            string no = life.Companies.PayDesigner(c, d, cents, player.owner, change);
            if (no != null)
            {
                return no;
            }
            d.rights.Add(player.owner);
            change.Write(DesignTables.Rights, d.id, player.owner, cents, life.Now());
            life.Store(change);
            life.TellOwner(d.owner, c.name + " bought the right to use your design \"" + d.name + "\" for " + Money.Format(cents) + ".");
            life.Notify(d.owner, LifeView.Phone);
            return "You may use it now, in all your clothing shops. Have pieces made with this page.";
        }
    }
}
