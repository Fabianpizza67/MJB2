using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Freight.EditorTools
{
    /// <summary>For the self-tests of companies, farms and homes: what stands in crates on the ground.</summary>
    internal static class LooseCrates
    {
        /// <summary>How many of something a company has in crates on the ground, wherever they stand. Null counts everything.</summary>
        public static int Of(LifeRig rig, Company c, string item = null)
        {
            int n = 0;
            foreach (Crate x in rig.life.Freight.AllOf(c.id))
            {
                n += x.place == CratePlace.Ground && (item == null || x.item == item) ? x.amount : 0;
            }
            return n;
        }

        /// <summary>The same for what belongs to a person.</summary>
        public static int OfPerson(LifeRig rig, long person, string item = null)
        {
            int n = 0;
            foreach (Crate x in rig.life.Freight.Crates)
            {
                n += FreightWorld.OwnerOf(x) == person && x.place == CratePlace.Ground && (item == null || x.item == item) ? x.amount : 0;
            }
            return n;
        }

        /// <summary>Takes all crates of a company away, as if they were used up.</summary>
        public static void Clear(LifeRig rig, Company c)
        {
            LifeChange change = new LifeChange();
            rig.life.Freight.Collected(change, c.id);
            rig.life.Store(change);
        }

        /// <summary>A delivery at the door of a company.</summary>
        public static void Bring(LifeRig rig, Company c, string item, int amount)
        {
            LifeChange change = new LifeChange();
            rig.life.Freight.Deliver(change, rig.life.Freight.DoorOf(c), c.id, 0, item, amount, Marks.Fresh(Items.Find(item), rig.now));
            rig.life.Store(change);
        }

        /// <summary>Carries everything that stands outside into the building of a company, without the walking.</summary>
        public static List<Crate> Standing(LifeRig rig, Company c)
        {
            return rig.life.Freight.AllOf(c.id).FindAll(x => x.place == CratePlace.Ground);
        }
    }
}
