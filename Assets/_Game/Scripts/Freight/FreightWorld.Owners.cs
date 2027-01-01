using System;
using CityGame.Companies;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>What taking a crate means for somebody.</summary>
    public enum CrateClaim
    {
        /// <summary>Theirs, of their company or their household, or a delivery that they drive.</summary>
        Own = 0,

        /// <summary>It stood outside so long, or belongs to nobody: whoever takes it has it.</summary>
        Free = 1,

        /// <summary>Of somebody else: taking it is a crime.</summary>
        Theft = 2,

        /// <summary>It was only just put outside, or waits for its owner.</summary>
        Wait = 3,

        /// <summary>In the home or the shop of somebody, without having broken in.</summary>
        Closed = 4
    }

    /// <summary>Whose crate it is, and who may take it: the clock of crates outside, theft, and what stands in somebody's home.</summary>
    public sealed partial class FreightWorld
    {
        /// <summary>The owner is close by, or lives in the same home: helping somebody move is no theft.</summary>
        private bool Helps(LifePlayer player, long owner)
        {
            if (Household(player.owner, owner))
            {
                return true;
            }
            LifePlayer other = life.Player(life.ClientOf(owner));
            Vector3? here = life.Where(player.client);
            Vector3? there = other != null ? life.Where(other.client) : null;
            return here.HasValue && there.HasValue && (here.Value - there.Value).sqrMagnitude < HelpMetres * HelpMetres;
        }

        private bool Household(long a, long b)
        {
            return a == b || life.Housing.HomesOf(b).Exists(h => h.Lives(a));
        }

        /// <summary>It belongs to no person and no company that still exists.</summary>
        private bool Nobodys(Crate c)
        {
            return OwnerOf(c) == 0 && Companies.Find(c.company) == null;
        }

        /// <summary>Goods of somebody else, and no delivery of this person.</summary>
        private bool Foreign(LifePlayer player, Crate c)
        {
            if (OwnerOf(c) != 0)
            {
                return !Household(player.owner, OwnerOf(c));
            }
            Company owner = Companies.Find(c.company);
            FreightOrder f = Order(c.freight);
            return owner != null && !owner.May(player.owner, Handles) && !owner.Works(player.owner) && (f == null || !Drives(player.owner, f));
        }

        /// <summary>It stood outside for so long that everybody may have it. Goods of an order that runs stay what they are.</summary>
        public bool IsFree(Crate c)
        {
            return Order(c.freight) == null && (Nobodys(c) || c.since.HasValue && c.since.Value.AddHours(Rules.free_hours) <= life.Now());
        }

        /// <summary>Outside, and only for its owner now.</summary>
        public bool IsKept(Crate c)
        {
            return c.Outside && !Nobodys(c) && (!c.since.HasValue || c.since.Value.AddHours(Rules.owner_hours) > life.Now());
        }

        private bool OwnersHere(Crate c)
        {
            long person = OwnerOf(c);
            Company company = person == 0 ? Companies.Find(c.company) : null;
            for (int i = 0; i < life.Players.Count; i++)
            {
                long who = life.Players[i].owner;
                if (person != 0 ? Household(who, person) : company == null || company.owner == who || company.Works(who))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>What taking this crate would be for somebody.</summary>
        public CrateClaim ClaimOf(LifePlayer player, Crate c)
        {
            bool foreign = Foreign(player, c);
            if (!foreign && !Nobodys(c))
            {
                return CrateClaim.Own;
            }
            if (foreign && Belongs(c, o => Drives(player.owner, o), true) != null)
            {
                return CrateClaim.Own;
            }
            bool kept = IsKept(c);
            if (!kept && OwnerOf(c) != 0 && Helps(player, OwnerOf(c)))
            {
                return CrateClaim.Own;
            }
            if (c.place == CratePlace.Ground && c.inside != 0 && !life.Housing.LivesAt(player.owner, c.inside))
            {
                return life.Housing.MayRaid(player, c.inside) ? CrateClaim.Theft : CrateClaim.Closed;
            }
            return IsFree(c) ? CrateClaim.Free : kept ? CrateClaim.Wait : CrateClaim.Theft;
        }

        /// <summary>Why somebody cannot take this crate at all, or null. Theft is possible.</summary>
        private string WhyNotTake(LifePlayer player, Crate c)
        {
            switch (ClaimOf(player, c))
            {
                case CrateClaim.Wait:
                    return c.since.HasValue ? "This was put here not long ago: for " + MinutesKept(c) + " more minutes only " + Whose(c) + " can take it." : "This waits for " + Whose(c) + ". Nobody else can take it yet.";
                case CrateClaim.Closed:
                    return "That is of " + Whose(c) + ", and they keep an eye on it.";
                default:
                    return null;
            }
        }

        private int MinutesKept(Crate c)
        {
            return Mathf.Max(1, Mathf.CeilToInt((float)(c.since.Value.AddHours(Rules.owner_hours) - life.Now()).TotalMinutes));
        }

        /// <summary>Somebody takes a crate: theft is written down, and what was for everybody is theirs now.</summary>
        private void Taken(LifePlayer player, Crate c, LifeChange change)
        {
            CrateClaim claim = ClaimOf(player, c);
            if (claim == CrateClaim.Free)
            {
                Own(c, player.owner, change);
            }
            else if (claim == CrateClaim.Theft)
            {
                if (c.place == CratePlace.Ground && c.inside != 0 && !life.Housing.LivesAt(player.owner, c.inside))
                {
                    life.Housing.Raided(player, c.inside, What(c));
                }
                Stolen(player, c);
            }
            else if (claim == CrateClaim.Own && !Foreign(player, c))
            {
                c.since = null;
            }
        }

        /// <summary>A crate belongs to this person from now on, with the piece of furniture that is in it.</summary>
        private void Own(Crate c, long person, LifeChange change)
        {
            c.company = 0;
            c.freight = -person;
            c.since = null;
            if (c.piece != 0)
            {
                life.Housing.NewOwner(c.piece, person, change);
            }
        }

        private void Stolen(LifePlayer player, Crate c)
        {
            string what = What(c) + " of " + Whose(c);
            long owner = OwnerOf(c) != 0 ? OwnerOf(c) : Companies.Find(c.company).owner;
            life.CrateStolen(player, owner, what);
            life.TellOwner(owner, "Somebody carries off a crate with " + what + "!");
        }
    }
}
