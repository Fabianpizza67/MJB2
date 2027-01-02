using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Housing;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>What build mode needs to know about crates: those that stand in a room, and the one that somebody wants to put down.</summary>
    public sealed partial class FreightWorld
    {
        public static StandingCrate Standing(HomeSpot spot, Vector3 at, float yaw, bool flat)
        {
            Vector3 size = Scene.CrateShapes.Size(flat);
            Vector3 local = spot.building.Local(at);
            return new StandingCrate { box = new FloorBox(local.x, local.z, size.x, size.z, yaw - spot.building.yaw), low = local.y, high = local.y + size.y };
        }

        /// <summary>The crates in a home or the room of a company, for who looks for a free place there now.</summary>
        internal List<StandingCrate> StandingIn(HomeSpot spot)
        {
            List<StandingCrate> list = null;
            List<Crate> near = Near(spot.building.Origin, 60f);
            for (int i = 0; i < near.Count; i++)
            {
                if (near[i].inside == spot.number && near[i].place == CratePlace.Ground)
                {
                    list = list ?? new List<StandingCrate>();
                    list.Add(Standing(spot, near[i].at, near[i].yaw, IsFlat(near[i].item)));
                }
            }
            return list;
        }

        /// <summary>Somebody gets a fitting of a company in the arms.</summary>
        internal Crate GiveFitting(LifePlayer player, Company company, string item, LifeChange change)
        {
            Carried(player, item, 1, 0, company.id, 0, change);
            return CarriedBy(player.owner);
        }

        /// <summary>The company has one of these in a crate somewhere.</summary>
        internal bool HasOne(Company company, string item)
        {
            return Of(ofCompany, company.id).Exists(c => c.item == item);
        }
    }
}
