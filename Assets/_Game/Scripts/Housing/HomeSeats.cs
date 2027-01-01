using System.Collections.Generic;
using CityGame.Characters.Seats;
using CityGame.Furniture;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>
    /// Chairs, sofas and beds that people can sit on. A seat gets its number from its piece, so the server and all clients have the same one, whatever
    /// else changes in the home.
    /// </summary>
    public static class HomeSeats
    {
        private const int First = 8000;
        private const int Numbers = 24000;
        private const int MostSeats = 3;

        /// <summary>The pose of somebody who sits is made for a seat of this height.</summary>
        private const float OrdinarySeat = 0.45f;

        private static readonly Dictionary<int, List<int>> Known = new Dictionary<int, List<int>>();

        public static int Number(long piece, int seat)
        {
            return First + (int)((piece * MostSeats + seat) % Numbers);
        }

        public static int CountOf(FurnitureDesign d)
        {
            return d.Lies && d.width > d.depth ? Mathf.Min(d.seats, 1) : Mathf.Min(d.seats, MostSeats);
        }

        public static void Set(int number, IReadOnlyList<HomePiece> pieces)
        {
            Remove(number);
            HomeSpot spot = HomeBook.Of(number);
            if (spot == null)
            {
                return;
            }
            List<int> list = new List<int>();
            for (int i = 0; i < pieces.Count; i++)
            {
                FurnitureDesign d = FurnitureBook.Of(pieces[i].item);
                for (int s = 0; pieces[i].state == PieceState.Placed && s < CountOf(d); s++)
                {
                    int id = Number(pieces[i].id, s);
                    if (SeatRegistry.AddMade(id, Of(spot, pieces, pieces[i], d, s)))
                    {
                        list.Add(id);
                    }
                }
            }
            Known[number] = list;
        }

        public static void Remove(int number)
        {
            if (Known.TryGetValue(number, out List<int> list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    SeatRegistry.RemoveMade(list[i]);
                }
                Known.Remove(number);
            }
        }

        public static void Clear()
        {
            foreach (int number in new List<int>(Known.Keys))
            {
                Remove(number);
            }
        }

        private static SeatInfo Of(HomeSpot spot, IReadOnlyList<HomePiece> pieces, HomePiece p, FurnitureDesign d, int seat)
        {
            float turn = p.turn;
            Vector3 at;
            float side = seat == 0 ? -1f : 1f;
            if (d.Lies)
            {
                // On the back, two people beside each other. On a daybed along its width.
                bool across = d.width > d.depth;
                at = new Vector3(d.seats > 1 && !across ? side * d.width * 0.23f : 0f, d.seatHeight, 0f);
                turn += across ? 90f : 0f;
            }
            else
            {
                float wide = d.width - 0.4f;
                at = new Vector3(d.seats > 1 ? -wide * 0.5f + wide * (seat + 0.5f) / d.seats : 0f, d.seatHeight > 0f ? d.seatHeight - OrdinarySeat : 0f, d.depth > 1.1f ? -d.depth * 0.5f + 0.55f : d.depth > 0.7f ? 0.1f : 0f);
            }
            Quaternion facing = Quaternion.Euler(0f, p.turn, 0f);
            Vector3 place = new Vector3(p.x, p.y, p.z) + facing * at;
            // Where the body waits: in front, or beside it when a table is there.
            Vector3 stand = new Vector3(place.x, 0f, place.z);
            float[] ways = d.Lies ? new[] { side * 90f, -side * 90f, 0f, 180f } : new[] { 0f, 90f, 270f, 180f };
            float far = Mathf.Max(d.width, d.depth) * 0.5f + 0.36f;
            for (int i = 0; i < ways.Length; i++)
            {
                Vector3 way = Quaternion.Euler(0f, turn + ways[i], 0f) * Vector3.forward;
                float step = i == 0 && !d.Lies ? d.depth * 0.5f - at.z + 0.36f : far;
                if (HomeFloor.Free(spot, pieces, place.x + way.x * step, place.z + way.z * step))
                {
                    stand = new Vector3(place.x, 0f, place.z) + way * step;
                    break;
                }
            }
            return new SeatInfo { position = spot.building.World(place), yaw = spot.building.yaw + turn, standSpot = spot.building.World(stand), lies = d.Lies, indoors = true };
        }

        /// <summary>Server: somebody sits on this piece.</summary>
        public static bool InUse(HomePiece p)
        {
            for (int s = 0; s < CountOf(FurnitureBook.Of(p.item)); s++)
            {
                if (!SeatService.IsFree(Number(p.id, s)))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
