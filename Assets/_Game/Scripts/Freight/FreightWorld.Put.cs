using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Network;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>Putting crates down: where somebody stands, on top of each other, and neatly beside a front door when they are delivered.</summary>
    public sealed partial class FreightWorld
    {
        private const float ArmLength = 0.85f;

        /// <summary>Where somebody would put something down, and which way it faces. Replaceable for the self-tests.</summary>
        public Func<ulong, (Vector3 at, float yaw)?> InFront;

        private (Vector3 at, float yaw)? DefaultFront(ulong client)
        {
            Vector3? here = life.Where(client);
            if (!here.HasValue)
            {
                return null;
            }
            if (NetworkManager.Singleton == null || !ServerChecks.TryGetPlayer(client, out NetworkObject player))
            {
                return (here.Value, 0f);
            }
            float yaw = player.transform.eulerAngles.y;
            Vector3 way = player.transform.forward;
            Vector3 chest = here.Value + Vector3.up * 0.9f;
            // Never through a wall or a window: then it stands at the feet.
            float free = LifeAim.Solid(chest, way, ArmLength + 0.35f, out RaycastHit hit) ? Mathf.Max(0f, hit.distance - 0.35f) : ArmLength;
            Vector3 at = here.Value + way * free;
            at.y = CrateSpots.Ground(new Vector3(at.x, here.Value.y, at.z));
            return (at, yaw);
        }

        public string PutDown(LifePlayer player)
        {
            (Vector3 at, float yaw)? front = InFront(player.client);
            List<Crate> mine = new List<Crate>(AllCarriedBy(player.owner));
            if (mine.Count == 0 || !front.HasValue)
            {
                return "You carry no crate.";
            }
            SetDown(player, mine, front.Value.at, front.Value.yaw);
            Show(player);
            return (mine.Count == 1 ? "You put the crate down. " : "You put " + mine.Count + " crates down. ") + (Foreign(player, mine[0]) ? string.Empty : Warning(mine[0]));
        }

        /// <summary>What can happen to a crate that stands here.</summary>
        private string Warning(Crate c)
        {
            return c.inside != 0 ? string.Empty : "Out here it is safe for " + Hours(Rules.owner_hours) + ". After " + Hours(Rules.free_hours) + " anybody may take it.";
        }

        internal static string Hours(float hours)
        {
            return hours >= 47.9f ? Mathf.RoundToInt(hours / 24f) + " days" : hours < 1f ? Mathf.RoundToInt(hours * 60f) + " minutes" : Mathf.RoundToInt(hours) == 1 ? "1 hour" : Mathf.RoundToInt(hours) + " hours";
        }

        /// <summary>Crates out of the hands of somebody, in one stored change. The first ones go on what stands there already, when that is not too high.</summary>
        private void SetDown(LifePlayer player, List<Crate> list, Vector3 at, float yaw)
        {
            LifeChange change = new LifeChange();
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            List<Crate> around = new List<Crate>(Near(at, 6f));
            int pile = 0;
            for (int i = 0; i < list.Count; i++)
            {
                float tall = CrateSpots.TallOf(list[i]);
                Vector3 place = at;
                for (; pile < 24; pile++)
                {
                    // In front, then to the right and the left, then a row further.
                    int k = pile % 3;
                    place = at + turn * new Vector3((k == 0 ? 0f : k == 1 ? 1f : -1f) * (IsFlat(list[i].item) ? CrateSpots.AlongFlat : CrateSpots.Along), 0f, pile / 3 * CrateSpots.Deep);
                    float top = CrateSpots.TopAt(around, place.x, place.z, at.y);
                    if (top + tall <= CrateSpots.Highest)
                    {
                        place.y = at.y + top;
                        break;
                    }
                }
                Stand(change, list[i], place, yaw, !Foreign(player, list[i]));
                around.Add(list[i]);
            }
            life.Store(change);
            for (int i = 0; i < list.Count; i++)
            {
                CrateChanged?.Invoke(list[i].id, list[i]);
            }
        }

        /// <summary>A crate stands on the ground from now on. Its clock starts again only when its own people put it there.</summary>
        private void Stand(LifeChange change, Crate c, Vector3 at, float yaw, bool own)
        {
            c.place = CratePlace.Ground;
            c.holder = 0;
            c.at = at;
            c.yaw = yaw;
            Track(c);
            c.since = own ? c.inside != 0 ? (DateTime?)null : life.Now() : c.since ?? life.Now();
            Write(change, c);
        }

        /// <summary>What stood on a crate that is taken away comes down.</summary>
        private void Settle(LifeChange change, Crate gone, Vector3 from)
        {
            float tall = CrateSpots.TallOf(gone);
            List<Crate> above = Near(from + Vector3.up, 1.6f);
            for (int i = 0; i < above.Count; i++)
            {
                Crate c = above[i];
                if (c != gone && Mathf.Abs(c.at.x - from.x) < 0.3f && Mathf.Abs(c.at.z - from.z) < 0.3f && c.at.y > from.y + 0.05f && c.at.y < from.y + 1.6f)
                {
                    c.at += Vector3.down * tall;
                    Write(change, c);
                    CrateChanged?.Invoke(c.id, c);
                }
            }
        }

        // ---------------------------------------------------------------- deliveries

        /// <summary>
        /// Goods as crates in neat piles outside a front door, as part of a change. Of a company, or of a person. With <paramref name="waits"/> their clock only
        /// starts when somebody they belong to is in the city.
        /// </summary>
        internal void Deliver(LifeChange change, in CrateDoor door, long company, long person, string item, int amount, int mark, bool waits = false, long piece = 0)
        {
            if (Items.Find(item) == null || amount <= 0)
            {
                return;
            }
            int most = Math.Max(1, CrateMost(item));
            int pile = 0;
            List<Crate> around = new List<Crate>(Near(door.Place, 40f));
            for (int left = amount; left > 0;)
            {
                int part = Math.Min(left, most);
                left -= part;
                Crate c = Make(change, item, part, mark, company, company == 0 ? -person : 0, CratePlace.Ground, 0, CrateSpots.Next(door, around, IsFlat(item) ? CrateSpots.FlatTall : CrateSpots.Tall, ref pile), door.Yaw);
                c.piece = piece;
                c.since = waits ? (DateTime?)null : life.Now();
                Write(change, c);
                around.Add(c);
                CrateChanged?.Invoke(c.id, c);
            }
        }

        /// <summary>The front door of a person: of their home, else of the block with their starter apartment, else of the town hall.</summary>
        public CrateDoor DoorOf(long person)
        {
            return DoorAfter(person, 0);
        }

        /// <summary>The same for somebody who leaves a home: without another one their things stand outside the home that they leave.</summary>
        internal CrateDoor DoorAfter(long person, int left)
        {
            int number = life.Housing.DoorNumberOf(person, left);
            number = number != 0 ? number : left;
            return number != 0 ? CrateSpots.Of(number) : CrateSpots.OfKind("hall", "the town hall");
        }

        /// <summary>People leave a home: crates that stand in it go outside, each to the door of whose it is. For everybody, or for one of them.</summary>
        internal void HomeLeft(LifeChange change, int number, long person = 0)
        {
            CrateDoor door = CrateSpots.Of(number);
            List<Crate> inside = new List<Crate>(Near(door.Place, 60f));
            for (int i = 0; i < inside.Count; i++)
            {
                Crate c = inside[i];
                long owner = OwnerOf(c);
                if (c.inside == number && (person == 0 || owner == person))
                {
                    Company company = owner == 0 ? Companies.Find(c.company) : null;
                    ToDoor(change, c, owner != 0 ? DoorAfter(owner, number) : company != null ? DoorOf(company) : door, true);
                }
            }
        }

        /// <summary>Something that lost its place in the room of a company: a crate in the same room when there is a free place, else outside the door.</summary>
        internal void SetAside(LifeChange change, in CrateDoor door, IReadOnlyList<Fitting> fittings, long owner, string item, long piece)
        {
            if (!CrateSpots.Inside(door, fittings, life.Housing.PiecesAt(door.number), Near(door.Place, 60f), IsFlat(item) ? CrateSpots.FlatTall : CrateSpots.Tall, out Vector3 spot))
            {
                Deliver(change, door, 0, owner, item, 1, 0, true, piece);
                return;
            }
            Crate c = Make(change, item, 1, 0, 0, -owner, CratePlace.Ground, 0, spot, door.Yaw);
            c.piece = piece;
            Write(change, c);
            CrateChanged?.Invoke(c.id, c);
        }

        /// <summary>Where a company gets its goods: its building, else its first field, else the front door of its owner.</summary>
        public CrateDoor DoorOf(Company c)
        {
            return c.premises != null ? CrateSpots.Of(HomeBook.Work + c.premises.building) : DoorWithout(c);
        }

        /// <summary>The same, for a company that is leaving its building.</summary>
        internal CrateDoor DoorWithout(Company c)
        {
            List<int> fields = life.Farms.FieldsOf(c.id);
            return fields.Count > 0 ? new CrateDoor(fields[0]) : DoorOf(c.owner);
        }

        public static CrateDoor HarbourDoor => CrateSpots.OfKind("harbour", "the harbour office");
    }
}
