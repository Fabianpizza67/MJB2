using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Crates and deliveries as a part of daily life.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>Crates, orders between companies, deliveries and what the harbour buys.</summary>
        public CityGame.Freight.FreightWorld Freight { get; private set; }

        private void LoadFreight(LifeData data)
        {
            Freight = new CityGame.Freight.FreightWorld(this, data);
        }

        /// <summary>Somebody carries off goods of somebody else: people who see it call the police, like with every other theft.</summary>
        internal void CrateStolen(LifePlayer player, long owner, string detail)
        {
            WriteCrime("crate_theft", Where(player.client), player.owner, owner, detail);
        }
    }
}
