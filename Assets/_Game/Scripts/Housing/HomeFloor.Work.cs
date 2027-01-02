using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>Furniture in the room of a company: it stays clear of the shelves, registers and ovens, and those stay clear of the furniture.</summary>
    public static partial class HomeFloor
    {
        private static FloorBox Foot(Fitting f)
        {
            Vector2 size = ShopFloor.Size(f.kind);
            return new FloorBox(f.x, f.z, size.x, size.y, f.turn);
        }

        private static int FittingsIn(HomeSpot spot)
        {
            return spot.fittings != null ? spot.fittings.Count : 0;
        }

        /// <summary>A fitting in the way of something between two heights, or what carries it.</summary>
        private static bool InFitting(HomeSpot spot, FurnitureDesign d, FloorBox foot, float y, float high, ref bool carried)
        {
            for (int i = 0; i < FittingsIn(spot); i++)
            {
                Fitting f = spot.fittings[i];
                if (!f.placed || !ShopFloor.Stands(f.kind))
                {
                    continue;
                }
                float top = WorkRooms.TopOf(f.kind);
                if (d.Small && top > 0f && Mathf.Abs(top - y) < 0.011f && foot.On(Foot(f), 0.03f))
                {
                    carried = true;
                }
                else if (!d.Flat && y < (top > 0f ? top : WorkRooms.HeightOf(f.kind)) - 0.011f && foot.Cuts(Foot(f)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A crate in the way of something between two heights.</summary>
        internal static bool InCrate(HomeSpot spot, FloorBox foot, float y, float high)
        {
            for (int i = 0; spot != null && spot.crates != null && i < spot.crates.Count; i++)
            {
                StandingCrate c = spot.crates[i];
                if (c.low < high - 0.01f && c.high > y + 0.011f && foot.Cuts(c.box))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Why a fitting of a shop cannot stand there because of the furniture, or null. Small things are not in the way: they go in their box.</summary>
        public static string WhyNoFitting(IReadOnlyList<HomePiece> pieces, FittingKind kind, float x, float z, int turn)
        {
            Vector2 size = ShopFloor.Size(kind);
            FloorBox foot = new FloorBox(x, z, size.x, size.y, turn);
            float high = WorkRooms.HeightOf(kind);
            for (int i = 0; pieces != null && i < pieces.Count; i++)
            {
                HomePiece p = pieces[i];
                FurnitureDesign d = p.state == PieceState.Placed ? FurnitureBook.Of(p.item) : null;
                if (d != null && !d.Flat && !(d.Small && p.y > 0.005f) && p.y < high && foot.Cuts(Foot(p, d)))
                {
                    return "Furniture is in the way: the " + d.name.ToLowerInvariant() + ".";
                }
            }
            return null;
        }
    }
}
