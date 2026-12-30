using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>Something that is broken now.</summary>
    public sealed class BrokenThing
    {
        public long id;
        public BreakSpot spot;

        /// <summary>The player who pays for the repair, 0 = the town repairs it itself.</summary>
        public long owner;
        public long by;
        public DateTime at;
    }

    /// <summary>
    /// Breaking windows, doors, lamps, bins, bike racks, furniture and car windows. The town mends its own things after a while; what belongs to a player stays
    /// broken until somebody pays a little for it, also after a restart.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        public const string NothingBroken = "Nothing of yours is broken here.";
        private const float RepairReach = 6f;
        private const double StrokeSeconds = 40d;

        private struct Strokes
        {
            public BreakSpot spot;
            public int count;
            public double until;
        }

        /// <summary>What a player looks at within some metres. Replaceable for the self-tests.</summary>
        public delegate bool LookAt(ulong client, float range, out RaycastHit hit);
        public LookAt Look = LifeAim.Look;

        private readonly List<BrokenThing> broken = new List<BrokenThing>();
        private readonly List<Strokes> strokes = new List<Strokes>();

        /// <summary>Something broke (true) or is whole again (false).</summary>
        public event Action<BrokenThing, bool> BrokenChanged;

        public IReadOnlyList<BrokenThing> Broken => broken;

        private void LoadBroken(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CrimeTables.Broken))
            {
                if (Place(r.Text(1), r.Long(2), r.Int(3), out BreakSpot spot))
                {
                    broken.Add(new BrokenThing { id = Seen(r.Long(0)), spot = spot, owner = r.Long(4), by = r.Long(5), at = r.Time(6) ?? DateTime.UtcNow });
                }
            }
        }

        /// <summary>The place of a stored thing. False when the map does not have it any more.</summary>
        private bool Place(string kind, long place, int part, out BreakSpot spot)
        {
            spot = default;
            if (!Enum.TryParse(kind, out BreakKind k))
            {
                return false;
            }
            switch (k)
            {
                case BreakKind.Window:
                    IslandBuilding[] all = IslandData.Current.buildings;
                    if (place < 0 || place >= all.Length || part < 0 || part >= WindowPlan.AllOf(all[place]).Count)
                    {
                        return false;
                    }
                    spot = BreakSpots.OfWindow((int)place, part);
                    return true;
                case BreakKind.Door:
                    if (place < 0 || place >= DoorPlan.All.Count)
                    {
                        return false;
                    }
                    spot = BreakSpots.OfDoor((int)place);
                    return true;
                case BreakKind.Furniture:
                    // Where it stands is known when the homes are read; until then only which one it is.
                    spot = new BreakSpot { kind = k, place = place };
                    return true;
                default:
                    return false;
            }
        }

        public bool IsBroken(in BreakSpot spot)
        {
            return Find(spot) != null;
        }

        public bool IsDoorBroken(int index)
        {
            for (int i = 0; i < broken.Count; i++)
            {
                if (broken[i].spot.kind == BreakKind.Door && broken[i].spot.place == index)
                {
                    return true;
                }
            }
            return false;
        }

        private BrokenThing Find(in BreakSpot spot)
        {
            for (int i = 0; i < broken.Count; i++)
            {
                if (broken[i].spot.Same(spot))
                {
                    return broken[i];
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- strokes

        /// <summary>A stroke that hits nobody: a car, furniture, a door, a window or something in the street.</summary>
        private void StrikeThing(LifePlayer player, Blow blow)
        {
            if (!Look(player.client, blow.reach, out RaycastHit hit))
            {
                return;
            }
            VehicleEntry car = life.CarNear(player.client);
            if (car != null && car.net != null && hit.collider != null && hit.collider.GetComponentInParent<VehicleNet>() == car.net)
            {
                if (blow.force > 0)
                {
                    BreakCar(player, car);
                }
                return;
            }
            Show(HitKind.Dust, hit.point, hit.normal);
            BreakAt(player, hit, blow.force, blow.fist);
        }

        /// <summary>One stroke of <paramref name="force"/> on what is at this point. A bare hand can break a window, but it hurts.</summary>
        private void BreakAt(LifePlayer player, RaycastHit hit, int force, bool fist)
        {
            BreakSpot spot;
            if (!FurnitureAt(hit.point, out spot) && !BreakSpots.At(hit.point, out spot) && !BreakSpots.At(hit.point - hit.normal * 0.2f, out spot) || Find(spot) != null)
            {
                return;
            }
            if (fist && spot.kind != BreakKind.Window || spot.kind == BreakKind.Door && force < 2)
            {
                return;
            }
            string no = WhyNotBreak(player, spot);
            if (no != null)
            {
                TellOnce(player, no);
                return;
            }
            if (fist)
            {
                life.Hurt(player.client, 2f, "broken glass");
            }
            int needed = Needed(spot.kind);
            if (Count(spot, spot.kind == BreakKind.Door && force == 2 ? 1 : Mathf.Max(1, force)) >= needed * (spot.kind == BreakKind.Door ? 3 : 2))
            {
                Break(player, spot);
            }
        }

        private int Needed(BreakKind kind)
        {
            return kind == BreakKind.Window ? Combat.window_strokes : kind == BreakKind.Door ? Combat.door_strokes : kind == BreakKind.Furniture ? Combat.furniture_strokes : Combat.street_strokes;
        }

        /// <summary>How much this thing has had by now. It is forgotten after a while.</summary>
        private int Count(in BreakSpot spot, int more)
        {
            double now = life.Clock();
            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                Strokes s = strokes[i];
                if (now > s.until)
                {
                    strokes.RemoveAt(i);
                }
                else if (s.spot.Same(spot))
                {
                    s.count += more;
                    s.until = now + StrokeSeconds;
                    strokes[i] = s;
                    return s.count;
                }
            }
            strokes.Add(new Strokes { spot = spot, count = more, until = now + StrokeSeconds });
            return more;
        }

        /// <summary>The home that something belongs to, 0 for none.</summary>
        private int HomeOf(in BreakSpot spot)
        {
            switch (spot.kind)
            {
                case BreakKind.Door: return DoorPlan.All[(int)spot.place].flat;
                case BreakKind.Furniture: return life.Housing.Piece(spot.place)?.number ?? 0;
                case BreakKind.Window:
                    IslandBuilding b = IslandData.Current.buildings[spot.place];
                    if (!b.IsHome)
                    {
                        return 0;
                    }
                    int number = HomeBook.NumberOf((int)spot.place, b.kind == "units" && b.Local(spot.at).x > 0f ? 1 : 0);
                    return HomeBook.Of(number) != null ? number : 0;
                default: return 0;
            }
        }

        private Company ShopOf(in BreakSpot spot)
        {
            IslandBuilding b = spot.kind == BreakKind.Window ? IslandData.Current.buildings[spot.place] : spot.kind == BreakKind.Door ? DoorPlan.All[(int)spot.place].building : null;
            if (b == null || b.IsHome)
            {
                return null;
            }
            int number = CityPlaces.NumberOf(b);
            foreach (Company c in life.Companies.All)
            {
                if (c.premises != null && c.premises.building == number)
                {
                    return c;
                }
            }
            return null;
        }

        /// <summary>Whose it is: who lives there, or the owner of the shop. 0 = the town.</summary>
        private long OwnerOf(in BreakSpot spot)
        {
            int home = HomeOf(spot);
            if (home >= HomeBook.First)
            {
                return life.Housing.Look(home).Head;
            }
            Company shop = ShopOf(spot);
            return shop != null ? shop.owner : 0;
        }

        private string WhyNotBreak(LifePlayer player, in BreakSpot spot)
        {
            if (life.IsNewHere(player.owner))
            {
                return "You are new here. Look around first.";
            }
            if (spot.kind == BreakKind.Door)
            {
                string kind = DoorPlan.All[(int)spot.place].building.kind;
                if (kind == "police" || kind == "prison" || kind == "bank" || kind == "flats")
                {
                    return "This door is made of steel. It does not even move.";
                }
            }
            int home = HomeOf(spot);
            if (home >= HomeBook.First)
            {
                return life.Housing.WhyNoHarm(player, home);
            }
            long owner = OwnerOf(spot);
            return owner == 0 || owner == player.owner ? null : life.IsNewHere(owner) ? "The owner is new here. Leave it alone." : !life.Online(owner) && IsSafe(owner) ? "The shutters are down." : null;
        }

        /// <summary>It breaks. Written down before anybody sees it.</summary>
        internal BrokenThing Break(LifePlayer player, BreakSpot spot)
        {
            BrokenThing thing = new BrokenThing { id = nextId++, spot = spot, owner = OwnerOf(spot), by = player.owner, at = life.Now() };
            broken.Add(thing);
            LifeChange change = new LifeChange();
            if (thing.owner != 0)
            {
                change.Write(CrimeTables.Broken, thing.id, spot.kind.ToString(), spot.place, spot.part, thing.owner, thing.by, thing.at);
                life.Store(change);
            }
            BrokenChanged?.Invoke(thing, true);
            Show(spot.kind == BreakKind.Window || spot.kind == BreakKind.Lamp ? HitKind.Glass : spot.kind == BreakKind.Bin || spot.kind == BreakKind.Rack ? HitKind.Metal : HitKind.Wood, spot.at + Vector3.up * spot.height * 0.5f, Vector3.up);
            LifeWorld.Log("Broken: " + spot.kind + " " + spot.place + "/" + spot.part + " by account " + player.owner + (thing.owner != 0 ? ", of account " + thing.owner : string.Empty) + ".");
            if (thing.owner == player.owner)
            {
                return thing;
            }
            life.WriteCrime("vandalism", life.Where(player.client), player.owner, thing.owner, NameOf(spot.kind));
            Traces(player, "vandalism", spot.at, spot.kind == BreakKind.Window);
            int home = HomeOf(spot);
            bool way = spot.kind == BreakKind.Door || spot.kind == BreakKind.Window && spot.at.y < 2.2f;
            if (home >= HomeBook.First && way && life.Housing.Look(home).Head != 0)
            {
                life.Tell(player.client, life.Housing.ForcedIn(player, home));
            }
            else if (thing.owner != 0)
            {
                life.TellOwner(thing.owner, "Somebody broke " + NameOf(spot.kind) + " of yours at " + LifeWorld.PlaceName(spot.at) + ". Stand in front of it and open the menu for people to repair it for " + Money.Format(RepairCents(thing)) + ".");
            }
            return thing;
        }

        partial void Traces(LifePlayer player, string kind, Vector3 at, bool blood);

        public static string NameOf(BreakKind kind)
        {
            switch (kind)
            {
                case BreakKind.Window: return "a window";
                case BreakKind.Door: return "a door";
                case BreakKind.Lamp: return "a street lamp";
                case BreakKind.Bin: return "a bin";
                case BreakKind.Rack: return "a bike rack";
                default: return "a piece of furniture";
            }
        }

        // ---------------------------------------------------------------- cars and furniture

        private void BreakCar(LifePlayer player, VehicleEntry car)
        {
            string no = life.Cars.Theft.WhyNotHarm(player, car);
            if (no != null)
            {
                TellOnce(player, no);
                return;
            }
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            int window = VehicleService.WindowNear(car, at);
            if (VehicleService.Exists && VehicleService.Current.SmashWindow(car, window))
            {
                Show(HitKind.Glass, car.net != null ? car.net.transform.position + Vector3.up : at, Vector3.up);
                life.WriteCrime("vandalism", at, player.owner, car.saved.ownerAccountId, "a car window, " + car.saved.plate);
            }
        }

        private bool FurnitureAt(Vector3 point, out BreakSpot spot)
        {
            spot = default;
            int number = HomeBook.At(point);
            if (number < HomeBook.First)
            {
                return false;
            }
            HomePiece piece = life.Housing.PieceAt(number, point);
            if (piece == null)
            {
                return false;
            }
            spot = OfPiece(piece);
            return true;
        }

        private static BreakSpot OfPiece(HomePiece piece)
        {
            HomeSpot home = HomeBook.Of(piece.number);
            FurnitureDesign d = FurnitureBook.Of(piece.item);
            BreakSpot spot = new BreakSpot { kind = BreakKind.Furniture, place = piece.id, width = d != null ? d.width : 1f, height = d != null ? d.height : 1f };
            if (home != null)
            {
                spot.at = home.building.World(new Vector3(piece.x, 0f, piece.z));
                spot.yaw = home.building.yaw + piece.turn;
            }
            return spot;
        }

        // ---------------------------------------------------------------- repairs

        public long RepairCents(BrokenThing thing)
        {
            switch (thing.spot.kind)
            {
                case BreakKind.Window: return Combat.repair_window_cents;
                case BreakKind.Door: return Combat.repair_door_cents;
                case BreakKind.Furniture:
                    HomePiece piece = life.Housing.Piece(thing.spot.place);
                    FurnitureDesign d = piece != null ? FurnitureBook.Of(piece.item) : null;
                    return d != null ? (long)(d.price * Combat.repair_furniture_percent * 0.01f) : 0;
                default: return 0;
            }
        }

        /// <summary>For the menu for people: what is broken close by, for whoever it belongs to and who has a key.</summary>
        private void RepairRows(LifePlayer player, MenuPage page)
        {
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            for (int i = 0; i < broken.Count; i++)
            {
                BrokenThing b = broken[i];
                if (b.owner != 0 && (b.spot.at - at).sqrMagnitude < RepairReach * RepairReach && MayRepair(player, b))
                {
                    page.Button("Repair " + NameOf(b.spot.kind) + ": " + Money.Format(RepairCents(b)), "crime repair " + b.id, true);
                }
            }
        }

        private bool MayRepair(LifePlayer player, BrokenThing b)
        {
            int home = HomeOf(b.spot);
            return b.owner == player.owner || home >= HomeBook.First && life.Housing.Look(home).Lives(player.owner);
        }

        private string Repair(LifePlayer player, string number)
        {
            BrokenThing b = long.TryParse(number, out long id) ? broken.Find(x => x.id == id) : null;
            Vector3 at = life.Where(player.client) ?? Vector3.zero;
            if (b == null || b.owner == 0 || !MayRepair(player, b) || (b.spot.at - at).sqrMagnitude > RepairReach * RepairReach)
            {
                return NothingBroken;
            }
            LifeChange change = new LifeChange();
            long cents = RepairCents(b);
            string no = cents > 0 ? life.Pay(player.client, cents, false, "Repair of " + NameOf(b.spot.kind), change) : null;
            if (no != null)
            {
                return no;
            }
            Mend(b, change);
            life.Store(change);
            return "Good as new.";
        }

        private void Mend(BrokenThing b, LifeChange change)
        {
            broken.Remove(b);
            if (b.owner != 0)
            {
                change.Delete(CrimeTables.Broken, b.id);
            }
            BrokenChanged?.Invoke(b, false);
        }

        private float placesIn = 3f;

        private void BrokenSecond()
        {
            placesIn -= 1f;
            bool look = placesIn <= 0f;
            placesIn = look ? 15f : placesIn;
            LifeChange change = null;
            for (int i = broken.Count - 1; i >= 0; i--)
            {
                BrokenThing b = broken[i];
                if (b.spot.kind == BreakKind.Door && CityDoorsNet.Instance != null && !CityDoors.IsOpen(DoorPlan.All[(int)b.spot.place]))
                {
                    CityDoorsNet.Instance.ServerOpen(DoorPlan.All[(int)b.spot.place]);
                }
                if (b.owner == 0)
                {
                    if (b.at.AddMinutes(Combat.town_repair_minutes) < life.Now())
                    {
                        Mend(b, change = change ?? new LifeChange());
                    }
                    continue;
                }
                if (!look)
                {
                    continue;
                }
                HomePiece piece = b.spot.kind == BreakKind.Furniture ? life.Housing.Piece(b.spot.place) : null;
                bool gone = b.spot.kind == BreakKind.Furniture ? piece == null || piece.state != PieceState.Placed || piece.number < HomeBook.First : OwnerOf(b.spot) == 0;
                if (gone)
                {
                    // Sold, moved out, or nobody owns it any more: then it is the town's, and the town has mended it.
                    Mend(b, change = change ?? new LifeChange());
                }
                else if (piece != null && OfPiece(piece).at != b.spot.at)
                {
                    BrokenChanged?.Invoke(b, false);
                    b.spot = OfPiece(piece);
                    BrokenChanged?.Invoke(b, true);
                }
            }
            if (change != null && !change.Empty)
            {
                life.Store(change);
            }
        }

        private void JoinBroken(LifePlayer player)
        {
            int n = 0;
            for (int i = 0; i < broken.Count; i++)
            {
                n += broken[i].owner == player.owner ? 1 : 0;
            }
            if (n > 0)
            {
                life.Tell(player.client, n + (n == 1 ? " thing of yours is" : " things of yours are") + " broken. Stand in front of it and open the menu for people to repair it.");
            }
        }
    }
}
