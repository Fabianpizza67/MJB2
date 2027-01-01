using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Puts furniture in a home by pointing around, as a player does. For tests and pictures.</summary>
    public static class HomeFill
    {
        /// <summary>The first place where this piece may be. False when there is none.</summary>
        public static bool Find(HomeSpot spot, List<HomePiece> pieces, FurnitureDesign d, out Vector3 at, out int turn)
        {
            turn = 0;
            at = default;
            if (!d.OnWall && !d.OnCeiling && !d.Small)
            {
                for (turn = 0; turn < 180; turn += 90)
                {
                    if (HomeFloor.Find(spot, pieces, d, turn, out float x, out float z))
                    {
                        at = new Vector3(x, 0f, z);
                        return true;
                    }
                }
                return false;
            }
            Bounds room = spot.inside;
            for (float ex = room.min.x + 0.6f; ex < room.max.x; ex += 1.1f)
            {
                for (float ez = room.min.z + 0.6f; ez < room.max.z; ez += 1.1f)
                {
                    for (int i = 0; i < 96; i++)
                    {
                        float pitch = d.OnWall ? i / 24 * 9f - 12f : d.OnCeiling ? -75f + i / 24 * 15f : 20f + i / 24 * 15f;
                        Vector3 along = Quaternion.Euler(pitch, i % 24 * 15f, 0f) * Vector3.forward;
                        at = HomeFloor.Aim(spot, pieces, d, new Vector3(ex, 1.65f, ez), along, true, 0, ref turn);
                        if ((!d.Small || at.y > 0.01f) && HomeFloor.WhyNot(spot, pieces, d, at.x, at.y, at.z, turn, 0) == null)
                        {
                            return true;
                        }
                    }
                }
            }
            turn = 0;
            return false;
        }

        /// <summary>As much as the home may have: every design once, from the start again when there is room left.</summary>
        public static List<HomePiece> Full(HomeSpot spot, int most, int star)
        {
            List<HomePiece> pieces = new List<HomePiece>();
            FurnitureDesign[] all = FurnitureBook.All;
            for (int i = 0; i < all.Length * 2 && pieces.Count < most; i++)
            {
                FurnitureDesign d = all[i * 37 % all.Length];
                if (FurnitureBook.Made(d) && Find(spot, pieces, d, out Vector3 at, out int turn))
                {
                    HomePiece p = new HomePiece
                    {
                        id = pieces.Count + 1, number = spot.number, item = Items.WithStars(d.id, star).id, x = at.x, y = at.y, z = at.z, turn = turn, state = PieceState.Placed, on = true, tune = 1,
                        things = new CityGame.Companies.StockPlace[d.SlotsFor(star)]
                    };
                    for (int t = 0; t < p.things.Length; t++)
                    {
                        p.things[t] = new CityGame.Companies.StockPlace { item = t % 2 == 0 ? "water" : "apple_pie", amount = 2 };
                    }
                    pieces.Add(p);
                }
            }
            return pieces;
        }
    }
}
