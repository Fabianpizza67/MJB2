using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Nothing hangs in front of a window, except what is made for it.</summary>
    public static partial class SelfTestsHousing
    {
        private static void Windows()
        {
            foreach (HomeType type in HomeBook.Types)
            {
                HomeSpot spot = HomeBook.Of(First(type));
                FurnitureDesign poster = FurnitureBook.Of("f_poster");
                FurnitureDesign blinds = FurnitureBook.Of("f_blinds");
                List<HomePiece> none = new List<HomePiece>();
                int walls = 0;
                int windows = 0;
                int covered = 0;
                Bounds room = spot.inside;
                string second = string.Empty;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 along = side == 0 ? Vector3.forward : Vector3.back;
                    for (float x = room.min.x + 0.4f; x < room.max.x - 0.4f; x += 0.2f)
                    {
                        int turn = 0;
                        float z = side == 0 ? room.max.z - 0.5f : room.min.z + 0.5f;
                        Vector3 at = HomeFloor.Aim(spot, none, poster, new Vector3(x, 1.5f, z), along, false, 0, ref turn);
                        string no = HomeFloor.WhyNot(spot, none, poster, at.x, at.y, at.z, turn, 0);
                        if (no == null && walls++ == 0)
                        {
                            List<HomePiece> one = new List<HomePiece> { new HomePiece { id = 1, number = spot.number, item = "f_poster", x = at.x, y = at.y, z = at.z, turn = turn, state = PieceState.Placed } };
                            second = HomeFloor.WhyNot(spot, one, poster, at.x, at.y, at.z, turn, 0);
                        }
                        if (no != null && no.Contains("window"))
                        {
                            windows++;
                            at = HomeFloor.Aim(spot, none, blinds, new Vector3(x, 1.5f, z), along, false, 0, ref turn);
                            covered += HomeFloor.WhyNot(spot, none, blinds, at.x, at.y, at.z, turn, 0) == null ? 1 : 0;
                        }
                    }
                }
                Check(second == "Something else is in the way.", type + ": two posters do not hang on one place: " + second);
                Check(walls > 0 && windows > 0 && covered > 0, type + ": a poster hangs beside a window (" + walls + " places) and not in front of it (" + windows + "), blinds do (" + covered + ")");
            }
        }
    }
}
