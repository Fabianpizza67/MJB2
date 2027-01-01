using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;

namespace CityGame.Freight
{
    /// <summary>
    /// Once, at the first start of the version with real crates: everything that lay in a storage of the town, of the harbour, of a building or of a field
    /// becomes crates at the front door of who it belongs to. All of it is one stored change that also empties the old places and writes down that it is
    /// done, so a server that stops halfway has done nothing, and a second start finds nothing to do.
    /// </summary>
    public sealed partial class FreightWorld
    {
        public const string OnceName = "storage_is_crates";
        private bool looked;

        private void OnceSecond()
        {
            if (looked)
            {
                return;
            }
            looked = true;
            LifeChange change = new LifeChange();
            if (!life.TownRules.Once(OnceName, change))
            {
                return;
            }
            int before = crates.Count;
            int goods = Companies.EmptyOldStorage(change) + life.Farms.EmptyOldStorage(change) + life.Housing.EmptyOldStorage(change);
            life.Store(change);
            LifeWorld.Log("Storage became crates: " + goods + " things in " + (crates.Count - before) + " new crates at the front doors.");
        }
    }
}
