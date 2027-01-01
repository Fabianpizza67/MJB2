using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>What crates need to know about homes: whose door it is, who may take something there, and the pieces of furniture that are packed in them.</summary>
    public sealed partial class HousingWorld
    {
        /// <summary>The home whose front door somebody uses: their own or rented one first, then one that they share, then their starter apartment. 0 for none. Without the one that they are leaving.</summary>
        public int DoorNumberOf(long account, int except = 0)
        {
            int best = 0;
            foreach (Home h in homes.Values)
            {
                if (h.number != except && h.Lives(account) && (best == 0 || h.Head == account))
                {
                    best = h.number;
                    if (h.Head == account)
                    {
                        break;
                    }
                }
            }
            return best != 0 ? best : locks?.OfOwner(account)?.number ?? 0;
        }

        /// <summary>Somebody lives in this home, or works with this room of a company.</summary>
        public bool LivesAt(long account, int number)
        {
            return HomeBook.IsStarter(number) ? locks?.OfOwner(account)?.number == number : Room(number) is Home h && h.Lives(account);
        }

        /// <summary>Somebody broke in here and can still carry something off.</summary>
        internal bool MayRaid(LifePlayer player, int number)
        {
            return raids.Count > 0 && RaidOf(player, number) is Raid raid && raid.left > 0;
        }

        /// <summary>A burglar takes a crate: it counts as one of the few things.</summary>
        internal void Raided(LifePlayer player, int number, string what)
        {
            Raid raid = RaidOf(player, number);
            if (raid != null)
            {
                raid.left--;
                raid.loot += (raid.loot.Length > 0 ? ", " : string.Empty) + "a crate with " + what;
                LifeWorld.Log("Burglary: account " + player.owner + " took a crate with " + what + " from home " + number + ".");
            }
        }

        /// <summary>The furniture in a home or in the room of a company, null when there is none.</summary>
        internal IReadOnlyList<HomePiece> PiecesAt(int number)
        {
            return number != 0 ? Room(number)?.pieces : null;
        }

        /// <summary>A packed piece belongs to somebody else from now on.</summary>
        internal void NewOwner(long id, long account, LifeChange change)
        {
            HomePiece p = Piece(id);
            if (p != null && p.owner != account)
            {
                p.owner = account;
                p.only = 0;
                Write(change, p);
            }
        }
    }
}
